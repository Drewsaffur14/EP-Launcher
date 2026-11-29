namespace EPLauncher
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            ApplicationConfiguration.Initialize();

            // Called by Windows' "Installed apps" -> Uninstall.
            if (args.Contains("--uninstall", StringComparer.OrdinalIgnoreCase))
            {
                var answer = MessageBox.Show(
                    "Uninstall EP Launcher?\n\nYour installed mods stay in Valheim. To remove mods, untick them in the launcher first.",
                    "EP Launcher", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer == DialogResult.Yes) SelfInstall.Uninstall();
                return;
            }

            Application.Run(new MainForm());
        }
    }
}
