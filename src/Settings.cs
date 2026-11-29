using System.Text.Json;

namespace EPLauncher
{
    /// <summary>Launcher settings, saved in %APPDATA%\EngagedProductions\EPLauncher\settings.json.</summary>
    public class Settings
    {
        public string ValheimPath { get; set; }

        /// <summary>Mod ids the player picked. Null = first run (everything picked).</summary>
        public List<string> Selected { get; set; }

        public static string Folder => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EngagedProductions", "EPLauncher");

        private static string FilePath => Path.Combine(Folder, "settings.json");

        public static Settings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
            }
            catch { /* unreadable settings: start fresh */ }
            return new Settings();
        }

        public void Save()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
