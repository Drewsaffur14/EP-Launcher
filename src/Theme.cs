namespace EPLauncher
{
    /// <summary>Engaged Productions brand colors: black, gray, white and toxic green.</summary>
    public static class Theme
    {
        public static readonly Color Black = Color.FromArgb(10, 10, 10);
        public static readonly Color Surface = Color.FromArgb(22, 22, 22);       // window background
        public static readonly Color Card = Color.FromArgb(32, 32, 32);          // mod cards, inputs
        public static readonly Color CardHover = Color.FromArgb(40, 40, 40);
        public static readonly Color Border = Color.FromArgb(58, 58, 58);
        public static readonly Color Gray = Color.FromArgb(150, 150, 150);       // secondary text
        public static readonly Color White = Color.FromArgb(242, 242, 242);
        public static readonly Color Toxic = Color.FromArgb(57, 255, 20);        // toxic green accent
        public static readonly Color ToxicDim = Color.FromArgb(40, 150, 20);
        public static readonly Color Warn = Color.FromArgb(255, 196, 0);
        public static readonly Color Bad = Color.FromArgb(255, 82, 82);

        public static Font UiFont(float size, FontStyle style = FontStyle.Regular) => new Font("Segoe UI", size, style);

        /// <summary>Flat EP button. Primary = toxic green with black text.</summary>
        public static Button MakeButton(string text, int width, bool primary = false, int height = 40)
        {
            var b = new Button
            {
                Text = text, Size = new Size(width, height), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                BackColor = primary ? Toxic : Card, ForeColor = primary ? Black : White,
                Font = UiFont(primary ? 10.5f : 10f, primary ? FontStyle.Bold : FontStyle.Regular),
                Margin = new Padding(0, 0, 10, 0)
            };
            b.FlatAppearance.BorderColor = primary ? Toxic : Border;
            b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(120, 255, 90) : CardHover;
            b.FlatAppearance.MouseDownBackColor = primary ? ToxicDim : Border;
            b.EnabledChanged += (s, e) =>
            {
                b.BackColor = b.Enabled ? (primary ? Toxic : Card) : Color.FromArgb(45, 45, 45);
                b.ForeColor = b.Enabled ? (primary ? Black : White) : Gray;
            };
            return b;
        }
    }

    /// <summary>A thin animated toxic-green bar shown while the launcher is busy.</summary>
    public class BusyBar : Control
    {
        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer { Interval = 15 };
        private int _offset;
        private bool _busy;

        public BusyBar()
        {
            DoubleBuffered = true;
            Height = 4;
            BackColor = Theme.Black;
            _timer.Tick += (s, e) => { _offset = (_offset + 6) % Math.Max(1, Width + 160); Invalidate(); };
        }

        public bool Busy
        {
            get => _busy;
            set { _busy = value; _timer.Enabled = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Black);
            if (!_busy) return;
            using var brush = new SolidBrush(Theme.Toxic);
            e.Graphics.FillRectangle(brush, _offset - 160, 0, 160, Height);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
