using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace EPLauncher
{
    /// <summary>Latest version of a mod as reported by Thunderstore or GitHub.</summary>
    public class RemoteInfo
    {
        public string Version;
        public string DownloadUrl;
        public string FileName;
        public string Error;
    }

    /// <summary>Finding Valheim, checking versions, and putting mods into the right game folders.</summary>
    public static class Installer
    {
        public const string SteamAppId = "892970";
        private const string StateFileName = "ep-launcher-installed.json";

        public static readonly HttpClient Http = CreateClient();

        private static HttpClient CreateClient()
        {
            var c = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("EPLauncher", SelfInstall.CurrentVersion.ToString()));
            return c;
        }

        // ------------------------------------------------------------ the game

        public static string FindValheim()
        {
            string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (string.IsNullOrEmpty(steam)) return null;

            var libraries = new List<string> { steam.Replace('/', '\\') };
            string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                    libraries.Add(m.Groups[1].Value.Replace(@"\\", @"\"));

            foreach (string lib in libraries)
            {
                string dir = Path.Combine(lib, "steamapps", "common", "Valheim");
                if (IsValheimFolder(dir)) return dir;
            }
            return null;
        }

        public static bool IsValheimFolder(string dir) =>
            !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "valheim.exe"));

        public static bool IsValheimRunning() => Process.GetProcessesByName("valheim").Length > 0;

        public static void LaunchValheim() =>
            Process.Start(new ProcessStartInfo("steam://rungameid/" + SteamAppId) { UseShellExecute = true });

        // BepInEx loads through winhttp.dll; renaming it switches all mods off (vanilla play).
        public static bool ModsEnabled(string valheim) => File.Exists(Path.Combine(valheim, "winhttp.dll"));

        public static void SetModsEnabled(string valheim, bool enabled)
        {
            string on = Path.Combine(valheim, "winhttp.dll");
            string off = on + ".disabled";
            if (enabled && !File.Exists(on) && File.Exists(off)) File.Move(off, on);
            if (!enabled && File.Exists(on))
            {
                if (File.Exists(off)) File.Delete(off);
                File.Move(on, off);
            }
        }

        // ------------------------------------------------------------ what's installed

        private static string StatePath(string valheim) => Path.Combine(valheim, "BepInEx", StateFileName);

        public static Dictionary<string, string> LoadInstalled(string valheim)
        {
            try
            {
                string p = StatePath(valheim);
                if (File.Exists(p))
                    return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(p)) ?? new Dictionary<string, string>();
            }
            catch { /* corrupt: treat as nothing recorded */ }
            return new Dictionary<string, string>();
        }

        private static void SaveInstalled(string valheim, Dictionary<string, string> state)
        {
            Directory.CreateDirectory(Path.Combine(valheim, "BepInEx"));
            File.WriteAllText(StatePath(valheim), JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true }));
        }

        public static bool FilesPresent(string valheim, ModEntry mod)
        {
            if (mod.IsBepInEx) return File.Exists(Path.Combine(valheim, "BepInEx", "core", "BepInEx.dll"));
            string dir = PluginDir(valheim, mod);
            return Directory.Exists(dir) && Directory.GetFiles(dir, "*.dll", SearchOption.AllDirectories).Length > 0;
        }

        private static string PluginDir(string valheim, ModEntry mod) =>
            Path.Combine(valheim, "BepInEx", "plugins", string.IsNullOrEmpty(mod.PluginFolder) ? mod.Id : mod.PluginFolder);

        // ------------------------------------------------------------ latest versions

        public static async Task<RemoteInfo> GetLatest(ModEntry mod)
        {
            try { return mod.FromThunderstore ? await GetThunderstore(mod) : await GetGitHub(mod.Repo, null); }
            catch (Exception e) { return new RemoteInfo { Error = e.Message }; }
        }

        private static async Task<RemoteInfo> GetThunderstore(ModEntry mod)
        {
            string url = $"https://thunderstore.io/api/experimental/package/{mod.Namespace}/{mod.Package}/";
            using JsonDocument doc = JsonDocument.Parse(await Http.GetStringAsync(url));
            JsonElement latest = doc.RootElement.GetProperty("latest");
            return new RemoteInfo
            {
                Version = latest.GetProperty("version_number").GetString(),
                DownloadUrl = latest.GetProperty("download_url").GetString(),
                FileName = mod.Package + ".zip"
            };
        }

        /// <summary>Latest GitHub release of a repo. <paramref name="assetName"/> = exact asset, or null for the first .zip/.dll.</summary>
        public static async Task<RemoteInfo> GetGitHub(string repo, string assetName)
        {
            if (string.IsNullOrEmpty(repo)) return new RemoteInfo { Error = "No GitHub repo set" };

            using HttpResponseMessage resp = await Http.GetAsync($"https://api.github.com/repos/{repo}/releases/latest");
            if (resp.StatusCode == System.Net.HttpStatusCode.NotFound) return new RemoteInfo { Error = "No release published yet" };
            resp.EnsureSuccessStatusCode();

            using JsonDocument doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            string tag = doc.RootElement.GetProperty("tag_name").GetString() ?? "";

            string url = null, name = null;
            foreach (JsonElement a in doc.RootElement.GetProperty("assets").EnumerateArray())
            {
                string n = a.GetProperty("name").GetString() ?? "";
                string u = a.GetProperty("browser_download_url").GetString();
                if (assetName != null)
                {
                    if (string.Equals(n, assetName, StringComparison.OrdinalIgnoreCase)) { url = u; name = n; break; }
                    continue;
                }
                if (n.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) { url = u; name = n; break; }
                if (n.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && url == null) { url = u; name = n; }
            }
            if (url == null) return new RemoteInfo { Error = $"Release {tag} is still being built" };
            return new RemoteInfo { Version = tag.TrimStart('v', 'V'), DownloadUrl = url, FileName = name };
        }

        // ------------------------------------------------------------ install / remove

        public static async Task Install(string valheim, ModEntry mod, RemoteInfo info, IProgress<string> log)
        {
            string work = Path.Combine(Path.GetTempPath(), "EPLauncher", mod.Id);
            if (Directory.Exists(work)) Directory.Delete(work, true);
            Directory.CreateDirectory(work);

            log.Report($"Downloading {mod.Name} {info.Version}...");
            string file = Path.Combine(work, info.FileName);
            using (HttpResponseMessage resp = await Http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                resp.EnsureSuccessStatusCode();
                await using FileStream fs = File.Create(file);
                await resp.Content.CopyToAsync(fs);
            }

            string content = work;
            if (file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                content = Path.Combine(work, "extracted");
                ZipFile.ExtractToDirectory(file, content, true);
            }

            log.Report($"Installing {mod.Name}...");
            if (mod.IsBepInEx) InstallBepInEx(valheim, content);
            else InstallPlugin(valheim, mod, content);

            Dictionary<string, string> state = LoadInstalled(valheim);
            state[mod.Id] = info.Version;
            SaveInstalled(valheim, state);

            try { Directory.Delete(work, true); } catch { /* best effort */ }
            log.Report($"{mod.Name} {info.Version} installed.");
        }

        /// <summary>Removes a plugin mod from the game. (BepInEx itself is never removed here.)</summary>
        public static void Uninstall(string valheim, ModEntry mod, IProgress<string> log)
        {
            if (mod.IsBepInEx) return;
            string dir = PluginDir(valheim, mod);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);

            Dictionary<string, string> state = LoadInstalled(valheim);
            if (state.Remove(mod.Id)) SaveInstalled(valheim, state);
            log.Report($"{mod.Name} removed.");
        }

        // The BepInEx pack's game-root files (winhttp.dll, doorstop, BepInEx/) go next to valheim.exe.
        private static void InstallBepInEx(string valheim, string content)
        {
            string root = Directory.GetFiles(content, "winhttp.dll", SearchOption.AllDirectories)
                                   .Select(Path.GetDirectoryName).FirstOrDefault();
            if (root == null) throw new InvalidOperationException("BepInEx download did not contain winhttp.dll.");

            string disabled = Path.Combine(valheim, "winhttp.dll.disabled");
            if (File.Exists(disabled)) File.Delete(disabled);

            foreach (string dir in Directory.GetDirectories(root, "*", SearchOption.AllDirectories))
                Directory.CreateDirectory(Path.Combine(valheim, Path.GetRelativePath(root, dir)));
            foreach (string f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(root, f);
                string dest = Path.Combine(valheim, rel);
                bool isConfig = rel.StartsWith(Path.Combine("BepInEx", "config"), StringComparison.OrdinalIgnoreCase);
                if (isConfig && File.Exists(dest)) continue; // keep the player's settings
                File.Copy(f, dest, true);
            }
        }

        // Plugins: every .dll in the download goes into BepInEx/plugins/<folder>.
        private static void InstallPlugin(string valheim, ModEntry mod, string content)
        {
            string target = PluginDir(valheim, mod);
            if (Directory.Exists(target)) Directory.Delete(target, true);
            Directory.CreateDirectory(target);

            string[] dlls = Directory.GetFiles(content, "*.dll", SearchOption.AllDirectories);
            if (dlls.Length == 0) throw new InvalidOperationException($"{mod.Name} download contained no .dll files.");
            foreach (string dll in dlls) File.Copy(dll, Path.Combine(target, Path.GetFileName(dll)), true);
        }
    }
}
