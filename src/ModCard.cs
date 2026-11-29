namespace EPLauncher
{
    /// <summary>
    /// One mod in the list: a toggle, name, description, version and status.
    /// Library mods (BepInEx, Jotunn) are shown locked as "Required".
    /// </summary>
    public class ModCard : Panel
    {
        public ModEntry Mod { get; }
        public event EventHandler SelectionChanged;

        private readonly Label _toggle, _title, _desc, _version, _status, _tag;
        private bool _selected;

        public ModCard(ModEntry mod, bool selected)
        {
            Mod = mod;
            _selected = mod.Library || selected;

            Height = 84;
            BackColor = Theme.Card;
            Margin = new Padding(0, 0, 0, 10);
            Padding = new Padding(0);
            Cursor = mod.Library ? Cursors.Default : Cursors.Hand;
            DoubleBuffered = true;

            _toggle = new Label { Location = new Point(18, 26), Size = new Size(32, 32), TextAlign = ContentAlignment.MiddleCenter,
                                  Font = Theme.UiFont(13f, FontStyle.Bold) };
            _title = new Label { Text = mod.Name, Location = new Point(64, 12), AutoSize = true,
                                 Font = Theme.UiFont(12.5f, FontStyle.Bold), ForeColor = Theme.White };
            _tag = new Label { Text = mod.Library ? "REQUIRED" : "EP MOD", AutoSize = true, Font = Theme.UiFont(7.5f, FontStyle.Bold),
                               ForeColor = mod.Library ? Theme.Gray : Theme.Toxic, Location = new Point(64, 0) };
            _desc = new Label { Text = mod.Description ?? "", Location = new Point(64, 40), Size = new Size(420, 38),
                                Font = Theme.UiFont(9f), ForeColor = Theme.Gray, AutoEllipsis = true };
            _version = new Label { AutoSize = false, Size = new Size(170, 20), TextAlign = ContentAlignment.MiddleRight,
                                   Font = Theme.UiFont(9f), ForeColor = Theme.Gray, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _status = new Label { AutoSize = false, Size = new Size(170, 22), TextAlign = ContentAlignment.MiddleRight,
                                  Font = Theme.UiFont(9.5f, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right };

            Controls.AddRange(new Control[] { _toggle, _title, _tag, _desc, _version, _status });

            foreach (Control c in Controls) c.Click += (s, e) => Toggle();
            Click += (s, e) => Toggle();
            MouseEnter += (s, e) => BackColor = Theme.CardHover;
            MouseLeave += (s, e) => { if (!ClientRectangle.Contains(PointToClient(Cursor.Position))) BackColor = Theme.Card; };

            Layout += (s, e) =>
            {
                _version.Location = new Point(Width - 190, 16);
                _status.Location = new Point(Width - 190, 42);
                _tag.Location = new Point(_title.Right + 8, 18);
                _desc.Width = Math.Max(200, Width - 64 - 210);
            };
            Paint += (s, e) =>
            {
                using var pen = new Pen(_selected && !Mod.Library ? Theme.Toxic : Theme.Border);
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
                if (_selected && !Mod.Library)
                    using (var bar = new SolidBrush(Theme.Toxic)) e.Graphics.FillRectangle(bar, 0, 0, 4, Height);
            };

            RefreshToggle();
        }

        public bool Selected => _selected;

        public void SetEnabled(bool enabled)
        {
            Enabled = enabled;
            Cursor = Mod.Library || !enabled ? Cursors.Default : Cursors.Hand;
        }

        private void Toggle()
        {
            if (Mod.Library || !Enabled) return;
            _selected = !_selected;
            RefreshToggle();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        private void RefreshToggle()
        {
            if (Mod.Library)
            {
                _toggle.Text = "✓";
                _toggle.BackColor = Theme.Border;
                _toggle.ForeColor = Theme.Gray;
            }
            else
            {
                _toggle.Text = _selected ? "✓" : "";
                _toggle.BackColor = _selected ? Theme.Toxic : Theme.Surface;
                _toggle.ForeColor = Theme.Black;
            }
            Invalidate();
        }

        public void SetVersions(string installed, string latest)
        {
            _version.Text = installed != null
                ? (latest != null && latest != installed ? $"v{installed}  →  v{latest}" : $"v{installed}")
                : (latest != null ? $"Latest v{latest}" : "");
        }

        public void SetStatus(string text, Color color)
        {
            _status.Text = text;
            _status.ForeColor = color;
        }
    }
}
