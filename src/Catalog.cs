using System.Text.Json;

namespace EPLauncher
{
    /// <summary>One mod in the EP catalog (catalog.json in the EP-Launcher repo).</summary>
    public class ModEntry
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string Source { get; set; }          // "thunderstore" or "github"
        public string Kind { get; set; }            // "bepinex" or "plugin"
        public string Namespace { get; set; }       // Thunderstore team
        public string Package { get; set; }         // Thunderstore package
        public string Repo { get; set; }            // GitHub "owner/repo"
        public string PluginFolder { get; set; }    // folder under BepInEx/plugins
        public bool Library { get; set; }           // installed automatically, not picked by players
        public List<string> Dependencies { get; set; } = new List<string>();

        public bool IsBepInEx => string.Equals(Kind, "bepinex", StringComparison.OrdinalIgnoreCase);
        public bool FromThunderstore => string.Equals(Source, "thunderstore", StringComparison.OrdinalIgnoreCase);
    }

    public class CatalogFile
    {
        public int Version { get; set; }
        public List<ModEntry> Mods { get; set; } = new List<ModEntry>();
    }

    /// <summary>
    /// The list of mods the launcher offers. Downloaded from GitHub on every start, so new EP mods
    /// show up without a new launcher. Falls back to the last downloaded copy, then a built-in list.
    /// </summary>
    public static class Catalog
    {
        public const string Url = "https://raw.githubusercontent.com/Drewsaffur14/EP-Launcher/main/catalog.json";

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        private static string CachePath => Path.Combine(Settings.Folder, "catalog-cache.json");

        public static async Task<(List<ModEntry> mods, string note)> LoadAsync()
        {
            try
            {
                string text = await Installer.Http.GetStringAsync(Url + "?t=" + DateTime.UtcNow.Ticks);
                CatalogFile cat = JsonSerializer.Deserialize<CatalogFile>(text, Json);
                if (cat?.Mods != null && cat.Mods.Count > 0)
                {
                    Directory.CreateDirectory(Settings.Folder);
                    File.WriteAllText(CachePath, text);
                    return (cat.Mods, null);
                }
            }
            catch { /* offline or GitHub hiccup: fall back below */ }

            try
            {
                if (File.Exists(CachePath))
                {
                    CatalogFile cat = JsonSerializer.Deserialize<CatalogFile>(File.ReadAllText(CachePath), Json);
                    if (cat?.Mods != null && cat.Mods.Count > 0)
                        return (cat.Mods, "Couldn't reach GitHub; showing the last known mod list.");
                }
            }
            catch { /* ignore a bad cache */ }

            return (BuiltIn(), "Couldn't reach GitHub; showing the built-in mod list.");
        }

        private static List<ModEntry> BuiltIn() => new List<ModEntry>
        {
            new ModEntry { Id = "bepinex", Name = "BepInEx", Description = "The mod loader Valheim mods run on.",
                Source = "thunderstore", Kind = "bepinex", Namespace = "denikson", Package = "BepInExPack_Valheim", Library = true },
            new ModEntry { Id = "jotunn", Name = "Jotunn", Description = "Modding library used by EP mods.",
                Source = "thunderstore", Kind = "plugin", Namespace = "ValheimModding", Package = "Jotunn",
                PluginFolder = "ValheimModding-Jotunn", Library = true, Dependencies = { "bepinex" } },
            new ModEntry { Id = "valheimrealms", Name = "Valheim Realms",
                Description = "Warband Halls, mercenary recruits and squads that follow you, fight and ride boats with you.",
                Source = "github", Kind = "plugin", Repo = "Drewsaffur14/ValheimRealms",
                PluginFolder = "EngagedProductions-ValheimRealms", Dependencies = { "bepinex", "jotunn" } }
        };
    }
}
