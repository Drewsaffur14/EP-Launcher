using System.Diagnostics;
using System.Reflection;
using Microsoft.Win32;

namespace EPLauncher
{
    /// <summary>
    /// Installs the launcher itself on the player's PC (no separate installer needed), keeps it
    /// updated from GitHub, and uninstalls it from Windows' "Installed apps" list.
    /// </summary>
    public static class SelfInstall
    {
        public const string LauncherRepo = "Drewsaffur14/EP-Launcher";
        public const string ExeName = "EPLauncher.exe";
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\EPLauncher";

        public static Version CurrentVersion => Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);

        public static string InstallDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "EP Launcher");

        public static string InstalledExe => Path.Combine(InstallDir, ExeName);

        private static string DesktopShortcut => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "EP Launcher.lnk");

        private static string StartMenuShortcut => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Engaged Productions", "EP Launcher.lnk");

        public static bool IsInstalled => File.Exists(InstalledExe);

        public static bool RunningInstalledCopy =>
            string.Equals(Path.GetFullPath(Environment.ProcessPath ?? ""), Path.GetFullPath(InstalledExe),
                StringComparison.OrdinalIgnoreCase);

        // ------------------------------------------------------------ install / uninstall

        /// <summary>Copies this exe into Programs, adds shortcuts and an uninstall entry, then starts the installed copy.</summary>
        public static void InstallAndRelaunch()
        {
            Directory.CreateDirectory(InstallDir);
            File.Copy(Environment.ProcessPath, InstalledExe, true);

            CreateShortcut(DesktopShortcut);
            Directory.CreateDirectory(Path.GetDirectoryName(StartMenuShortcut));
            CreateShortcut(StartMenuShortcut);

            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", "EP Launcher");
                k.SetValue("Publisher", "Engaged Productions");
                k.SetValue("DisplayVersion", CurrentVersion.ToString(3));
                k.SetValue("DisplayIcon", InstalledExe);
                k.SetValue("InstallLocation", InstallDir);
                k.SetValue("UninstallString", $"\"{InstalledExe}\" --uninstall");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }

            Process.Start(new ProcessStartInfo(InstalledExe) { UseShellExecute = true, WorkingDirectory = InstallDir });
        }

        /// <summary>Removes shortcuts, the uninstall entry and the launcher folder. Mods in the game stay.</summary>
        public static void Uninstall()
        {
            try { File.Delete(DesktopShortcut); } catch { }
            try { File.Delete(StartMenuShortcut); Directory.Delete(Path.GetDirectoryName(StartMenuShortcut)); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }

            // The running exe can't delete itself, so a short-lived cmd does it after we exit.
            Process.Start(new ProcessStartInfo("cmd.exe",
                $"/c timeout /t 2 /nobreak > nul & rmdir /s /q \"{InstallDir}\"")
            { CreateNoWindow = true, UseShellExecute = false });
        }

        private static void CreateShortcut(string path)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;
            dynamic shell = Activator.CreateInstance(shellType);
            dynamic lnk = shell.CreateShortcut(path);
            lnk.TargetPath = InstalledExe;
            lnk.WorkingDirectory = InstallDir;
            lnk.Description = "Engaged Productions mod launcher for Valheim";
            lnk.IconLocation = InstalledExe + ",0";
            lnk.Save();
        }

        // ------------------------------------------------------------ self-update

        /// <summary>Returns the newer launcher release, or null if this one is current.</summary>
        public static async Task<RemoteInfo> CheckForUpdate()
        {
            RemoteInfo latest = await Installer.GetGitHub(LauncherRepo, ExeName);
            if (latest.Error != null || latest.Version == null) return null;
            if (!Version.TryParse(latest.Version, out Version v)) return null;
            return v > new Version(CurrentVersion.Major, CurrentVersion.Minor, Math.Max(0, CurrentVersion.Build)) ? latest : null;
        }

        /// <summary>Downloads the new exe and swaps it in after this process exits, then restarts.</summary>
        public static async Task UpdateAndRestart(RemoteInfo update)
        {
            string target = RunningInstalledCopy ? InstalledExe : Environment.ProcessPath;
            string temp = target + ".new";
            using (HttpResponseMessage resp = await Installer.Http.GetAsync(update.DownloadUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                resp.EnsureSuccessStatusCode();
                await using FileStream fs = File.Create(temp);
                await resp.Content.CopyToAsync(fs);
            }

            Process.Start(new ProcessStartInfo("cmd.exe",
                $"/c timeout /t 2 /nobreak > nul & move /y \"{temp}\" \"{target}\" > nul & start \"\" \"{target}\"")
            { CreateNoWindow = true, UseShellExecute = false });
            Application.Exit();
        }
    }
}
