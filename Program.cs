using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Management;
using Microsoft.Win32;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Timer = System.Windows.Forms.Timer;
using System.Windows.Forms;

namespace AMDHandheldDriverInstaller
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--apply-update")
            {
                AppUpdater.Apply(args);
                return;
            }
            if (args.Length > 0 && args[0] == "--finish-update")
            {
                try { AppUpdater.Finish(args); }
                catch (Exception ex)
                {
                    MessageBox.Show("The update was installed, but its temporary files could not be removed:\n\n" + ex.Message,
                        "AMD Handheld Driver Installer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            bool created;
            using (Mutex m = new Mutex(true, "AMDHandheldDriverInstaller.GUI", out created))
            {
                if (!created) return;

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                bool admin = false;
                try
                {
                    admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
                }
                catch { }
                if (!admin)
                {
                    MessageBox.Show("This tool needs administrator rights. Right-click the exe and choose \"Run as administrator\".",
                        "AMD Handheld Driver Installer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                Application.Run(new MainForm());
            }
        }
    }

    static class UI
    {
        public static readonly Color Bg = Color.FromArgb(20, 20, 20);
        public static readonly Color Card = Color.FromArgb(30, 30, 30);
        public static readonly Color CardBorder = Color.FromArgb(46, 46, 46);
        public static readonly Color Console = Color.FromArgb(14, 14, 14);
        public static readonly Color Fg = Color.FromArgb(235, 235, 235);
        public static readonly Color Muted = Color.FromArgb(160, 160, 160);
        public static readonly Color Accent = Color.FromArgb(240, 88, 88);
        public static readonly Color Accent2 = Color.FromArgb(184, 32, 38);
        public static readonly Color Primary = Color.FromArgb(184, 32, 38);
        public static readonly Color PrimaryHover = Color.FromArgb(203, 48, 53);
        public static readonly Color Good = Color.FromArgb(61, 220, 132);
        public static readonly Color Warn = Color.FromArgb(255, 200, 87);
        public static readonly Color Bad = Color.FromArgb(255, 107, 107);
        public static readonly Color Btn2 = Color.FromArgb(48, 48, 48);
        public static readonly Color Btn2Hover = Color.FromArgb(64, 64, 64);

        public static void ConfigureComboBox(ComboBox combo)
        {
            combo.DrawMode = DrawMode.OwnerDrawFixed;
            combo.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                bool selected = combo.Enabled && (e.State & DrawItemState.Selected) != 0;
                bool highContrast = SystemInformation.HighContrast;
                Color background = highContrast
                    ? (selected ? SystemColors.Highlight : SystemColors.Window)
                    : (selected ? Primary : combo.BackColor);
                Color foreground = highContrast
                    ? (!combo.Enabled ? SystemColors.GrayText : selected ? SystemColors.HighlightText : SystemColors.WindowText)
                    : (!combo.Enabled ? Muted : selected ? Color.White : combo.ForeColor);
                using (SolidBrush brush = new SolidBrush(background)) e.Graphics.FillRectangle(brush, e.Bounds);
                if (e.Index >= 0 && e.Index < combo.Items.Count)
                {
                    Rectangle textBounds = e.Bounds;
                    textBounds.Inflate(-4, 0);
                    TextRenderer.DrawText(e.Graphics, combo.GetItemText(combo.Items[e.Index]), e.Font ?? combo.Font,
                        textBounds, foreground, TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
                e.DrawFocusRectangle();
            };
        }

        public static int ChoiceGlyphSize(Font font)
        {
            return Math.Max(13, (int)Math.Round(font.Height * 0.85));
        }

        public static Size ChoicePreferredSize(Control control)
        {
            Size text = TextRenderer.MeasureText(control.Text, control.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            int glyph = ChoiceGlyphSize(control.Font);
            return new Size(glyph + 6 + text.Width, Math.Max(glyph, text.Height) + 2);
        }

        public static void DrawChoice(Control control, PaintEventArgs e, bool radio, CheckState state, bool showFocus)
        {
            Graphics g = e.Graphics;
            g.Clear(control.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int size = Math.Min(ChoiceGlyphSize(control.Font), control.ClientSize.Height - 2);
            if (size <= 2) return;
            Rectangle glyph = new Rectangle(1, (control.ClientSize.Height - size) / 2, size - 1, size - 1);
            bool selected = state != CheckState.Unchecked;
            Color border = control.Enabled && selected ? Primary : Muted;
            using (SolidBrush fill = new SolidBrush(control.Enabled && selected ? Primary : Bg))
            using (Pen outline = new Pen(border))
            {
                if (radio) { g.FillEllipse(fill, glyph); g.DrawEllipse(outline, glyph); }
                else { g.FillRectangle(fill, glyph); g.DrawRectangle(outline, glyph); }
            }
            if (selected)
            {
                Color mark = control.Enabled ? Color.White : Muted;
                if (radio)
                {
                    int inset = Math.Max(3, size / 3);
                    Rectangle dot = Rectangle.Inflate(glyph, -inset, -inset);
                    using (SolidBrush brush = new SolidBrush(mark)) g.FillEllipse(brush, dot);
                }
                else if (state == CheckState.Indeterminate)
                {
                    using (Pen pen = new Pen(mark, Math.Max(1f, size / 8f)))
                        g.DrawLine(pen, glyph.Left + size / 4, glyph.Top + size / 2, glyph.Right - size / 4, glyph.Top + size / 2);
                }
                else
                {
                    using (Pen pen = new Pen(mark, Math.Max(1.5f, size / 8f)))
                        g.DrawLines(pen, new Point[] {
                            new Point(glyph.Left + size / 4, glyph.Top + size / 2),
                            new Point(glyph.Left + size * 2 / 5, glyph.Bottom - size / 4),
                            new Point(glyph.Right - size / 5, glyph.Top + size / 4) });
                }
            }
            Rectangle textBounds = new Rectangle(glyph.Right + 6, 0,
                Math.Max(0, control.ClientSize.Width - glyph.Right - 6), control.ClientSize.Height);
            TextRenderer.DrawText(g, control.Text, control.Font, textBounds, control.Enabled ? control.ForeColor : Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            if (showFocus && textBounds.Width > 0) ControlPaint.DrawFocusRectangle(g, textBounds, control.ForeColor, control.BackColor);
        }

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    class ThemedCheckBox : CheckBox
    {
        public ThemedCheckBox()
        {
            if (!SystemInformation.HighContrast) SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
        public override Size GetPreferredSize(Size proposedSize)
        {
            return SystemInformation.HighContrast ? base.GetPreferredSize(proposedSize) : UI.ChoicePreferredSize(this);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (SystemInformation.HighContrast) base.OnPaint(e);
            else UI.DrawChoice(this, e, false, CheckState, Focused && ShowFocusCues);
        }
        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
        protected override void OnCheckStateChanged(EventArgs e) { base.OnCheckStateChanged(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }

    class ThemedRadioButton : RadioButton
    {
        public ThemedRadioButton()
        {
            if (!SystemInformation.HighContrast) SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
        public override Size GetPreferredSize(Size proposedSize)
        {
            return SystemInformation.HighContrast ? base.GetPreferredSize(proposedSize) : UI.ChoicePreferredSize(this);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (SystemInformation.HighContrast) base.OnPaint(e);
            else UI.DrawChoice(this, e, true, Checked ? CheckState.Checked : CheckState.Unchecked, Focused && ShowFocusCues);
        }
        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }

    // Rounded panel used for the "cards".
    class Card : Panel
    {
        public Color BorderColor = UI.CardBorder;
        public int Radius = 12;

        public Card()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color parentBg = Parent != null ? Parent.BackColor : Color.Black;
            e.Graphics.Clear(parentBg);
            if (Width < 4 || Height < 4) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath p = UI.Round(r, Radius))
            using (SolidBrush b = new SolidBrush(BackColor))
            using (Pen pen = new Pen(BorderColor))
            {
                e.Graphics.FillPath(b, p);
                e.Graphics.DrawPath(pen, p);
            }
        }
    }

    // Small status pill shown in the header.
    class Chip : Control
    {
        Color tone = UI.Muted;

        public Chip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(130, 30);
            Font = new Font("Segoe UI Semibold", 9.5f);
        }

        public void SetState(string text, Color c)
        {
            Text = text;
            tone = c;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : UI.Bg);
            if (Width < 4 || Height < 4) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath p = UI.Round(r, Height / 2 - 1))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(40, tone)))
            using (Pen pen = new Pen(Color.FromArgb(120, tone)))
            using (SolidBrush dot = new SolidBrush(tone))
            {
                g.FillPath(fill, p);
                g.DrawPath(pen, p);
                g.FillEllipse(dot, 14, Height / 2 - 3, 7, 7);
            }
            Rectangle tr = new Rectangle(26, 0, Width - 30, Height);
            TextRenderer.DrawText(g, Text, Font, tr, tone,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    // Slim animated progress bar.
    class SlimProgress : Control
    {
        float shown;
        float target;
        float phase;
        bool busy;
        Color fillColor = UI.Accent;
        Timer timer;

        public SlimProgress()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 10;
            timer = new Timer();
            timer.Interval = 16;
            timer.Tick += delegate
            {
                bool changed = false;
                if (Math.Abs(shown - target) > 0.05f)
                {
                    shown += (target - shown) * 0.12f;
                    changed = true;
                }
                if (busy)
                {
                    phase += 0.012f;
                    if (phase > 1f) phase = 0f;
                    changed = true;
                }
                if (changed) Invalidate();
            };
            timer.Start();
        }

        public int Value
        {
            get { return (int)target; }
            set { target = Math.Max(0, Math.Min(100, value)); }
        }

        public bool Busy
        {
            get { return busy; }
            set { busy = value; Invalidate(); }
        }

        public Color FillColor
        {
            get { return fillColor; }
            set { fillColor = value; Invalidate(); }
        }

        public void Reset()
        {
            shown = 0;
            target = 0;
            phase = 0;
            busy = false;
            fillColor = UI.Accent;
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && timer != null)
            {
                timer.Stop();
                timer.Dispose();
                timer = null;
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : UI.Bg);
            if (Width < 8 || Height < 4) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle track = new Rectangle(0, 0, Width - 1, Height - 1);
            int rad = Height / 2;
            using (GraphicsPath tp = UI.Round(track, rad))
            using (SolidBrush tb = new SolidBrush(Color.FromArgb(44, 44, 44)))
            {
                g.FillPath(tb, tp);
            }

            int fw = (int)Math.Round((Width - 1) * (shown / 100f));
            if (fw < Height) fw = shown > 0.5f ? Height : 0;
            if (fw <= 0) return;

            Rectangle fr = new Rectangle(0, 0, Math.Min(fw, Width - 1), Height - 1);
            using (GraphicsPath fp = UI.Round(fr, rad))
            {
                Color c2 = fillColor == UI.Accent ? UI.Accent2 : fillColor;
                using (LinearGradientBrush lb = new LinearGradientBrush(
                    new Rectangle(0, 0, Math.Max(fr.Width, 2), Height), fillColor, c2, LinearGradientMode.Horizontal))
                {
                    g.FillPath(lb, fp);
                }
                if (busy)
                {
                    int band = Math.Max(40, fr.Width / 3);
                    int x = (int)(phase * (fr.Width + band)) - band;
                    GraphicsState st = g.Save();
                    g.SetClip(fp, CombineMode.Replace);
                    using (LinearGradientBrush sb = new LinearGradientBrush(
                        new Rectangle(x, 0, band, Height), Color.FromArgb(0, 255, 255, 255), Color.FromArgb(110, 255, 255, 255),
                        LinearGradientMode.Horizontal))
                    {
                        ColorBlend cb = new ColorBlend(3);
                        cb.Colors = new Color[] { Color.FromArgb(0, 255, 255, 255), Color.FromArgb(110, 255, 255, 255), Color.FromArgb(0, 255, 255, 255) };
                        cb.Positions = new float[] { 0f, 0.5f, 1f };
                        sb.InterpolationColors = cb;
                        g.FillRectangle(sb, new Rectangle(x, 0, band, Height));
                    }
                    g.Restore(st);
                }
            }
        }
    }

    class MainForm : Form
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll")]
        static extern bool ChangeWindowMessageFilterEx(IntPtr hWnd, uint msg, uint action, IntPtr changeInfo);

        enum Mode { Full, SoftwareOnly, PatchOnly, Revert }

        // ---- UI ----
        Panel header, body;
        Chip chip;
        TextBox txtPath;
        Button btnBrowse, btnReleases, btnRun, btnCancel, btnLog, btnExportInfo, btnUpdate;
        Label lblHint, lblModeInfo, lblStep, lblTime, lblDevHint, lblDevCap;
        LinkLabel lnkDeviceReport;
        RadioButton rbFull, rbSoft, rbPatch, rbRevert;
        CheckBox chkSoft, chkForce, chkBlockDriverUpdates;
        ComboBox cmbDevice;
        Card cardDev;
        SlimProgress bar;
        RichTextBox log;
        Card cardSrc, cardMode, logCard;
        TableLayoutPanel main, prog, deviceGrid;
        Timer clock;

        // ---- state ----
        Process proc;
        bool running;
        bool cancelled;
        bool sawError;
        bool progressView;
        bool showDeviceGuidance;
        bool updateChecking, updating;
        readonly bool checkUpdatesOnStartup;
        int progressValue;
        float layoutScaleY = 1f;
        float layoutScaleX = 1f;
        float[] setupRowHeights;
        float progressRowHeight;
        int bodyMinWidth;
        DateTime started;
        string tempDir;
        Mode runMode;

        static readonly string LogPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            @"AMDHandheldDriverInstaller\last-run.log");

        public MainForm() : this(true) { }

        internal MainForm(bool checkUpdatesOnStartup)
        {
            this.checkUpdatesOnStartup = checkUpdatesOnStartup;
            AutoScaleMode = AutoScaleMode.None;
            Text = "AMD Handheld Driver Installer";
            Font = new Font("Segoe UI", 9.5f);
            BackColor = UI.Bg;
            ForeColor = UI.Fg;
            ClientSize = new Size(860, 780);
            MinimumSize = new Size(760, 560);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            AllowDrop = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildUi();
            using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero))
                ScaleForDpi(new SizeF(graphics.DpiX / 96f, graphics.DpiY / 96f));
            WireEvents();
            AutoDetectInstaller();
            DetectDevice();
            UpdateUi();
            AppendLog("Ready. Select an option and press Install.", UI.Muted);
            if (AppendLogDeferred.Length > 0) AppendLog(AppendLogDeferred, UI.Muted);
            AppendLog("Everything the installer does is shown here. Full log: " + LogPath, UI.Muted);
        }

        internal void ScaleForDpi(SizeF scale)
        {
            if (scale.Width != 1f || scale.Height != 1f) Scale(scale);
            layoutScaleX *= scale.Width;
            layoutScaleY *= scale.Height;
            bodyMinWidth = (int)Math.Ceiling(700 * layoutScaleX);
            setupRowHeights = new float[] { main.RowStyles[0].Height, main.RowStyles[1].Height, main.RowStyles[2].Height };
            progressRowHeight = 60f * layoutScaleY;
            SetProgressView(false);
        }

        internal void FitToWorkingArea(Rectangle area)
        {
            MinimumSize = new Size(Math.Min(MinimumSize.Width, area.Width),
                Math.Min(MinimumSize.Height, area.Height));
            int width = Math.Min(Width, area.Width);
            int height = Math.Min(Height, area.Height);
            if (width != Width || height != Height)
            {
                Size = new Size(width, height);
                Location = new Point(area.Left + (area.Width - width) / 2,
                    area.Top + (area.Height - height) / 2);
            }
        }

        // ------------------------------------------------------------ UI construction

        static Label MakeLabel(string text, Font font, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = font;
            l.ForeColor = color;
            l.AutoSize = false;
            l.Dock = DockStyle.Fill;
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.Margin = new Padding(0);
            return l;
        }

        static Button MakeButton(string text, Color back, Color hover, int width)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = hover;
            b.FlatAppearance.MouseDownBackColor = hover;
            b.UseVisualStyleBackColor = false;
            b.BackColor = back;
            b.ForeColor = Color.White;
            b.Font = new Font("Segoe UI Semibold", 10f);
            b.Cursor = Cursors.Hand;
            b.Size = new Size(width, 42);
            return b;
        }

        static TableLayoutPanel MakeGrid()
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.Margin = new Padding(0);
            t.Padding = new Padding(0);
            return t;
        }

        void BuildUi()
        {
            SuspendLayout();

            // ---------- body ----------
            body = new Panel();
            body.Dock = DockStyle.Fill;
            body.Padding = new Padding(24, 4, 24, 4);
            body.AutoScroll = true;
            body.BackColor = UI.Bg;

            main = MakeGrid();
            main.ColumnCount = 1;
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            main.RowCount = 5;
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 124f));
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 130f));
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 234f));
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 60f));
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // ----- device card -----
            cardDev = new Card();
            cardDev.Dock = DockStyle.Fill;
            cardDev.BackColor = UI.Card;
            cardDev.Padding = new Padding(20, 10, 20, 8);
            cardDev.Margin = new Padding(0, 0, 0, 12);

            deviceGrid = MakeGrid();
            deviceGrid.ColumnCount = 1;
            deviceGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            deviceGrid.RowCount = 4;
            deviceGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
            deviceGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
            deviceGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 24f));
            deviceGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 0f));
            lblDevCap = MakeLabel("YOUR DEVICE", new Font("Segoe UI Semibold", 8.5f), UI.Muted);
            TableLayoutPanel deviceHeading = MakeGrid();
            deviceHeading.ColumnCount = 2;
            deviceHeading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            deviceHeading.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            deviceHeading.Controls.Add(lblDevCap, 0, 0);
            btnExportInfo = MakeButton("Export device info", UI.Btn2, UI.Btn2Hover, 140);
            btnExportInfo.Font = new Font("Segoe UI Semibold", 8.5f);
            btnExportInfo.Height = 26;
            btnExportInfo.Margin = new Padding(6, 0, 0, 0);
            btnExportInfo.Anchor = AnchorStyles.Right;
            btnExportInfo.Visible = false;
            deviceHeading.Controls.Add(btnExportInfo, 1, 0);
            deviceGrid.Controls.Add(deviceHeading, 0, 0);

            cmbDevice = new ComboBox();
            UI.ConfigureComboBox(cmbDevice);
            cmbDevice.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbDevice.FlatStyle = FlatStyle.Flat;
            cmbDevice.BackColor = UI.Bg;
            cmbDevice.ForeColor = UI.Fg;
            cmbDevice.Font = new Font("Segoe UI", 10.5f);
            cmbDevice.Width = 380;
            cmbDevice.Anchor = AnchorStyles.Left;
            cmbDevice.Margin = new Padding(0);
            cmbDevice.Items.Add("Legion Go 2  (Z2 Extreme)");
            cmbDevice.Items.Add("Legion Go  (Z1 / Z1 Extreme)");
            cmbDevice.Items.Add("Legion Go S  (Z2 Go / Z1 Extreme)");
            deviceGrid.Controls.Add(cmbDevice, 0, 1);

            lblDevHint = MakeLabel("", new Font("Segoe UI", 9f), UI.Muted);
            deviceGrid.Controls.Add(lblDevHint, 0, 2);
            lnkDeviceReport = new LinkLabel();
            lnkDeviceReport.Text = "Export device info, review it, then attach it to a GitHub issue.";
            lnkDeviceReport.LinkArea = new LinkArea(lnkDeviceReport.Text.IndexOf("GitHub issue", StringComparison.Ordinal), "GitHub issue".Length);
            lnkDeviceReport.Font = new Font("Segoe UI", 9f);
            lnkDeviceReport.ForeColor = UI.Warn;
            lnkDeviceReport.LinkColor = UI.Accent;
            lnkDeviceReport.ActiveLinkColor = UI.Accent2;
            lnkDeviceReport.VisitedLinkColor = UI.Accent;
            lnkDeviceReport.Dock = DockStyle.Fill;
            lnkDeviceReport.TextAlign = ContentAlignment.MiddleLeft;
            lnkDeviceReport.Margin = new Padding(0);
            lnkDeviceReport.Visible = false;
            deviceGrid.Controls.Add(lnkDeviceReport, 0, 3);

            cardDev.Controls.Add(deviceGrid);
            main.Controls.Add(cardDev, 0, 0);

            // ----- source card -----
            cardSrc = new Card();
            cardSrc.Dock = DockStyle.Fill;
            cardSrc.BackColor = UI.Card;
            cardSrc.Padding = new Padding(20, 10, 20, 8);
            cardSrc.Margin = new Padding(0, 0, 0, 12);

            TableLayoutPanel src = MakeGrid();
            src.ColumnCount = 2;
            src.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            src.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230f));
            src.RowCount = 3;
            src.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
            src.RowStyles.Add(new RowStyle(SizeType.Absolute, 44f));
            src.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));

            Label capSrc = MakeLabel("AMD ADRENALIN INSTALLER", new Font("Segoe UI Semibold", 8.5f), UI.Muted);
            src.Controls.Add(capSrc, 0, 0);
            src.SetColumnSpan(capSrc, 2);

            txtPath = new TextBox();
            txtPath.BorderStyle = BorderStyle.FixedSingle;
            txtPath.BackColor = UI.Bg;
            txtPath.ForeColor = UI.Fg;
            txtPath.Font = new Font("Segoe UI", 10.5f);
            txtPath.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            txtPath.Margin = new Padding(0, 0, 10, 0);
            src.Controls.Add(txtPath, 0, 1);

            btnBrowse = MakeButton("Browse...", UI.Btn2, UI.Btn2Hover, 106);
            btnBrowse.Height = 34;
            btnBrowse.Margin = new Padding(0);
            btnReleases = MakeButton("AMD releases", UI.Btn2, UI.Btn2Hover, 115);
            btnReleases.Height = 34;
            btnReleases.Margin = new Padding(8, 0, 0, 0);
            FlowLayoutPanel sourceButtons = new FlowLayoutPanel();
            sourceButtons.Dock = DockStyle.Fill;
            sourceButtons.Margin = new Padding(0);
            sourceButtons.WrapContents = false;
            sourceButtons.Controls.Add(btnBrowse);
            sourceButtons.Controls.Add(btnReleases);
            src.Controls.Add(sourceButtons, 1, 1);

            lblHint = MakeLabel("", new Font("Segoe UI", 9f), UI.Muted);
            src.Controls.Add(lblHint, 0, 2);
            src.SetColumnSpan(lblHint, 2);

            cardSrc.Controls.Add(src);
            main.Controls.Add(cardSrc, 0, 1);

            // ----- mode card -----
            cardMode = new Card();
            cardMode.Dock = DockStyle.Fill;
            cardMode.BackColor = UI.Card;
            cardMode.Padding = new Padding(20, 10, 20, 8);
            cardMode.Margin = new Padding(0, 0, 0, 12);

            TableLayoutPanel md = MakeGrid();
            md.ColumnCount = 2;
            md.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            md.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            md.RowCount = 6;
            md.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
            md.RowStyles.Add(new RowStyle(SizeType.Absolute, 32f));
            md.RowStyles.Add(new RowStyle(SizeType.Absolute, 32f));
            md.RowStyles.Add(new RowStyle(SizeType.Absolute, 34f));
            md.RowStyles.Add(new RowStyle(SizeType.Absolute, 34f));
            md.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Label capMode = MakeLabel("WHAT TO DO", new Font("Segoe UI Semibold", 8.5f), UI.Muted);
            md.Controls.Add(capMode, 0, 0);
            md.SetColumnSpan(capMode, 2);

            rbFull = MakeRadio("Driver install  (driver + patch)");
            rbSoft = MakeRadio("AMD Software only  (use after the restart)");
            rbPatch = MakeRadio("Patch only  (driver already installed by hand)");
            rbRevert = MakeRadio("Revert driver patch and Windows updates");
            rbFull.Checked = true;
            md.Controls.Add(rbFull, 0, 1);
            md.Controls.Add(rbSoft, 1, 1);
            md.Controls.Add(rbPatch, 0, 2);
            md.Controls.Add(rbRevert, 1, 2);

            chkSoft = MakeCheck("Also install AMD Software (Adrenalin)");
            chkForce = MakeCheck("Force reinstall even if already installed");
            chkSoft.Checked = true;
            chkForce.Checked = true;
            md.Controls.Add(chkSoft, 0, 3);
            md.Controls.Add(chkForce, 1, 3);

            chkBlockDriverUpdates = MakeCheck("Block Windows Driver updates");
            chkBlockDriverUpdates.Checked = true;
            md.Controls.Add(chkBlockDriverUpdates, 0, 4);
            md.SetColumnSpan(chkBlockDriverUpdates, 2);

            lblModeInfo = MakeLabel("", new Font("Segoe UI", 9f), UI.Muted);
            lblModeInfo.TextAlign = ContentAlignment.TopLeft;
            md.Controls.Add(lblModeInfo, 0, 5);
            md.SetColumnSpan(lblModeInfo, 2);

            cardMode.Controls.Add(md);
            main.Controls.Add(cardMode, 0, 2);

            // ----- progress -----
            prog = MakeGrid();
            prog.Margin = new Padding(4, 0, 4, 10);
            prog.ColumnCount = 2;
            prog.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            prog.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90f));
            prog.RowCount = 2;
            prog.RowStyles.Add(new RowStyle(SizeType.Absolute, 30f));
            prog.RowStyles.Add(new RowStyle(SizeType.Absolute, 16f));

            lblStep = MakeLabel("Waiting to start", new Font("Segoe UI Semibold", 10f), UI.Fg);
            prog.Controls.Add(lblStep, 0, 0);

            lblTime = MakeLabel("", new Font("Segoe UI", 10f), UI.Muted);
            lblTime.TextAlign = ContentAlignment.MiddleRight;
            prog.Controls.Add(lblTime, 1, 0);

            bar = new SlimProgress();
            bar.Dock = DockStyle.Fill;
            bar.Margin = new Padding(0, 2, 0, 2);
            bar.BackColor = UI.Bg;
            prog.Controls.Add(bar, 0, 1);
            prog.SetColumnSpan(bar, 2);

            main.Controls.Add(prog, 0, 3);

            // ----- log -----
            logCard = new Card();
            logCard.Dock = DockStyle.Fill;
            logCard.BackColor = UI.Console;
            logCard.Padding = new Padding(14, 12, 10, 10);
            logCard.Margin = new Padding(0, 0, 0, 8);

            log = new RichTextBox();
            log.Dock = DockStyle.Fill;
            log.BackColor = UI.Console;
            log.ForeColor = UI.Fg;
            log.BorderStyle = BorderStyle.None;
            log.ReadOnly = true;
            log.Font = new Font("Consolas", 9.5f);
            log.ScrollBars = RichTextBoxScrollBars.Vertical;
            log.HideSelection = false;
            log.DetectUrls = false;
            logCard.Controls.Add(log);
            main.Controls.Add(logCard, 0, 4);

            body.Controls.Add(main);

            // ---------- footer ----------
            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 74;
            footer.BackColor = UI.Bg;
            footer.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(UI.CardBorder))
                {
                    e.Graphics.DrawLine(p, 0, 0, footer.Width, 0);
                }
            };

            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.FlowDirection = FlowDirection.RightToLeft;
            flow.WrapContents = false;
            flow.Padding = new Padding(24, 15, 24, 0);
            flow.BackColor = UI.Bg;

            btnRun = MakeButton("Install", UI.Primary, UI.PrimaryHover, 170);
            btnRun.Margin = new Padding(10, 0, 0, 0);
            btnCancel = MakeButton("Cancel", UI.Btn2, UI.Btn2Hover, 110);
            btnCancel.Margin = new Padding(10, 0, 0, 0);
            btnLog = MakeButton("Open log", UI.Btn2, UI.Btn2Hover, 120);
            btnLog.Margin = new Padding(10, 0, 0, 0);
            flow.Controls.Add(btnRun);
            flow.Controls.Add(btnCancel);
            flow.Controls.Add(btnLog);
            footer.Controls.Add(flow);

            // ---------- header ----------
            header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 152;
            header.BackColor = UI.Bg;
            header.Paint += PaintHeader;

            chip = new Chip();
            chip.BackColor = UI.Bg;
            chip.SetState("Ready", UI.Accent);
            header.Controls.Add(chip);
            btnUpdate = MakeButton("Check updates", UI.Btn2, UI.Btn2Hover, 145);
            btnUpdate.Height = 30;
            btnUpdate.Font = new Font("Segoe UI Semibold", 9f);
            header.Controls.Add(btnUpdate);
            header.Resize += delegate { PlaceChip(); };

            // Fill control first, then the docked edges.
            Controls.Add(body);
            Controls.Add(footer);
            Controls.Add(header);

            PlaceChip();
            ResumeLayout(true);
        }

        RadioButton MakeRadio(string text)
        {
            RadioButton r = new ThemedRadioButton();
            r.Text = text;
            r.AutoSize = true;
            r.ForeColor = UI.Fg;
            r.Anchor = AnchorStyles.Left;
            r.Margin = new Padding(0);
            r.Cursor = Cursors.Hand;
            return r;
        }

        CheckBox MakeCheck(string text)
        {
            CheckBox c = new ThemedCheckBox();
            c.Text = text;
            c.AutoSize = true;
            c.ForeColor = UI.Fg;
            c.Anchor = AnchorStyles.Left;
            c.Margin = new Padding(0);
            c.Cursor = Cursors.Hand;
            return c;
        }

        void PlaceChip()
        {
            if (chip == null || header == null) return;
            chip.Location = new Point(header.ClientSize.Width - chip.Width - 28, (header.ClientSize.Height - chip.Height) / 2);
            if (btnUpdate != null)
            {
                int inset = (int)Math.Round(12f * header.ClientSize.Height / 152f);
                btnUpdate.Location = new Point(header.ClientSize.Width - btnUpdate.Width - inset,
                    header.ClientSize.Height - btnUpdate.Height - inset);
            }
        }

        void DrawHeaderIcon(Graphics g, Rectangle bounds)
        {
            using (Stream stream = typeof(MainForm).Assembly.GetManifestResourceStream("AppIcon.ico"))
            {
                if (stream == null) throw new InvalidOperationException("The embedded application icon is missing.");
                using (BinaryReader reader = new BinaryReader(stream))
                {
                    if (reader.ReadUInt16() != 0 || reader.ReadUInt16() != 1)
                        throw new InvalidDataException("The embedded application icon is invalid.");
                    int count = reader.ReadUInt16();
                    int selectedSize = 0;
                    uint selectedOffset = 0, selectedLength = 0;
                    for (int i = 0; i < count; i++)
                    {
                        int width = reader.ReadByte();
                        int height = reader.ReadByte();
                        if (width == 0) width = 256;
                        if (height == 0) height = 256;
                        reader.ReadBytes(6);
                        uint length = reader.ReadUInt32();
                        uint offset = reader.ReadUInt32();
                        int size = Math.Min(width, height);
                        bool better = selectedSize == 0 ||
                            (size > bounds.Width && (selectedSize <= bounds.Width || size < selectedSize)) ||
                            (selectedSize <= bounds.Width && size > selectedSize);
                        if (better) { selectedSize = size; selectedOffset = offset; selectedLength = length; }
                    }
                    if (selectedSize == 0 || selectedLength < 2 || selectedOffset + (long)selectedLength > stream.Length)
                        throw new InvalidDataException("The embedded application icon has an invalid frame.");
                    stream.Position = selectedOffset;
                    bool png = reader.ReadByte() == 0x89 && reader.ReadByte() == 0x50;
                    stream.Position = png ? selectedOffset : 0;
                    if (png)
                    {
                        using (MemoryStream frame = new MemoryStream(reader.ReadBytes(checked((int)selectedLength))))
                        using (Image image = Image.FromStream(frame))
                            g.DrawImage(image, bounds);
                    }
                    else
                    {
                        using (Icon icon = new Icon(stream, new Size(selectedSize, selectedSize)))
                            g.DrawIcon(icon, bounds);
                    }
                }
            }
        }

        void PaintHeader(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = g.DpiX / 96f;
            int bx = (int)(24 * s), by = (int)(12 * s), bs = (int)(128 * s);
            Rectangle badge = new Rectangle(bx, by, bs, bs);
            DrawHeaderIcon(g, badge);
            int tx = bx + bs + (int)(18 * s);
            using (Font tf = new Font("Segoe UI Semibold", 17f))
            {
                TextRenderer.DrawText(g, "AMD Handheld Driver Installer", tf, new Point(tx, (int)(48 * s)), UI.Fg,
                    TextFormatFlags.NoPadding);
            }
            using (Font sf = new Font("Segoe UI", 9.5f))
            {
                TextRenderer.DrawText(g, "Official AMD Adrenalin driver  \u00B7  driver patch  \u00B7  AMD Software", sf,
                    new Point(tx, (int)(82 * s)), UI.Muted, TextFormatFlags.NoPadding);
            }
        }

        // ------------------------------------------------------------ events / window glue

        void WireEvents()
        {
            btnBrowse.Click += delegate { BrowseForInstaller(); };
            btnReleases.Click += delegate
            {
                using (AmdReleasePicker picker = new AmdReleasePicker())
                    if (picker.ShowDialog(this) == DialogResult.OK)
                        txtPath.Text = picker.DownloadedFile;
            };
            btnRun.Click += delegate
            {
                if (progressView)
                {
                    if (!running) { SetProgressView(false); UpdateUi(); }
                }
                else StartRun();
            };
            btnCancel.Click += delegate { CancelRun(); };
            btnLog.Click += delegate { OpenLog(); };
            btnUpdate.Click += delegate { CheckForAppUpdates(false); };
            btnExportInfo.Click += delegate { ExportDeviceInfo(); };
            lnkDeviceReport.LinkClicked += delegate
            {
                try { Process.Start(new ProcessStartInfo(DeviceIssuesUrl) { UseShellExecute = true }); }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Could not open GitHub issues. Open this address in your browser:\n\n" +
                        DeviceIssuesUrl + "\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            EventHandler modeChanged = delegate { UpdateUi(); };
            rbFull.CheckedChanged += modeChanged;
            rbSoft.CheckedChanged += modeChanged;
            rbPatch.CheckedChanged += modeChanged;
            rbRevert.CheckedChanged += modeChanged;
            cmbDevice.SelectedIndexChanged += delegate
            {
                if (cmbDevice.SelectedIndex >= 0)
                {
                    lblDevCap.Text = "YOUR DEVICE  -  MANUALLY SELECTED";
                    lblDevCap.ForeColor = UI.Warn;
                }
                modeChanged(null, EventArgs.Empty);
            };

            txtPath.TextChanged += delegate { if (!running) ValidatePathHint(false); };

            DragEnter += delegate(object s, DragEventArgs e)
            {
                if (!running && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            DragDrop += delegate(object s, DragEventArgs e)
            {
                if (running) return;
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0 && files[0].EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    txtPath.Text = files[0];
                    if (rbPatch.Checked || rbRevert.Checked) rbFull.Checked = true;
                }
            };

            Shown += delegate
            {
                FitToWorkingArea(Screen.FromControl(this).WorkingArea);
                if (checkUpdatesOnStartup) CheckForAppUpdates(true);
            };

            clock = new Timer();
            clock.Interval = 1000;
            clock.Tick += delegate
            {
                TimeSpan t = DateTime.Now - started;
                lblTime.Text = string.Format("{0:00}:{1:00}", (int)t.TotalMinutes, t.Seconds);
            };

            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (running || updating)
                {
                    e.Cancel = true;
                    MessageBox.Show(this, updating ? "The application update is still in progress." :
                        "An operation is still running. Press Cancel first if you really want to stop it.",
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };
            FormClosed += delegate { CleanupTemp(); };
        }

        async void CheckForAppUpdates(bool startup)
        {
            if (updateChecking || updating || running) return;
            updateChecking = true;
            btnUpdate.Enabled = false;
            btnUpdate.Text = "Checking...";
            AppRelease release;
            try { release = await Task.Run(() => AppUpdater.Check()); }
            catch (Exception ex)
            {
                if (!IsDisposed)
                    MessageBox.Show(this, "Could not check GitHub for application updates:\n\n" + ex.Message,
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            finally
            {
                updateChecking = false;
                if (!IsDisposed) { btnUpdate.Text = "Check updates"; UpdateUi(); }
            }
            if (IsDisposed) return;
            Version current = typeof(Program).Assembly.GetName().Version;
            if (release.Version <= current)
            {
                if (!startup) MessageBox.Show(this, "The application is up to date (" + current + ").",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (running)
            {
                MessageBox.Show(this, "Application version " + release.Version +
                    " is available. After the current operation finishes, select Check updates to install it.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, "Application version " + release.Version + " is available (current: " + current +
                ").\n\nDownload and install it now? The application will close and restart.",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            updating = true;
            UpdateUi();
            btnUpdate.Text = "Downloading...";
            string stage = null;
            try
            {
                stage = await Task.Run(() => AppUpdater.Download(release));
                AppUpdater.StartHelper(stage, release);
                updating = false;
                Close();
            }
            catch (Exception ex)
            {
                string cleanupError = "";
                if (stage != null)
                {
                    try { AppUpdater.DeleteStage(stage); }
                    catch (Exception cleanup) { cleanupError = "\n\nTemporary files remain at " + stage + ":\n" + cleanup.Message; }
                }
                MessageBox.Show(this, "Could not install the application update:\n\n" + ex.Message + cleanupError,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                updating = false;
                if (!IsDisposed) { btnUpdate.Text = "Check updates"; UpdateUi(); }
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int on = 1;
                if (DwmSetWindowAttribute(Handle, 20, ref on, 4) != 0) DwmSetWindowAttribute(Handle, 19, ref on, 4);
            }
            catch { }
            try
            {
                // Allow drag & drop from a non-elevated Explorer into this elevated window.
                ChangeWindowMessageFilterEx(Handle, 0x233, 1, IntPtr.Zero);
                ChangeWindowMessageFilterEx(Handle, 0x49, 1, IntPtr.Zero);
                ChangeWindowMessageFilterEx(Handle, 0x4A, 1, IntPtr.Zero);
            }
            catch { }
        }

        // ------------------------------------------------------------ installer selection

        void AutoDetectInstaller()
        {
            try
            {
                string dl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                if (!Directory.Exists(dl)) return;
                FileInfo newest = Directory.GetFiles(dl, "whql-amd-software-adrenalin-edition-*.exe")
                    .Select(f => new FileInfo(f))
                    .OrderByDescending(f => f.LastWriteTime)
                    .FirstOrDefault();
                if (newest != null)
                {
                    txtPath.Text = newest.FullName;
                    lblHint.Text = "Newest AMD installer found in Downloads (" + newest.LastWriteTime.ToString("yyyy-MM-dd") + "). Change it if that's not the one you want.";
                    lblHint.ForeColor = UI.Muted;
                    return;
                }
            }
            catch { }
            lblHint.Text = "Download the official whql-amd-software-adrenalin-edition-*.exe from amd.com, then select it here.";
            lblHint.ForeColor = UI.Muted;
        }

        void BrowseForInstaller()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "Select the official AMD Adrenalin installer (.exe)";
                d.Filter = "AMD installer (*.exe)|*.exe";
                string dl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                if (Directory.Exists(dl)) d.InitialDirectory = dl;
                if (d.ShowDialog(this) == DialogResult.OK) txtPath.Text = d.FileName;
            }
        }

        bool NeedsInstaller()
        {
            return CurrentMode() == Mode.Full || CurrentMode() == Mode.SoftwareOnly;
        }

        bool ValidatePathHint(bool strict)
        {
            if (!NeedsInstaller()) return true;
            string p = txtPath.Text.Trim().Trim('"');
            if (p.Length == 0)
            {
                lblHint.Text = "Select the AMD installer (.exe) first or use the AMD Releases button to download it.";
                lblHint.ForeColor = strict ? UI.Bad : UI.Muted;
                return false;
            }
            if (!File.Exists(p) || !p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                lblHint.Text = "That file doesn't exist or isn't an .exe.";
                lblHint.ForeColor = UI.Bad;
                return false;
            }
            lblHint.Text = "The installer's AMD digital signature is verified before anything is changed.";
            lblHint.ForeColor = UI.Muted;
            return true;
        }

        // ------------------------------------------------------------ mode handling

        internal static string BiosValue(string name)
        {
            object v = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS", name, null);
            return v == null ? "" : v.ToString().Trim();
        }

        static List<string> FindPresentAmdGpus()
        {
            List<string> ids = new List<string>();
            using (ManagementObjectSearcher search = new ManagementObjectSearcher(
                "SELECT PNPDeviceID FROM Win32_PnPEntity WHERE PNPClass = 'Display' AND Present = TRUE"))
            using (ManagementObjectCollection devices = search.Get())
            {
                foreach (ManagementObject device in devices)
                {
                    using (device)
                    {
                        string id = Convert.ToString(device["PNPDeviceID"]);
                        if (id.StartsWith(@"PCI\VEN_1002&", StringComparison.OrdinalIgnoreCase)) ids.Add(id);
                    }
                }
            }
            return ids;
        }

        internal static int DetectDeviceIndex(string manufacturer, string product, IList<string> gpuIds)
        {
            if (!String.Equals(manufacturer.Trim(), "LENOVO", StringComparison.OrdinalIgnoreCase) || gpuIds.Count != 1)
                return -1;

            string[] parts = gpuIds[0].Split('\\');
            if (parts.Length < 3 || !String.Equals(parts[0], "PCI", StringComparison.OrdinalIgnoreCase))
                return -1;
            string hardwareId = @"PCI\" + parts[1];
            string model = product.Trim().ToUpperInvariant();
            if ((model == "83N0" || model == "83N1") &&
                String.Equals(hardwareId, @"PCI\VEN_1002&DEV_150E&SUBSYS_381C17AA&REV_C5", StringComparison.OrdinalIgnoreCase))
                return 0;
            if (model == "83E1" &&
                String.Equals(hardwareId, @"PCI\VEN_1002&DEV_15BF&SUBSYS_381217AA&REV_04", StringComparison.OrdinalIgnoreCase))
                return 1;
            if ((model == "83L3" || model == "83N6" || model == "83Q2" || model == "83Q3") &&
                String.Equals(hardwareId, @"PCI\VEN_1002&DEV_15BF&SUBSYS_380C17AA&REV_04", StringComparison.OrdinalIgnoreCase))
                return 2;
            return -1;
        }

        const string DeviceIssuesUrl = "https://github.com/exploitz86/AMD-Handheld-Driver-Installer/issues";

        void SetDeviceGuidance(bool show)
        {
            if (show == showDeviceGuidance) return;
            showDeviceGuidance = show;
            lnkDeviceReport.Visible = show;
            deviceGrid.RowStyles[3].Height = show ? 24f * layoutScaleY : 0f;
            setupRowHeights[0] += (show ? 24f : -24f) * layoutScaleY;
            if (!progressView)
            {
                main.RowStyles[0].Height = setupRowHeights[0];
                body.AutoScrollMinSize = new Size(bodyMinWidth, (int)Math.Ceiling((show ? 524 : 500) * layoutScaleY));
            }
        }

        void ShowDetectionResult(int index, string details)
        {
            btnExportInfo.Visible = index < 0;
            SetDeviceGuidance(index < 0);
            if (index >= 0)
            {
                cmbDevice.SelectedIndex = index;
                lblDevCap.Text = "YOUR DEVICE  -  AUTO-DETECTED: " + cmbDevice.Items[index].ToString().ToUpperInvariant() + "  (" + details + ")";
                lblDevCap.ForeColor = UI.Good;
            }
            else
            {
                cmbDevice.SelectedIndex = -1;
                lblDevCap.Text = "YOUR DEVICE  -  NOT RECOGNISED";
                lblDevCap.ForeColor = UI.Warn;
            }
        }

        void DetectDevice()
        {
            try
            {
                string manufacturer = BiosValue("SystemManufacturer");
                string product = BiosValue("SystemProductName");
                List<string> gpuIds = FindPresentAmdGpus();
                int idx = DetectDeviceIndex(manufacturer, product, gpuIds);
                string what = (product.Length > 0 ? product : "unknown model") +
                    ", present AMD GPUs: " + gpuIds.Count;
                ShowDetectionResult(idx, what);
                AppendLogDeferred = "Detection: " + manufacturer + ", " + what +
                    (gpuIds.Count == 1 ? ", " + gpuIds[0].Split('\\')[1] : "");
            }
            catch (Exception ex)
            {
                if (!(ex is ManagementException || ex is UnauthorizedAccessException ||
                      ex is System.Security.SecurityException || ex is COMException || ex is IOException))
                    throw;
                lblDevCap.Text = "YOUR DEVICE  -  DETECTION FAILED";
                lblDevCap.ForeColor = UI.Warn;
                btnExportInfo.Visible = true;
                SetDeviceGuidance(true);
                AppendLogDeferred = "Device detection failed: " + ex.Message;
            }
        }

        void ExportDeviceInfo()
        {
            string report;
            try
            {
                UseWaitCursor = true;
                report = DeviceReport.Collect();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not collect device information. No report was saved.\n\n" + ex.Message,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            finally { UseWaitCursor = false; }
            using (DeviceReportPreview preview = new DeviceReportPreview(report))
                preview.ShowDialog(this);
        }

        string AppendLogDeferred = "";

        bool IsGo2()
        {
            return cmbDevice.SelectedIndex == 0;
        }

        Mode CurrentMode()
        {
            if (rbSoft.Checked) return Mode.SoftwareOnly;
            if (rbPatch.Checked) return Mode.PatchOnly;
            if (rbRevert.Checked) return Mode.Revert;
            return Mode.Full;
        }

        void SetProgressView(bool showProgress)
        {
            progressView = showProgress;
            main.SuspendLayout();
            cardDev.Visible = cardSrc.Visible = cardMode.Visible = !showProgress;
            prog.Visible = logCard.Visible = showProgress;
            for (int i = 0; i < 3; i++)
                main.RowStyles[i].Height = showProgress ? 0f : setupRowHeights[i];
            main.RowStyles[3].Height = showProgress ? progressRowHeight : 0f;
            main.RowStyles[4].SizeType = showProgress ? SizeType.Percent : SizeType.Absolute;
            main.RowStyles[4].Height = showProgress ? 100f : 0f;
            body.AutoScrollMinSize = new Size(bodyMinWidth,
                (int)Math.Ceiling((showProgress ? 220 : showDeviceGuidance ? 524 : 500) * layoutScaleY));
            body.AutoScrollPosition = Point.Empty;
            main.ResumeLayout(true);
        }

        void UpdateUi()
        {
            bool go2 = IsGo2();
            Mode m = CurrentMode();
            bool idle = !running && !updating;

            cmbDevice.Enabled = idle;
            btnExportInfo.Enabled = idle;
            btnUpdate.Enabled = idle && !updateChecking;
            lblDevHint.Text = cmbDevice.SelectedIndex < 0
                ? "Select your device before continuing."
                : go2
                ? "Installs the official AMD driver and applies the driver patch."
                : "Installs the official AMD driver and adds your GPU to its allow-list (amdgcf.dat) to avoid Code 43. Experimental.";
            lblDevHint.ForeColor = go2 ? UI.Muted : UI.Warn;
            rbFull.Enabled = rbSoft.Enabled = idle;
            rbPatch.Enabled = rbRevert.Enabled = idle;
            chkSoft.Enabled = idle && m == Mode.Full;
            chkForce.Enabled = idle && m == Mode.Full;
            chkBlockDriverUpdates.Enabled = idle && (m == Mode.Full || m == Mode.PatchOnly);
            btnBrowse.Enabled = idle && NeedsInstaller();
            btnReleases.Enabled = idle && NeedsInstaller();
            txtPath.ReadOnly = !(idle && NeedsInstaller());
            txtPath.ForeColor = (idle && NeedsInstaller()) ? UI.Fg : UI.Muted;

            btnRun.Enabled = idle && (progressView || cmbDevice.SelectedIndex >= 0);
            btnCancel.Enabled = running;
            btnRun.BackColor = idle ? UI.Primary : Color.FromArgb(72, 48, 48);
            btnCancel.BackColor = running ? Color.FromArgb(120, 48, 52) : UI.Btn2;
            btnCancel.FlatAppearance.MouseOverBackColor = running ? Color.FromArgb(150, 58, 62) : UI.Btn2Hover;

            switch (m)
            {
                case Mode.Full:
                    btnRun.Text = "Install";
                    lblModeInfo.Text = go2
                        ? "Verifies the installer's AMD signature, force-installs the official driver on the Legion Go 2 GPU, applies the driver patch and registry settings, then installs AMD Software. Restart when it finishes."
                        : "Verifies the installer's AMD signature, force-installs the official driver on the detected AMD GPU, adds that GPU to the driver's amdgcf.dat allow-list (fixes Code 43), then installs AMD Software. Restart when it finishes.";
                    break;
                case Mode.SoftwareOnly:
                    btnRun.Text = "Install software";
                    lblModeInfo.Text = "Installs only AMD Software (AMD Settings + DVR) from the installer. Handy after the restart, or if that step failed before.";
                    break;
                case Mode.PatchOnly:
                    btnRun.Text = "Apply patch";
                    lblModeInfo.Text = "Patches the driver that is already installed on the GPU (amdgcf.dat + registry values). Use it if you installed the driver yourself with Have Disk.";
                    break;
                default:
                    btnRun.Text = "Revert patch";
                    lblModeInfo.Text = "Reverts the driver patch and resets Windows Update driver settings for all devices. Restart Windows afterwards.";
                    break;
            }

            if (progressView) btnRun.Text = "Back to options";
            if (idle) ValidatePathHint(false);
        }

        // ------------------------------------------------------------ running the script

        static string Quote(string s)
        {
            return "\"" + s.Replace("\"", "\\\"") + "\"";
        }

        const string PostbootRunValue = "AMDHandheldDriverInstallerVerification";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        static void ClearPendingVerification()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (key != null) key.DeleteValue(PostbootRunValue, false);
            }
        }

        void RegisterPostbootVerification(string statePath)
        {
            if (!File.Exists(statePath))
                throw new InvalidOperationException("The installer could not prepare the verification details.");
            string localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (String.IsNullOrEmpty(localData))
                throw new InvalidOperationException("The current user's local application data folder is unavailable.");
            string dir = Path.Combine(localData, "AMDHandheldDriverInstaller", "Postboot");
            Directory.CreateDirectory(dir);
            string stem = Path.Combine(dir, Guid.NewGuid().ToString("N"));
            string state = stem + ".json";
            string script = stem + ".ps1";
            string command = null;
            bool ownsState = false;
            bool ownsScript = false;
            try
            {
                File.Copy(statePath, state, false);
                ownsState = true;
                using (Stream source = Assembly.GetExecutingAssembly().GetManifestResourceStream("PostbootVerifier.ps1"))
                {
                    if (source == null) throw new InvalidOperationException("The embedded verification script is missing.");
                    using (FileStream destination = new FileStream(script, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        ownsScript = true;
                        source.CopyTo(destination);
                    }
                }
                string powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
                command = Quote(powershell) + " -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File " + Quote(script);
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (key == null) throw new InvalidOperationException("Could not open the Windows startup registry key.");
                    if (key.GetValue(PostbootRunValue) != null)
                        throw new InvalidOperationException("Another post-restart verification is already pending.");
                    key.SetValue(PostbootRunValue, command, RegistryValueKind.String);
                    if (!String.Equals(key.GetValue(PostbootRunValue) as string, command, StringComparison.Ordinal))
                        throw new InvalidOperationException("Windows did not save the post-restart verification.");
                }
            }
            catch
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key != null && command != null &&
                        String.Equals(key.GetValue(PostbootRunValue) as string, command, StringComparison.Ordinal))
                        key.DeleteValue(PostbootRunValue, false);
                }
                if (ownsScript && File.Exists(script)) File.Delete(script);
                if (ownsState && File.Exists(state)) File.Delete(state);
                throw;
            }
        }

        string ExtractScript()
        {
            string dir = Path.Combine(Path.GetTempPath(), "HandheldInstaller-GUI-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "Driver-Installer.ps1");
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Installer.ps1"))
            {
                if (s == null) throw new InvalidOperationException("The embedded installer script is missing from this exe.");
                using (MemoryStream ms = new MemoryStream())
                {
                    s.CopyTo(ms);
                    byte[] data = ms.ToArray();
                    bool hasBom = data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF;
                    using (FileStream fs = File.Create(path))
                    {
                        if (!hasBom) fs.Write(new byte[] { 0xEF, 0xBB, 0xBF }, 0, 3);
                        fs.Write(data, 0, data.Length);
                    }
                }
            }
            tempDir = dir;
            return path;
        }

        void CleanupTemp()
        {
            try
            {
                if (!string.IsNullOrEmpty(tempDir) && Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
            catch { }
            tempDir = null;
        }

        void StartRun()
        {
            if (running) return;
            if (cmbDevice.SelectedIndex < 0)
            {
                MessageBox.Show(this, "Select your device before continuing.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                cmbDevice.Focus();
                return;
            }
            Mode m = CurrentMode();

            if (NeedsInstaller() && !ValidatePathHint(true))
            {
                txtPath.Focus();
                return;
            }

            string warn = null;
            if (m == Mode.Full)
                warn = "This installs a graphics driver on your handheld's GPU. The screen may flicker or go black for a moment, and it can take several minutes.\n\nContinue?";
            else if (m == Mode.PatchOnly)
                warn = "This patches the AMD driver that is currently installed on the GPU.\n\nContinue?";
            else if (m == Mode.Revert)
                warn = "This reverts the driver patch. It also removes ExcludeWUDriversInQualityUpdate and sets SearchOrderConfig to 0 for all devices, even if those settings were previously configured elsewhere. Previous values will not be restored.\n\nContinue?";
            if ((m == Mode.Full || m == Mode.PatchOnly) && chkBlockDriverUpdates.Checked)
                warn = warn.Replace("\n\nContinue?", "\n\nThis also changes Windows Update driver settings for all devices. Revert patch resets these settings, but does not restore their previous values.\n\nContinue?");
            if (warn != null && MessageBox.Show(this, warn, Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;

            if (m != Mode.SoftwareOnly)
            {
                try { ClearPendingVerification(); }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Could not clear the previous post-restart check. No operation was started.\n\n" + ex.Message,
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            string script;
            try { script = ExtractScript(); }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            StringBuilder args = new StringBuilder();
            args.Append("-NoProfile -ExecutionPolicy Bypass -File ").Append(Quote(script));
            if (!IsGo2()) args.Append(" -Device Auto");
            string installer = txtPath.Text.Trim().Trim('"');
            switch (m)
            {
                case Mode.Full:
                    if (chkForce.Checked) args.Append(" -ForceReinstall");
                    if (!chkSoft.Checked) args.Append(" -NoSoftware");
                    args.Append(" -Installer ").Append(Quote(installer));
                    break;
                case Mode.SoftwareOnly:
                    args.Append(" -SoftwareOnly -Installer ").Append(Quote(installer));
                    break;
                case Mode.PatchOnly:
                    args.Append(" -SkipBind -NoSoftware");
                    break;
                case Mode.Revert:
                    args.Append(" -Revert");
                    break;
            }
            if (m == Mode.Full || m == Mode.PatchOnly)
            {
                if (chkBlockDriverUpdates.Checked) args.Append(" -ExcludeWindowsUpdateDrivers");
                args.Append(" -PostbootStatePath ").Append(Quote(Path.Combine(tempDir, "postboot.json")));
            }
            args.Append(" -NoRestartPrompt");

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            psi.Arguments = args.ToString();
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.RedirectStandardInput = true;

            log.Clear();
            AppendLog("--- " + btnRun.Text + " started " + DateTime.Now.ToString("HH:mm:ss") + " ---", UI.Accent);
            SetProgressView(true);

            proc = new Process();
            proc.StartInfo = psi;
            proc.OutputDataReceived += delegate(object s, DataReceivedEventArgs a) { if (a.Data != null) PostLine(a.Data, false); };
            proc.ErrorDataReceived += delegate(object s, DataReceivedEventArgs a) { if (a.Data != null) PostLine(a.Data, true); };

            try
            {
                proc.Start();
                try { proc.StandardInput.Close(); } catch { }
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
            }
            catch (Exception ex)
            {
                AppendLog("Could not start PowerShell: " + ex.Message, UI.Bad);
                chip.SetState("Failed", UI.Bad);
                lblStep.Text = "Could not start PowerShell - see the log";
                bar.Reset();
                bar.FillColor = UI.Bad;
                CleanupTemp();
                proc = null;
                UpdateUi();
                return;
            }

            running = true;
            cancelled = false;
            sawError = false;
            progressValue = 0;
            runMode = m;
            started = DateTime.Now;
            lblTime.Text = "00:00";
            clock.Start();
            bar.Reset();
            bar.Busy = true;
            bar.Value = 3;
            lblStep.Text = "Starting...";
            chip.SetState("Running", UI.Accent);
            UpdateUi();

            Process p = proc;
            ThreadPool.QueueUserWorkItem(delegate(object o)
            {
                int code = -1;
                try
                {
                    p.WaitForExit();
                    code = p.ExitCode;
                }
                catch { }
                try { BeginInvoke(new Action(delegate { Finished(code); })); }
                catch { }
            });
        }

        void CancelRun()
        {
            if (!running || proc == null) return;
            if (MessageBox.Show(this,
                "Stop now? Interrupting while a driver is being installed can leave things half-done. You can run the tool again afterwards to finish or Revert.",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            cancelled = true;
            try
            {
                ProcessStartInfo k = new ProcessStartInfo("taskkill.exe", "/PID " + proc.Id + " /T /F");
                k.CreateNoWindow = true;
                k.UseShellExecute = false;
                Process kp = Process.Start(k);
                if (kp != null) kp.WaitForExit(5000);
            }
            catch { }
        }

        void Finished(int exitCode)
        {
            running = false;
            clock.Stop();
            bar.Busy = false;
            proc = null;

            bool ok = !cancelled && !sawError && exitCode == 0;
            if (ok && (runMode == Mode.Full || runMode == Mode.PatchOnly))
            {
                try
                {
                    RegisterPostbootVerification(Path.Combine(tempDir, "postboot.json"));
                    AppendLog("A report-only driver check is scheduled for your next login after restarting.", UI.Muted);
                }
                catch (Exception ex)
                {
                    AppendLog("[WARN] Could not schedule the post-restart driver check: " + ex.Message, UI.Warn);
                    MessageBox.Show(this, "The operation finished, but the post-restart driver check could not be scheduled.\n\n" + ex.Message,
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            CleanupTemp();
            if (cancelled)
            {
                chip.SetState("Cancelled", UI.Warn);
                lblStep.Text = "Cancelled";
                bar.FillColor = UI.Warn;
                AppendLog("Cancelled by user.", UI.Warn);
            }
            else if (ok)
            {
                bool needsDriverCheck = runMode == Mode.Full || runMode == Mode.PatchOnly;
                chip.SetState(needsDriverCheck ? "Restart needed" : "Completed", needsDriverCheck ? UI.Warn : UI.Good);
                lblStep.Text = needsDriverCheck ? "Operation finished - restart to check the driver" : "Completed successfully";
                bar.Value = 100;
                bar.FillColor = UI.Good;
            }
            else
            {
                chip.SetState("Failed", UI.Bad);
                lblStep.Text = "Something went wrong - see the log";
                bar.FillColor = UI.Bad;
                if (exitCode != 0) AppendLog("PowerShell exited with code " + exitCode + ".", UI.Bad);
            }
            UpdateUi();

            if (ok && runMode != Mode.SoftwareOnly)
            {
                if (MessageBox.Show(this, "Finished. Windows needs a restart to finish the driver change.\n\nRestart now?",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 10 /c \"Restarting to finish the driver install\"")
                        {
                            CreateNoWindow = true,
                            UseShellExecute = false
                        });
                    }
                    catch (Exception ex)
                    {
                        AppendLog("Could not schedule the restart: " + ex.Message, UI.Bad);
                        MessageBox.Show(this, "Could not schedule the restart. Restart Windows manually.\n\n" + ex.Message,
                            Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
                else { SetProgressView(false); UpdateUi(); }
            }
        }

        // ------------------------------------------------------------ output handling

        void PostLine(string line, bool isErr)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(delegate { HandleLine(line, isErr); })); }
            catch { }
        }

        static bool Has(string s, string part)
        {
            return s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        void HandleLine(string raw, bool isErr)
        {
            string t = raw.TrimEnd();
            if (t.Length == 0) return;
            if (t.StartsWith("Transcript started", StringComparison.OrdinalIgnoreCase)) return;

            Color c = UI.Fg;
            if (isErr) c = UI.Bad;
            else if (Has(t, "ERROR:")) { c = UI.Bad; sawError = true; }
            else if (Has(t, "[OK]") || Has(t, "[PASS]")) c = UI.Good;
            else if (Has(t, "[WARN]")) c = UI.Warn;
            else if (Has(t, "[SKIP]")) c = UI.Muted;
            else if (t.StartsWith("Extracting", StringComparison.OrdinalIgnoreCase) ||
                     t.StartsWith("Installing", StringComparison.OrdinalIgnoreCase) ||
                     t.StartsWith("Staging", StringComparison.OrdinalIgnoreCase) ||
                     t.StartsWith("Stopping", StringComparison.OrdinalIgnoreCase) ||
                     t.StartsWith("Removing", StringComparison.OrdinalIgnoreCase)) c = UI.Accent;
            else if (t.StartsWith("Done.", StringComparison.OrdinalIgnoreCase) || t.StartsWith("Reverted", StringComparison.OrdinalIgnoreCase)) c = UI.Warn;

            AppendLog(t, c);
            UpdateProgressFromLine(t);
        }

        void Step(int value, string text, bool busy)
        {
            if (value > progressValue)
            {
                progressValue = value;
                bar.Value = value;
            }
            lblStep.Text = text;
            bar.Busy = busy;
        }

        void UpdateProgressFromLine(string t)
        {
            if (t.StartsWith("GPU:", StringComparison.OrdinalIgnoreCase)) Step(6, "Legion Go 2 GPU detected", true);
            else if (Has(t, "[PASS] Installer")) Step(10, "Installer signature verified", true);
            else if (t.StartsWith("Using newest installer", StringComparison.OrdinalIgnoreCase)) Step(8, "Using newest installer from Downloads", true);
            else if (t.StartsWith("Installing 7-Zip", StringComparison.OrdinalIgnoreCase)) Step(12, "Installing 7-Zip (needed to unpack the installer)", true);
            else if (t.StartsWith("Extracting installer", StringComparison.OrdinalIgnoreCase)) Step(16, "Unpacking the AMD installer - this takes a few minutes", true);
            else if (t.StartsWith("Official INF:", StringComparison.OrdinalIgnoreCase)) Step(38, "Driver package located", true);
            else if (t.StartsWith("Removing previously", StringComparison.OrdinalIgnoreCase)) Step(42, "Removing old driver packages", true);
            else if (t.StartsWith("Staging the official", StringComparison.OrdinalIgnoreCase)) Step(46, "Adding the driver to the Windows driver store", true);
            else if (t.StartsWith("Installing driver entry", StringComparison.OrdinalIgnoreCase)) Step(56, "Installing the driver on the GPU (screen may flicker)", true);
            else if (Has(t, "[OK] Driver")) Step(66, "Driver installed", true);
            else if (t.StartsWith("Driver package:", StringComparison.OrdinalIgnoreCase)) Step(70, "Applying the driver patch", true);
            else if (Has(t, "amdgcf.dat") && (Has(t, "[OK]") || Has(t, "[SKIP]"))) Step(78, "Driver patch applied", true);
            else if (Has(t, "registry values written")) Step(84, "Registry settings written", true);
            else if (t.StartsWith("Extracting AMD Software", StringComparison.OrdinalIgnoreCase)) Step(87, "Unpacking AMD Software", true);
            else if (t.StartsWith("Stopping AMD Software", StringComparison.OrdinalIgnoreCase)) Step(90, "Cleaning up older AMD Software", true);
            else if (t.StartsWith("Installing AMD-Settings", StringComparison.OrdinalIgnoreCase)) Step(92, "Installing AMD Settings", true);
            else if (t.StartsWith("Installing AMD-DVR", StringComparison.OrdinalIgnoreCase)) Step(96, "Installing AMD DVR", true);
            else if (t.StartsWith("Done.", StringComparison.OrdinalIgnoreCase) || t.StartsWith("Reverted", StringComparison.OrdinalIgnoreCase))
            {
                Step(99, "Finishing up", false);
            }
        }

        void AppendLog(string text, Color color)
        {
            log.SelectionStart = log.TextLength;
            log.SelectionLength = 0;
            log.SelectionColor = color;
            log.AppendText(text + "\n");
            log.SelectionColor = log.ForeColor;
            log.ScrollToCaret();
        }

        void OpenLog()
        {
            try
            {
                if (File.Exists(LogPath))
                    Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + LogPath + "\"") { UseShellExecute = false });
                else if (Directory.Exists(Path.GetDirectoryName(LogPath)))
                    Process.Start("explorer.exe", "\"" + Path.GetDirectoryName(LogPath) + "\"");
                else
                    MessageBox.Show(this, "No log yet - it is created the first time you run something.", Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch { }
        }
    }
}
