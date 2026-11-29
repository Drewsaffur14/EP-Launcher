namespace EPLauncher
{
    /// <summary>
    /// The EP Launcher window. Players pick the EP mods they want; Apply installs, updates or removes
    /// them (plus BepInEx/Jotunn as needed) in the right game folders. Play starts Valheim.
    /// </summary>
    public class MainForm : Form
    {
        private readonly Settings _settings = Settings.Load();
        private readonly Dictionary<string, RemoteInfo> _latest = new Dictionary<string, RemoteInfo>();
        private List<ModEntry> _mods = new List<ModEntry>();
        private readonly List<ModCard> _cards = new List<ModCard>();

        private Panel _installBanner, _updateBanner;
        private Label _updateText;
        private RemoteInfo _launcherUpdate;
        private TextBox _pathBox;
        private FlowLayoutPanel _list;
        private Button _applyBtn, _playBtn, _refreshBtn, _browseBtn, _modsOnBtn;
        private Label _summary;
        private BusyBar _busyBar;
        private TextBox _log;
        private bool _busy;

        // Minimize while Valheim runs, come back when it closes.
        private readonly System.Windows.Forms.Timer _gameWatch = new System.Windows.Forms.Timer { Interval = 3000 };
        private DateTime _launchedAt;
        private bool _sawGame;

        public MainForm()
        {
            Text = "EP Launcher";
            ClientSize = new Size(900, 720);
            MinimumSize = new Size(760, 620);
            BackColor = Theme.Surface;
            ForeColor = Theme.White;
            Font = Theme.UiFont(10f);
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath); } catch { }

            BuildUi();
            Shown += async (s, e) => await StartupAsync();
            _gameWatch.Tick += (s, e) => WatchGame();
        }

        // ================================================================ layout

        private void BuildUi()
        {
            // ---- header
            var header = new Panel { Dock = DockStyle.Top, Height = 92, BackColor = Theme.Black };
            header.Controls.Add(new Label { Text = "ENGAGED", Font = Theme.UiFont(24f, FontStyle.Bold), ForeColor = Theme.White,
                                            AutoSize = true, Location = new Point(24, 14) });
            var productions = new Label { Text = "PRODUCTIONS", Font = Theme.UiFont(24f, FontStyle.Bold), ForeColor = Theme.Toxic, AutoSize = true };
            header.Controls.Add(productions);
            header.Controls.Add(new Label { Text = "VALHEIM MOD LAUNCHER", Font = Theme.UiFont(9.5f, FontStyle.Bold), ForeColor = Theme.Gray,
                                            AutoSize = true, Location = new Point(28, 60) });
            var version = new Label { Text = "v" + SelfInstall.CurrentVersion.ToString(3), ForeColor = Theme.Gray, AutoSize = true,
                                      Anchor = AnchorStyles.Top | AnchorStyles.Right };
            header.Controls.Add(version);
            header.Layout += (s, e) =>
            {
                productions.Location = new Point(header.Controls[0].Right - 4, 14);
                version.Location = new Point(header.Width - version.Width - 20, 14);
            };
            var accent = new Panel { Dock = DockStyle.Top, Height = 3, BackColor = Theme.Toxic };

            // ---- banners
            _installBanner = MakeBanner("Install EP Launcher on this PC? It adds Desktop and Start Menu shortcuts and can update itself.",
                "INSTALL LAUNCHER", InstallLauncher);
            _installBanner.Visible = !SelfInstall.RunningInstalledCopy;

            _updateBanner = MakeBanner("", "UPDATE LAUNCHER", async () => await UpdateLauncherAsync());
            _updateText = (Label)_updateBanner.Controls[0];
            _updateBanner.Visible = false;

            // ---- game folder
            var folderRow = new Panel { Dock = DockStyle.Top, Height = 70, Padding = new Padding(24, 10, 24, 0), BackColor = Theme.Surface };
            folderRow.Controls.Add(new Label { Text = "VALHEIM FOLDER", Font = Theme.UiFont(8.5f, FontStyle.Bold), ForeColor = Theme.Gray,
                                               AutoSize = true, Location = new Point(24, 10) });
            _pathBox = new TextBox { ReadOnly = true, BackColor = Theme.Card, ForeColor = Theme.White, BorderStyle = BorderStyle.FixedSingle,
                                     Location = new Point(24, 32), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                                     Font = Theme.UiFont(10f) };
            _browseBtn = Theme.MakeButton("Browse...", 110, height: 30);
            _browseBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _browseBtn.Click += (s, e) => BrowseForValheim();
            folderRow.Controls.AddRange(new Control[] { _pathBox, _browseBtn });
            folderRow.Layout += (s, e) =>
            {
                _browseBtn.Location = new Point(folderRow.Width - 24 - _browseBtn.Width, 31);
                _pathBox.Width = _browseBtn.Left - 10 - 24;
            };

            // ---- mods header
            var modsHeader = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.Surface };
            modsHeader.Controls.Add(new Label { Text = "MODS", Font = Theme.UiFont(11f, FontStyle.Bold), ForeColor = Theme.White,
                                                AutoSize = true, Location = new Point(24, 12) });
            _summary = new Label { Text = "Loading mod list...", ForeColor = Theme.Gray, AutoSize = true, Location = new Point(84, 14) };
            modsHeader.Controls.Add(_summary);

            // ---- mod list
            _list = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
                Padding = new Padding(24, 0, 24, 0), BackColor = Theme.Surface
            };
            _list.Resize += (s, e) => SizeCards();

            // ---- bottom bar
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 196, BackColor = Theme.Black };
            _busyBar = new BusyBar { Dock = DockStyle.Top };
            var buttons = new FlowLayoutPanel { Location = new Point(24, 18), AutoSize = true, BackColor = Theme.Black, WrapContents = false };
            _applyBtn = Theme.MakeButton("APPLY CHANGES", 180, primary: true, height: 46);
            _applyBtn.Click += async (s, e) => await ApplyAsync();
            _playBtn = Theme.MakeButton("PLAY", 150, primary: true, height: 46);
            _playBtn.Font = Theme.UiFont(13f, FontStyle.Bold);
            _playBtn.Click += (s, e) => Play();
            _refreshBtn = Theme.MakeButton("Check for updates", 170, height: 46);
            _refreshBtn.Click += async (s, e) => await RefreshAsync(true);
            _modsOnBtn = Theme.MakeButton("Mods: ON", 120, height: 46);
            _modsOnBtn.Click += (s, e) => ToggleMods();
            buttons.Controls.AddRange(new Control[] { _applyBtn, _playBtn, _refreshBtn, _modsOnBtn });

            _log = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None,
                BackColor = Theme.Black, ForeColor = Theme.Gray, Font = new Font("Consolas", 9f),
                Location = new Point(24, 78), Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };
            bottom.Controls.AddRange(new Control[] { _busyBar, buttons, _log });
            bottom.Layout += (s, e) => _log.Size = new Size(bottom.Width - 48, bottom.Height - 92);

            // Dock order: last added docks first.
            Controls.Add(_list);
            Controls.Add(modsHeader);
            Controls.Add(folderRow);
            Controls.Add(_updateBanner);
            Controls.Add(_installBanner);
            Controls.Add(accent);
            Controls.Add(header);
            Controls.Add(bottom);
        }

        private Panel MakeBanner(string text, string button, Action onClick)
        {
            var p = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Color.FromArgb(18, 40, 14) };
            var label = new Label { Text = text, ForeColor = Theme.White, AutoSize = false, Location = new Point(24, 10),
                                    Height = 38, TextAlign = ContentAlignment.MiddleLeft };
            var btn = Theme.MakeButton(button, 180, primary: true, height: 34);
            btn.Click += (s, e) => onClick();
            p.Controls.Add(label);
            p.Controls.Add(btn);
            p.Layout += (s, e) =>
            {
                btn.Location = new Point(p.Width - 24 - btn.Width, 12);
                label.Width = btn.Left - 34;
            };
            p.Paint += (s, e) => { using var pen = new Pen(Theme.Toxic); e.Graphics.DrawLine(pen, 0, p.Height - 1, p.Width, p.Height - 1); };
            return p;
        }

        private void SizeCards()
        {
            int w = _list.ClientSize.Width - _list.Padding.Horizontal - (_list.VerticalScroll.Visible ? 2 : 0);
            foreach (ModCard c in _cards) c.Width = Math.Max(400, w);
        }

        private void Log(string line)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(Log), line); return; }
            _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {line}{Environment.NewLine}");
        }

        // ================================================================ startup

        private async Task StartupAsync()
        {
            if (!Installer.IsValheimFolder(_settings.ValheimPath))
            {
                _settings.ValheimPath = Installer.FindValheim();
                if (_settings.ValheimPath != null) _settings.Save();
            }
            _pathBox.Text = _settings.ValheimPath ?? "Valheim not found - click Browse and pick the folder with valheim.exe";
            if (_settings.ValheimPath != null) Log($"Valheim found: {_settings.ValheimPath}");

            SetBusy(true);
            var (mods, note) = await Catalog.LoadAsync();
            if (note != null) Log(note);
            _mods = mods;
            BuildCards();
            SetBusy(false);

            await RefreshAsync(false);
            _ = CheckLauncherUpdateAsync();
        }

        private void BuildCards()
        {
            _list.SuspendLayout();
            _list.Controls.Clear();
            _cards.Clear();
            bool firstRun = _settings.Selected == null;

            // Player-pickable EP mods first, then the required libraries.
            foreach (ModEntry m in _mods.OrderBy(m => m.Library))
            {
                bool selected = m.Library || firstRun || _settings.Selected.Contains(m.Id);
                var card = new ModCard(m, selected);
                card.SelectionChanged += (s, e) => UpdateStatuses();
                _cards.Add(card);
                _list.Controls.Add(card);
            }
            SizeCards();
            _list.ResumeLayout();
        }

        private async Task CheckLauncherUpdateAsync()
        {
            try
            {
                _launcherUpdate = await SelfInstall.CheckForUpdate();
                if (_launcherUpdate == null) return;
                _updateText.Text = $"EP Launcher v{_launcherUpdate.Version} is available (you have v{SelfInstall.CurrentVersion.ToString(3)}).";
                _updateBanner.Visible = true;
            }
            catch { /* not important enough to bother the player */ }
        }

        // ================================================================ status

        private async Task RefreshAsync(bool logIt)
        {
            if (_busy) return;
            SetBusy(true);
            try
            {
                foreach (ModEntry m in _mods) _latest[m.Id] = await Installer.GetLatest(m);
                if (logIt) Log("Checked for updates.");
            }
            finally
            {
                SetBusy(false);
                UpdateStatuses();
            }
        }

        /// <summary>Which libraries the picked mods need (BepInEx, Jotunn...), following dependencies.</summary>
        private HashSet<string> NeededIds()
        {
            var needed = new HashSet<string>();
            var stack = new Stack<string>(_cards.Where(c => !c.Mod.Library && c.Selected).Select(c => c.Mod.Id));
            while (stack.Count > 0)
            {
                string id = stack.Pop();
                if (!needed.Add(id)) continue;
                ModEntry m = _mods.FirstOrDefault(x => x.Id == id);
                foreach (string dep in m?.Dependencies ?? new List<string>()) stack.Push(dep);
            }
            return needed;
        }

        private void UpdateStatuses()
        {
            string valheim = _settings.ValheimPath;
            Dictionary<string, string> installed = valheim != null ? Installer.LoadInstalled(valheim) : new Dictionary<string, string>();
            HashSet<string> needed = NeededIds();
            int changes = 0;

            foreach (ModCard card in _cards)
            {
                ModEntry m = card.Mod;
                bool present = valheim != null && Installer.FilesPresent(valheim, m);
                installed.TryGetValue(m.Id, out string have);
                if (!present) have = null;
                _latest.TryGetValue(m.Id, out RemoteInfo latest);
                bool wanted = needed.Contains(m.Id);

                card.SetVersions(have, latest?.Error == null ? latest?.Version : null);

                if (!wanted && m.Library)
                    card.SetStatus(present ? "Installed" : "Not needed", Theme.Gray);
                else if (!wanted)
                {
                    if (present) { card.SetStatus("Will be removed", Theme.Bad); changes++; }
                    else card.SetStatus("Not installed", Theme.Gray);
                }
                else if (latest == null) card.SetStatus("Checking...", Theme.Gray);
                else if (latest.Error != null) card.SetStatus(latest.Error, Theme.Bad);
                else if (!present) { card.SetStatus("Will be installed", Theme.Warn); changes++; }
                else if (have != latest.Version) { card.SetStatus("Update available", Theme.Warn); changes++; }
                else card.SetStatus("Up to date", Theme.Toxic);
            }

            _summary.Text = valheim == null ? "Pick your Valheim folder to get started."
                : changes > 0 ? $"{changes} change(s) ready. Click APPLY CHANGES."
                : "Everything is up to date. Ready to play.";
            _summary.ForeColor = changes > 0 ? Theme.Warn : Theme.Gray;

            if (valheim != null)
            {
                bool bepPresent = File.Exists(Path.Combine(valheim, "BepInEx", "core", "BepInEx.dll"));
                bool on = Installer.ModsEnabled(valheim) || !bepPresent;
                _modsOnBtn.Text = on ? "Mods: ON" : "Mods: OFF";
                _modsOnBtn.ForeColor = on ? Theme.Toxic : Theme.Gray;
            }
            UpdateButtons();
        }

        // ================================================================ actions

        private async Task ApplyAsync()
        {
            string valheim = _settings.ValheimPath;
            if (_busy || valheim == null) return;
            if (Installer.IsValheimRunning())
            {
                MessageBox.Show(this, "Close Valheim first, then click Apply again.", "Valheim is running",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // Remember the player's picks.
            _settings.Selected = _cards.Where(c => !c.Mod.Library && c.Selected).Select(c => c.Mod.Id).ToList();
            _settings.Save();

            HashSet<string> needed = NeededIds();
            var progress = new Progress<string>(Log);
            Dictionary<string, string> installed = Installer.LoadInstalled(valheim);
            int done = 0, failed = 0;

            SetBusy(true);
            try
            {
                // 1) Remove EP mods the player unticked.
                foreach (ModEntry m in _mods.Where(m => !m.Library && !needed.Contains(m.Id) && Installer.FilesPresent(valheim, m)))
                {
                    try { Installer.Uninstall(valheim, m, progress); done++; }
                    catch (Exception ex) { Log($"Couldn't remove {m.Name}: {ex.Message}"); failed++; }
                }

                // 2) Install / update what's needed. BepInEx first, then libraries, then mods.
                foreach (ModEntry m in _mods.Where(m => needed.Contains(m.Id))
                                            .OrderByDescending(m => m.IsBepInEx).ThenByDescending(m => m.Library))
                {
                    if (!_latest.TryGetValue(m.Id, out RemoteInfo latest) || latest == null || latest.Error != null)
                        _latest[m.Id] = latest = await Installer.GetLatest(m);
                    if (latest.Error != null) { Log($"Skipped {m.Name}: {latest.Error}"); failed++; continue; }

                    installed.TryGetValue(m.Id, out string have);
                    if (Installer.FilesPresent(valheim, m) && have == latest.Version) continue;

                    try { await Installer.Install(valheim, m, latest, progress); done++; }
                    catch (Exception ex) { Log($"Failed to install {m.Name}: {ex.Message}"); failed++; }
                }

                Log(failed == 0 ? (done == 0 ? "Nothing to change." : $"Done. {done} change(s) applied.")
                                : $"Finished with {failed} problem(s). See above.");
            }
            finally
            {
                SetBusy(false);
                UpdateStatuses();
            }
        }

        private void Play()
        {
            if (_settings.ValheimPath == null) return;
            if (Installer.IsValheimRunning()) { Log("Valheim is already running."); return; }
            Log(Installer.ModsEnabled(_settings.ValheimPath) ? "Starting Valheim with mods..." : "Starting Valheim without mods...");
            Installer.LaunchValheim();

            // Get out of the way while playing; WatchGame brings the launcher back afterwards.
            WindowState = FormWindowState.Minimized;
            _launchedAt = DateTime.Now;
            _sawGame = false;
            _gameWatch.Start();
        }

        private void WatchGame()
        {
            bool running = Installer.IsValheimRunning();
            if (running) { _sawGame = true; return; }

            // Valheim never started (Steam error, cancelled) - give up waiting after 2 minutes.
            if (!_sawGame && (DateTime.Now - _launchedAt).TotalMinutes < 2) return;

            _gameWatch.Stop();
            WindowState = FormWindowState.Normal;
            Activate();
            if (_sawGame) Log("Valheim closed.");
            UpdateStatuses();
        }

        private void ToggleMods()
        {
            string valheim = _settings.ValheimPath;
            if (valheim == null || _busy) return;
            if (Installer.IsValheimRunning()) { Log("Close Valheim before switching mods on or off."); return; }
            try
            {
                bool turnOn = !Installer.ModsEnabled(valheim);
                Installer.SetModsEnabled(valheim, turnOn);
                Log(turnOn ? "Mods switched ON." : "Mods switched OFF (plain Valheim). Your mods stay installed.");
            }
            catch (Exception ex) { Log($"Couldn't switch mods: {ex.Message}"); }
            UpdateStatuses();
        }

        private void BrowseForValheim()
        {
            using var dlg = new FolderBrowserDialog { Description = "Select your Valheim folder (the one with valheim.exe)" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            if (!Installer.IsValheimFolder(dlg.SelectedPath))
            {
                MessageBox.Show(this, "That folder doesn't contain valheim.exe.", "Not a Valheim folder",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            _settings.ValheimPath = dlg.SelectedPath;
            _settings.Save();
            _pathBox.Text = dlg.SelectedPath;
            UpdateStatuses();
        }

        private void InstallLauncher()
        {
            try
            {
                SelfInstall.InstallAndRelaunch();
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Couldn't install the launcher: " + ex.Message, "EP Launcher",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async Task UpdateLauncherAsync()
        {
            if (_launcherUpdate == null || _busy) return;
            SetBusy(true);
            Log($"Downloading EP Launcher v{_launcherUpdate.Version}...");
            try { await SelfInstall.UpdateAndRestart(_launcherUpdate); }
            catch (Exception ex) { Log("Launcher update failed: " + ex.Message); SetBusy(false); }
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            _busyBar.Busy = busy;
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            bool hasGame = _settings.ValheimPath != null;
            _applyBtn.Enabled = hasGame && !_busy;
            _playBtn.Enabled = hasGame && !_busy;
            _refreshBtn.Enabled = !_busy;
            _modsOnBtn.Enabled = hasGame && !_busy;
            _browseBtn.Enabled = !_busy;
            foreach (ModCard c in _cards) c.SetEnabled(!_busy);
        }
    }
}
