// Skills.cs - the useful side of Desktop Penguins: a little button (bottom right, drag it anywhere) opens a command box,
// and clicking a penguin pops up a ring of what that penguin can do for you:
//   Pebble timers and alarms, Puddle the stopwatch, Pip reminders, Bubbles weather and world clocks, Wobble the calculator,
//   Doodle the colour picker, Ziggy music (YouTube too), Mochi coin and dice, Pearl picks for you, Waddles quick actions
//   (lock, sleep, mute, quiet time, the Recycle Bin), Juniper your favourite apps, Bolt your downloads.
// Built together with DesktopPenguins.cs (see the build line at the top of that file).
// Timers, reminders, favourites, world clocks, the weather city and the button's place are kept in the registry
// (HKCU\Software\DesktopPenguins\Tools), on this PC only. The weather comes from open-meteo.com (only the city is sent).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace DesktopPenguins
{
    static class SkNative
    {
        [DllImport("user32.dll")] public static extern bool LockWorkStation();
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHEmptyRecycleBin(IntPtr hwnd, string root, int flags);
        [StructLayout(LayoutKind.Sequential, Pack = 4)] public struct SHQUERYRBINFO { public int cbSize; public long i64Size; public long i64NumItems; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHQueryRecycleBin(string root, ref SHQUERYRBINFO info);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        public delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc fn, IntPtr mod, uint thread);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll")] public static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        public static void OnTop(IntPtr h) { SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 /*NOSIZE|NOMOVE|NOACTIVATE*/); }
    }

    // ---------------------------------------------------------------- the look (the penguin book's colours)
    static class Sk
    {
        public static readonly Color Bg = Color.FromArgb(28, 32, 44), Card = Color.FromArgb(40, 46, 62), CardHi = Color.FromArgb(58, 66, 90),
            Line = Color.FromArgb(62, 70, 92), Ink = Color.FromArgb(232, 236, 244),
            Dim = Color.FromArgb(150, 160, 180), Ice = Color.FromArgb(140, 200, 255), Green = Color.FromArgb(130, 224, 150),
            Red = Color.FromArgb(255, 120, 90), Pink = Color.FromArgb(255, 140, 170), Warm = Color.FromArgb(255, 200, 140);
        public static bool Plain;      // Desktop Helper: the same tools with no penguins (no faces, no penguin talk)
        public static string P(string penguins, string plain) { return Plain ? plain : penguins; }
        public static Color Gold = Color.FromArgb(255, 214, 70);     // the accent (Personalize can change it)
        public static readonly Font Big = new Font("Segoe UI", 12.5f), Body = new Font("Segoe UI", 9.75f), Bold = new Font("Segoe UI", 9.75f, FontStyle.Bold),
            Small = new Font("Segoe UI", 8.25f), SmallB = new Font("Segoe UI", 8.25f, FontStyle.Bold), Clock = new Font("Segoe UI Semibold", 17f),
            Head = new Font("Segoe UI", 8f, FontStyle.Bold);
        static readonly Dictionary<float, Font> mdl = new Dictionary<float, Font>(), sym = new Dictionary<float, Font>();
        static bool? haveMdl;

        // Segoe MDL2 Assets icons (Windows 10/11); a plain letter if it isn't there
        public static Font Icons(float size)
        {
            Font f;
            if (mdl.TryGetValue(size, out f)) return f;
            if (haveMdl == null)
            {
                haveMdl = false;
                foreach (var fam in FontFamily.Families) if (fam.Name == "Segoe MDL2 Assets" || fam.Name == "Segoe Fluent Icons") { haveMdl = true; break; }
            }
            f = new Font(haveMdl.Value ? "Segoe MDL2 Assets" : "Segoe UI Symbol", size);
            mdl[size] = f; return f;
        }
        public static Font Symbols(float size)
        {
            Font f;
            if (!sym.TryGetValue(size, out f)) { f = new Font("Segoe UI Symbol", size); sym[size] = f; }
            return f;
        }
        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
        // a glyph from the icon font: true if it is an MDL2 code (private use area)
        public static bool IsMdl(string g) { return g != null && g.Length == 1 && g[0] >= '' && g[0] <= ''; }
        public static void Glyph(Graphics g, string glyph, float size, Color c, RectangleF r)
        {
            if (string.IsNullOrEmpty(glyph)) return;
            var f = IsMdl(glyph) ? Icons(size) : Symbols(size);
            Fit(g, glyph, f, c, r, size * g.DpiY / 72f * 1.05f);
        }
        // Draws the glyph's actual ink centred in r, scaled so its bigger side is at most 'box' pixels
        public static void Fit(Graphics g, string glyph, Font f, Color c, RectangleF r, float box)
        {
            using (var path = new GraphicsPath())
            {
                float em = f.SizeInPoints * g.DpiY / 72f;
                path.AddString(glyph, f.FontFamily, (int)f.Style, em, PointF.Empty, StringFormat.GenericTypographic);
                var bd = path.GetBounds();
                if (bd.Width <= 0 || bd.Height <= 0) return;
                float k = Math.Min(1f, box / Math.Max(bd.Width, bd.Height));
                using (var m = new Matrix())
                {
                    m.Translate(r.X + r.Width / 2f, r.Y + r.Height / 2f);
                    m.Scale(k, k);
                    m.Translate(-(bd.X + bd.Width / 2f), -(bd.Y + bd.Height / 2f));
                    path.Transform(m);
                }
                var old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(c)) g.FillPath(b, path);
                g.SmoothingMode = old;
            }
        }
        // A round badge with the icon sitting in the middle of it
        public static void Badge(Graphics g, string glyph, Color c, RectangleF r)
        {
            using (var f = new SolidBrush(Color.FromArgb(40, c))) g.FillEllipse(f, r);
            using (var pen = new Pen(Color.FromArgb(90, c), 1f)) g.DrawEllipse(pen, r);
            if (string.IsNullOrEmpty(glyph)) return;
            var font = IsMdl(glyph) ? Icons(14) : Symbols(14);
            Fit(g, glyph, font, c, r, r.Width * 0.5f);
        }

        // Each penguin's face, for the rows (cached)
        static readonly Dictionary<string, Bitmap> faces = new Dictionary<string, Bitmap>();
        public static Bitmap Face(string name)
        {
            Bitmap b;
            if (name == null || Plain) return null;
            if (faces.TryGetValue(name, out b)) return b;
            b = new Bitmap(28, 28, PixelFormat.Format32bppPArgb);
            try
            {
                using (var full = Art.Render(Art.Stand, Personality.For(name).Accessory))
                using (var g = Graphics.FromImage(b))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    float k = 28f / (full.Height * 0.62f);
                    float w = full.Width * k;
                    g.DrawImage(full, new RectangleF((28 - w) / 2, 0, w, full.Height * k));
                }
            }
            catch { }
            faces[name] = b;
            return b;
        }

        // Icons (Segoe MDL2 Assets)
        public const string IPlay = "", IPause = "", INext = "", IPrev = "", IVol = "", IMute = "",
            ILock = "", IMoon = "", IBin = "", IStar = "", ICalc = "", IColour = "", IStopwatch = "",
            IClock = "", ICalendar = "", IPower = "", IDownload = "", IShuffle = "", IBell = "",
            IAdd = "", IClose = "", IOpen = "", ICopy = "", ICamera = "", IMore = "", IFolder = "",
            IRefresh = "", IMinus = "", IGlobe = "", IApps = "", IKeyboard = "", ISearch = "";
    }

    // ---------------------------------------------------------------- a see-through window drawn from a bitmap (screen pixels)
    class SkLayer : Form
    {
        IntPtr hbm;
        public int W, H, X = -32000, Y = -32000;
        public SkLayer()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            Size = new Size(1, 1);
            Cursor = Cursors.Hand;
        }
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80000 /*LAYERED*/ | 0x80 /*TOOLWINDOW*/ | 0x08000000 /*NOACTIVATE*/ | 0x8 /*TOPMOST*/;
                return cp;
            }
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21 /*WM_MOUSEACTIVATE*/) { m.Result = new IntPtr(3) /*MA_NOACTIVATE*/; return; }
            base.WndProc(ref m);
        }
        public void SetImage(Bitmap b)
        {
            if (hbm != IntPtr.Zero) Native.DeleteObject(hbm);
            hbm = Art.ToHBitmap(b); W = b.Width; H = b.Height;
            Push();
        }
        public void MoveTo(int x, int y) { if (x == X && y == Y) return; X = x; Y = y; Push(); }
        public void Hide2() { MoveTo(-32000, -32000); }
        void Push()
        {
            if (hbm == IntPtr.Zero || IsDisposed) return;
            if (!Visible) Show();
            IntPtr screen = Native.GetDC(IntPtr.Zero), mem = Native.CreateCompatibleDC(screen);
            var old = Native.SelectObject(mem, hbm);
            var pos = new Native.POINT { X = X, Y = Y };
            var size = new Native.SIZE { cx = W, cy = H };
            var src = new Native.POINT();
            var blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            Native.UpdateLayeredWindow(Handle, screen, ref pos, ref size, mem, ref src, 0, ref blend, 2);
            Native.SelectObject(mem, old);
            Native.DeleteDC(mem);
            ReleaseDC(screen);
        }
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        static void ReleaseDC(IntPtr dc) { ReleaseDC(IntPtr.Zero, dc); }
        public bool Contains(Point screenPt) { return screenPt.X >= X && screenPt.Y >= Y && screenPt.X < X + W && screenPt.Y < Y + H; }
        protected override void Dispose(bool disposing)
        {
            if (hbm != IntPtr.Zero) { Native.DeleteObject(hbm); hbm = IntPtr.Zero; }
            base.Dispose(disposing);
        }
    }

    // ---------------------------------------------------------------- the things kept
    class SkTimer { public long Id; public DateTime End; public string Label; public bool Alarm, Rung; public int Total; }   // Total: seconds (timers)
    class SkReminder { public long Id; public DateTime Due; public string Text; public bool Rung; }
    class SkFav { public string Path, Label; }
    class SkClock { public string City; public int Offset; public DateTime Fetched; }

    // A row in the command box
    class SkRow
    {
        public string Who, Icon, Title, Sub;
        public string Id, From;
        public bool Pinned;
        public string Group; public Action<int, int> OnMove;     // rows of one group can be dragged into a new order
        public string[] Seg; public int SegOn; public Action<int> OnSeg;   // a switch across the top of a tab (Timers | Stopwatch | Reminders)                                 // a steady name for Quick (when the title changes), and the page it came from
        public Func<string> Right;
        public Color RightColor = Sk.Ink, IconColor = Sk.Gold;
        public Action Click, Close;
        public List<KeyValuePair<string, Action>> Buttons;   // little round buttons on the right (icon, what it does)
        public bool Head, Primary;
        public string[][] Cells;                                 // the hourly weather: columns of (time, icon, temp, rain)
        public Bitmap Picture;
        public DateTime? Month;                                 // a month calendar
        public bool Leave;                                      // clicking it closes the menu (screenshots, locking)
        public bool Stay;                                       // clicking it keeps the menu open (a switch, a stepper)
        public string[] Keys; public int KeyCols = 4; public Action<string> OnKey;   // a keypad
        public float[] BtnW;                                    // (the buttons' widths, worked out when drawn)
        public SkRow Btn(string icon, Action a) { if (Buttons == null) Buttons = new List<KeyValuePair<string, Action>>(); Buttons.Add(new KeyValuePair<string, Action>(icon, a)); return this; }
    }

    // A card a penguin holds up (above its head): a title, a line or two, and maybe some buttons
    class SkCard
    {
        public SkLayer Win;
        public Penguin Who; public string WhoName;
        public string Title, Body; public Color Accent = Sk.Gold; public Color? Swatch;
        public string[] Buttons; public RectangleF[] Rects;
        public Action<int> OnButton;        // -1: clicked the card itself
        public int Until;                   // ticks (0 = stays till dismissed)
        public int SoundLeft, NextSound, SoundEvery;
        public Action OnClose;
        public int Hover = -2;
        public Color DrawnAccent; public Color? DrawnSwatch;   // what it was last drawn with
        public bool Dead;
        public object Tag;
        public string FilePath;             // dragging the card drags this file
        public bool Over;                   // sitting on top of the open menu (stays till closed)
        public RectangleF CloseRect;
    }

    partial class PenguinApp
    {
        // ================================================================ saving (this PC only)
        string ToolsKey { get { return SettingsKey + @"\Tools"; } }
        string SkGet(string name, string dflt)
        {
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ToolsKey)) { var v = k == null ? null : k.GetValue(name) as string; return v ?? dflt; } }
            catch { return dflt; }
        }
        void SkSet(string name, string v)
        {
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(ToolsKey)) k.SetValue(name, v ?? ""); } catch { }
        }
        const char FS = '\u001f', RS = '\u001e';
        List<string[]> SkGetRows(string name)
        {
            var l = new List<string[]>();
            foreach (var r in SkGet(name, "").Split(RS)) if (r.Length > 0) l.Add(r.Split(FS));
            return l;
        }
        void SkSetRows(string name, IEnumerable<string[]> rows)
        {
            var sb = new StringBuilder();
            foreach (var r in rows) { if (sb.Length > 0) sb.Append(RS); sb.Append(string.Join(FS.ToString(), r)); }
            SkSet(name, sb.ToString());
        }
        static string T(DateTime d) { return d.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture); }
        static DateTime D(string s) { long v; return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? new DateTime(v, DateTimeKind.Utc).ToLocalTime() : DateTime.MinValue; }

        readonly List<SkTimer> skTimers = new List<SkTimer>();
        readonly List<SkReminder> skReminders = new List<SkReminder>();
        readonly List<SkFav> skFavs = new List<SkFav>();
        readonly List<SkClock> skClocks = new List<SkClock>();
        long skNextId = 1;
        bool skRingOn = true, skButtonOn = true;
        public int SkButtonStyle;      // 0 circle, 1 faded circle, 2 pill (time + weather / timer), 3 edge tab

        void SkLoad()
        {
            foreach (var r in SkGetRows("Timers"))
                if (r.Length >= 4) skTimers.Add(new SkTimer { Id = skNextId++, End = D(r[0]), Label = r[1], Alarm = r[2] == "1", Total = ParseInt(r[3]) });
            foreach (var r in SkGetRows("Reminders"))
                if (r.Length >= 2) skReminders.Add(new SkReminder { Id = skNextId++, Due = D(r[0]), Text = r[1] });
            foreach (var r in SkGetRows("Favourites"))
                if (r.Length >= 2) skFavs.Add(new SkFav { Path = r[0], Label = r[1] });
            foreach (var r in SkGetRows("Clocks"))
                if (r.Length >= 3) skClocks.Add(new SkClock { City = r[0], Offset = ParseInt(r[1]), Fetched = D(r[2]) });
            skRingOn = SkGet("Ring", "1") == "1";
            skButtonOn = SkGet("Button", "1") == "1";
            SkButtonStyle = Math.Max(0, Math.Min(3, ParseInt(SkGet("ButtonStyle", "0"))));
        }
        static int ParseInt(string s) { int v; return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : 0; }
        void SkSaveTimers() { SkSetRows("Timers", skTimers.ConvertAll(t => new[] { T(t.End), t.Label ?? "", t.Alarm ? "1" : "0", t.Total.ToString(CultureInfo.InvariantCulture) })); }
        void SkSaveReminders() { SkSetRows("Reminders", skReminders.ConvertAll(r => new[] { T(r.Due), r.Text ?? "" })); }
        void SkSaveFavs() { SkSetRows("Favourites", skFavs.ConvertAll(f => new[] { f.Path, f.Label })); }
        void SkSaveClocks() { SkSetRows("Clocks", skClocks.ConvertAll(c => new[] { c.City, c.Offset.ToString(CultureInfo.InvariantCulture), T(c.Fetched) })); }

        // ================================================================ start up, every tick, hide, quit
        SkButton skBtn;
        SkBox skBox;
        SkRing skRing;
        readonly List<SkCard> skCards = new List<SkCard>();
        readonly object errandJob = new object();      // came over to show you something
        ToolStripMenuItem skRingItem, skButtonItem;

        void SkInit()
        {
            SkLoad();
            skBtn = new SkButton(this);
            if (skButtonOn) skBtn.Place();
            var open = new ToolStripMenuItem(Sk.P("Penguin tools…", "Open Desktop Helper"), null, delegate { SkOpenBox(""); });
            open.Font = new Font(open.Font, FontStyle.Bold);
            menu.Items.Insert(1, open);
            skButtonItem = new ToolStripMenuItem("Tools button (bottom right)") { Checked = skButtonOn, CheckOnClick = true };
            skButtonItem.CheckedChanged += delegate { skButtonOn = skButtonItem.Checked; SkSet("Button", skButtonOn ? "1" : "0"); if (skButtonOn) skBtn.Place(); else skBtn.Hide2(); };
            skRingItem = new ToolStripMenuItem("Click a penguin: its skills") { Checked = skRingOn, CheckOnClick = true };
            skRingItem.CheckedChanged += delegate { skRingOn = skRingItem.Checked; SkSet("Ring", skRingOn ? "1" : "0"); };
            menu.Items.Insert(2, skButtonItem);
            if (!Sk.Plain) menu.Items.Insert(3, skRingItem);
            menu.Items.Insert(Sk.Plain ? 3 : 4, new ToolStripSeparator());
            SkWeatherInit();
            // what came due while the app was closed
            foreach (var t in skTimers) if (t.End <= DateTime.Now) t.Label = (t.Label ?? "") + (t.Alarm ? "" : " (finished while you were away)");
            Stage2Init();
            MenuInit();
        }

        void SkTick()
        {
            LineupTick();
            NotesTick();
            if (penguinsOff && skRing != null) { skRing.Close(); skRing = null; }
            if (ticks % 10 == 3) SkDue();
            SkUpkeepErrands();
            SkUpdateCards();
            if (skRing != null) skRing.Step();
            if (ticks % (SkButtonStyle == 1 ? 3 : 15) == 0 && skBtn != null && skButtonOn && !fsNow) skBtn.Refresh2();
            if (ticks % 33 == 11 && !fsNow)
            {   // stay above the penguins' scenery (homes, trees) and the penguins themselves
                if (skBtn != null && skButtonOn && skBtn.IsHandleCreated) SkNative.OnTop(skBtn.Handle);
                foreach (var c in skCards) if (c.Win != null && c.Win.IsHandleCreated) SkNative.OnTop(c.Win.Handle);
                if (skRing != null && skRing.IsHandleCreated) SkNative.OnTop(skRing.Handle);
                if (skBox != null && !skBox.IsDisposed && skBox.Visible) SkNative.OnTop(skBox.Handle);     // the box you're typing in stays in front
                foreach (var c in skCards) if (c.Over && c.Win != null && c.Win.IsHandleCreated) SkNative.OnTop(c.Win.Handle);   // ...except a result sitting on it
            }
            SkWeatherTick();
            SkQuietTick();
            Stage2Tick();
        }

        void SkHidden(bool hide)
        {
            int cmd = hide ? 0 : 4;
            if (skBtn != null && skButtonOn) Native.ShowWindow(skBtn.Handle, cmd);
            foreach (var c in skCards) if (c.Win != null) Native.ShowWindow(c.Win.Handle, cmd);
            if (hide && skRing != null) { skRing.Close(); skRing = null; }
        }

        void SkQuit()
        {
            HotkeyStop();
            foreach (var c in skCards) if (c.Win != null) c.Win.Close();
            skCards.Clear();
            if (skBtn != null) skBtn.Close();
            if (skBox != null) skBox.Close();
            if (skRing != null) skRing.Close();
            Stage2Quit();
        }

        // ================================================================ penguins coming over to show you things
        // A penguin who's free walks (or flies) over to under the mouse and holds the card up; one who's busy just holds it up where they are.
        Penguin SkCall(string name, bool come = true)
        {
            var p = Core(name);
            if (p == null || p.State == OFF || penguinsOff) return null;
            if (come && p.Job == null && p.State != HELD && p.Base == null && p.Rider == null && !InHabit(p) && p.State != GIG
                && p.State != THROWN && p.State != FALL && !fsNow)
            {
                var c = Zoom.CursorPos;
                var wa = WorkAreaAt(c.X);
                float x = Clamp(c.X + (p.X < c.X ? -60 : 60), wa.Left + 40, wa.Right - 40);
                if (Math.Abs(x - p.X) > 20) SendTo(p, errandJob, x, x < p.X ? -1 : 1, LOOK);
                else { p.Job = errandJob; }
            }
            return p;
        }

        void SkUpkeepErrands()
        {
            foreach (var p in penguins)
            {
                if (p.Job != errandJob) continue;
                if (p == hotP && cpuHot) { if (p.State == LOOK) p.Timer = Math.Max(p.Timer, 60); continue; }    // fanning itself
                bool card = skCards.Exists(c => c.Who == p && !c.Dead);
                if (!card) { p.Job = null; if (p.State == LOOK) p.Timer = 20; continue; }
                if (p.State == LOOK) { p.Timer = Math.Max(p.Timer, 30); if (ticks % 90 == 0) p.Dir = -p.Dir; }
            }
        }

        // Show a card. who: a penguin's name (or null: by the button)
        SkCard SkShow(string who, string title, string body, int seconds, string[] buttons = null, Action<int> onButton = null, bool come = true)
        {
            var p = who != null ? SkCall(who, come) : null;
            var c = new SkCard { Who = p, WhoName = who, Title = title, Body = body, Buttons = buttons, OnButton = onButton, Until = seconds > 0 ? ticks + seconds * 33 : 0 };
            SkRender(c);
            skCards.Add(c);
            if (p != null) { Say(p, BubbleArt.Bang, 30); Feel(p, Art.Bright, 200); }
            return c;
        }

        void SkClose(SkCard c)
        {
            if (c.Dead) return;
            c.Dead = true;
            if (c.Win != null) { c.Win.Close(); c.Win = null; }
            if (c.OnClose != null) c.OnClose();
        }

        void SkRender(SkCard c)
        {
            float z = Zoom.Z;
            var title = c.Title ?? ""; var body = c.Body ?? "";
            SizeF ts, bs = SizeF.Empty; float bw = 0;
            var bsz = new List<SizeF>();
            using (var tmp = new Bitmap(1, 1)) using (var mg = Graphics.FromImage(tmp))
            {
                ts = mg.MeasureString(title, Sk.Bold, 218);
                if (body.Length > 0) bs = mg.MeasureString(body, Sk.Small, 230);
                if (c.Buttons != null) foreach (var b in c.Buttons) { var s = mg.MeasureString(b, Sk.SmallB); bsz.Add(s); bw += s.Width + 16 + 5; }
            }
            float w = Math.Max(Math.Max(ts.Width + 18, bs.Width), bw) + 20 + (c.Swatch != null ? 30 : 0);
            w = Math.Max(110, Math.Min(260, w));
            float h = 8 + ts.Height + (body.Length > 0 ? bs.Height + 1 : 0) + (c.Buttons != null ? 26 : 0) + 6;
            if (c.Swatch != null) h = Math.Max(h, 44);
            var bmp = new Bitmap((int)Math.Ceiling(w * z) + 2, (int)Math.Ceiling(h * z) + 2, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.ScaleTransform(z, z);
                using (var path = Sk.Round(new RectangleF(0.5f, 0.5f, w - 1, h - 1), 9))
                using (var bg = new SolidBrush(Color.FromArgb(240, Sk.Bg)))
                using (var edge = new Pen(Color.FromArgb(230, c.Accent), 1.4f))
                { g.FillPath(bg, path); g.DrawPath(edge, path); }
                float x0 = 10;
                if (c.Swatch != null)
                {
                    using (var sw = new SolidBrush(c.Swatch.Value)) g.FillEllipse(sw, 9, 8, 24, 24);
                    using (var e = new Pen(Color.White, 1.2f)) g.DrawEllipse(e, 9, 8, 24, 24);
                    x0 = 40;
                }
                using (var tb = new SolidBrush(c.Accent)) g.DrawString(title, Sk.Bold, tb, new RectangleF(x0, 6, w - x0 - 24, ts.Height + 2));
                c.CloseRect = new RectangleF(w - 22, 5, 17, 17);      // the ✕
                if (c.Hover == -3) using (var hb = new SolidBrush(Color.FromArgb(70, Sk.Red))) g.FillEllipse(hb, c.CloseRect);
                Sk.Glyph(g, Sk.IClose, 6, c.Hover == -3 ? Sk.Red : Color.FromArgb(170, Sk.Dim), c.CloseRect);
                if (body.Length > 0) using (var bb = new SolidBrush(Sk.Ink)) g.DrawString(body, Sk.Small, bb, new RectangleF(x0, 7 + ts.Height, w - x0 - 8, bs.Height + 2));
                c.Rects = null;
                if (c.Buttons != null)
                {
                    c.Rects = new RectangleF[c.Buttons.Length];
                    float bx = x0, by = h - 26;
                    for (int i = 0; i < c.Buttons.Length; i++)
                    {
                        var r = new RectangleF(bx, by, bsz[i].Width + 16, 20);
                        c.Rects[i] = r;
                        using (var path = Sk.Round(r, 10))
                        using (var f = new SolidBrush(c.Hover == i ? Sk.Gold : i == 0 ? Sk.CardHi : Sk.Card)) g.FillPath(f, path);
                        using (var tb = new SolidBrush(c.Hover == i ? Sk.Bg : Sk.Ink))
                        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                            g.DrawString(c.Buttons[i], Sk.SmallB, tb, r, sf);
                        bx += r.Width + 5;
                    }
                }
            }
            if (c.Win == null)
            {
                c.Win = new SkLayer();
                var card = c;
                c.Win.MouseMove += delegate (object s, MouseEventArgs e) { int hv = HitCard(card, e.Location); if (hv != card.Hover) { card.Hover = hv; SkRender(card); } };
                c.Win.MouseLeave += delegate { if (card.Hover != -2) { card.Hover = -2; SkRender(card); } };
                c.Win.MouseDown += delegate (object s, MouseEventArgs e)
                {
                    if (card.FilePath != null && e.Button == MouseButtons.Left && HitCard(card, e.Location) == -1)
                    {   // drag the file off the card (into a folder, an email...)
                        try
                        {
                            var data = new DataObject(DataFormats.FileDrop, new[] { card.FilePath });
                            var r = card.Win.DoDragDrop(data, DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link);
                            if (r != DragDropEffects.None) { SkClose(card); return; }
                        }
                        catch { }
                    }
                };
                c.Win.MouseUp += delegate (object s, MouseEventArgs e)
                {
                    if (card.Dead) return;
                    if (e.Button == MouseButtons.Right) { SkClose(card); return; }
                    int hit = HitCard(card, e.Location);
                    if (hit == -3) { SkClose(card); return; }
                    var act = card.OnButton;
                    if (act != null) { try { act(hit); } catch { } }
                    if (hit >= 0 || act == null) SkClose(card);
                };
            }
            c.Win.SetImage(bmp);
            bmp.Dispose();
            c.DrawnAccent = c.Accent; c.DrawnSwatch = c.Swatch;
        }
        static int HitCard(SkCard c, Point px)
        {
            float x = px.X / Zoom.Z, y = px.Y / Zoom.Z;
            if (c.CloseRect.Contains(x, y)) return -3;
            if (c.Rects == null) return -1;
            for (int i = 0; i < c.Rects.Length; i++) if (c.Rects[i].Contains(x, y)) return i;
            return -1;
        }

        void OneAtATime(SkCard c, string tag)
        {   // a new result replaces the last one of its kind (rolling a die again doesn't pile up cards)
            if (c == null) return;
            foreach (var old in skCards.ToArray()) if (old != c && old.Tag as string == tag && !old.Dead) SkClose(old);
            c.Tag = tag;
        }
        void SkUpdateCards()
        {
            for (int i = skCards.Count - 1; i >= 0; i--)
            {
                var c = skCards[i];
                if (c.Dead) { skCards.RemoveAt(i); continue; }
                if (c.Win != null && (c.Accent != c.DrawnAccent || c.Swatch != c.DrawnSwatch)) SkRender(c);     // set after it was shown
                if (c.Until > 0 && ticks >= c.Until && c.Hover == -2) { SkClose(c); skCards.RemoveAt(i); continue; }
                if (c.SoundLeft > 0 && ticks >= c.NextSound)
                {
                    c.SoundLeft--; c.NextSound = ticks + c.SoundEvery;
                    try { System.Media.SystemSounds.Exclamation.Play(); } catch { }
                    if (c.Who != null) { Say(c.Who, BubbleArt.Bang, 30); if (c.Who.OnFloor && c.Who.HopOff == 0 && (c.Who.State == LOOK || c.Who.State == WALK)) c.Who.HopV = -3.5f; }
                }
            }
            // where they go: above the penguin's head (stacked if it's holding more than one), or above the button
            var stack = new Dictionary<object, int>();
            var placed = new List<Rectangle>();
            // with the menu open, cards that land on it stay in front of it until closed
            Rectangle box = skBox != null && !skBox.IsDisposed && skBox.Visible ? skBox.Bounds : Rectangle.Empty;
            foreach (var c in skCards)
            {
                if (c.Win == null || fsNow) continue;
                int x, y;
                object key = c.Who != null && !penguinsOff && penguins.Contains(c.Who) && c.Who.State != OFF ? (object)c.Who : (object)skBtn;
                int up; stack.TryGetValue(key, out up);
                if (key is Penguin)
                {
                    var p = (Penguin)key;
                    int headTop = Zoom.Scr((int)(p.Y + p.HopOff) - HeadOf(p) - (p.BubbleTimer > 0 ? 26 : 4));
                    x = Zoom.Scr((int)p.X) - c.Win.W / 2;
                    y = headTop - c.Win.H - up;
                }
                else
                {
                    var b = skBtn != null && skButtonOn ? new Rectangle(skBtn.X, skBtn.Y, skBtn.W, skBtn.H) : new Rectangle(Screen.PrimaryScreen.WorkingArea.Right - 60, Screen.PrimaryScreen.WorkingArea.Bottom - 60, 40, 40);
                    x = b.Right - c.Win.W; y = b.Top - 8 - c.Win.H - up;
                }
                var scr = Screen.FromPoint(new Point(x + c.Win.W / 2, Math.Max(y, 0))).WorkingArea;
                x = Math.Max(scr.Left + 2, Math.Min(scr.Right - c.Win.W - 2, x));
                y = Math.Max(scr.Top + 2, y);
                bool onMenu = !box.IsEmpty && new Rectangle(x, y, c.Win.W, c.Win.H).IntersectsWith(box);
                if (onMenu)
                {   // same spot as always, but in front of the menu, and it waits for its ✕ while the menu is open
                    bool fresh = !c.Over;
                    c.Over = true;
                    if (c.Until > 0) c.Until = Math.Max(c.Until, ticks + 40);
                    if (fresh) SkNative.OnTop(c.Win.Handle);
                }
                else
                if (c.Over) { c.Over = false; if (c.Until > 0) c.Until = ticks + 4 * 33; }   // the menu closed: back to normal, gone soon
                // don't sit on another penguin's card: go above it
                for (int k = 0; k < 12; k++)
                {
                    var me = new Rectangle(x, y, c.Win.W, c.Win.H);
                    int hit = placed.FindIndex(r => r.IntersectsWith(me));
                    if (hit < 0) break;
                    y = placed[hit].Top - c.Win.H - 4;
                }
                if (y < scr.Top + 2) y = scr.Top + 2;
                placed.Add(new Rectangle(x, y, c.Win.W, c.Win.H));
                stack[key] = up + c.Win.H + 4;
                c.Win.MoveTo(x, y);
            }
        }
        bool WouldCover(SkCard c, Rectangle box)
        {   // (roughly: cards that belong to the button, or a penguin under the menu)
            if (c.Who != null && !penguinsOff && penguins.Contains(c.Who) && c.Who.State != OFF)
            {
                int px = Zoom.Scr((int)c.Who.X);
                return px > box.Left - c.Win.W / 2 && px < box.Right + c.Win.W / 2;
            }
            return true;
        }
        public bool SkCloseOver()
        {   // Esc or a click on the dimmed menu closes the cards sitting on it
            bool any = false;
            foreach (var c in skCards) if (c.Over && !c.Dead) { SkClose(c); any = true; }
            if (any && skBox != null) skBox.SetDim(false);
            return any;
        }

        // ================================================================ the command box
        public void SkOpenBox(string text)
        {
            if (skBox == null || skBox.IsDisposed) skBox = new SkBox(this);
            skBox.Open(text);
        }
        public void SkToggleBox()
        {
            if (skBox != null && !skBox.IsDisposed && skBox.Visible) skBox.Hide(); else SkOpenBox("");
        }
        public bool SkButtonOnLeft { get { return skBtn != null && skBtn.OnLeft; } }
        public void SkSetButtonStyle(int i)
        {   // 0-3 a style, 4 off
            if (i >= 4) { if (skButtonItem != null) skButtonItem.Checked = false; return; }
            SkButtonStyle = i; SkSet("ButtonStyle", i.ToString(CultureInfo.InvariantCulture));
            if (skButtonItem != null && !skButtonItem.Checked) skButtonItem.Checked = true;
            else if (skBtn != null) skBtn.Place();
            if (skBox != null && !skBox.IsDisposed && skBox.Visible) skBox.Follow();
        }
        public void SkFollowButton()
        {   // the open menu moves with the button while it's dragged (the cards follow on their own)
            if (skBox != null && !skBox.IsDisposed && skBox.Visible) skBox.Follow();
            SkUpdateCards();
        }
        public void SkSettingsFromButton()
        {   // right-click on the menu button: straight to Settings (again to close it)
            if (skBox != null && !skBox.IsDisposed && skBox.Visible && skBox.Page == "settings") { skBox.Hide(); return; }
            SkOpenPage("settings");
        }
        public void SkOpenPage(string page)
        {
            if (skBox == null || skBox.IsDisposed) skBox = new SkBox(this);
            skBox.Open("", page);
        }
        public Rectangle SkButtonRect { get { return skBtn != null && skButtonOn ? new Rectangle(skBtn.X + skBtn.Extra, skBtn.Y, skBtn.W - skBtn.Extra, skBtn.H) : Rectangle.Empty; } }
        public void SkSaveButtonPos(int x, int y) { SkSet("ButtonX", x.ToString(CultureInfo.InvariantCulture)); SkSet("ButtonY", y.ToString(CultureInfo.InvariantCulture)); }
        public Point? SkButtonPos()
        {
            var xs = SkGet("ButtonX", ""); var ys = SkGet("ButtonY", "");
            if (xs == "" || ys == "") return null;
            return new Point(ParseInt(xs), ParseInt(ys));
        }
        public int SkBadge() { return skTimers.Count + (swRunning ? 1 : 0); }
        public string SkBadgeText()
        {
            SkTimer next = null;
            foreach (var t in skTimers) if (!t.Alarm && t.End > DateTime.Now && (next == null || t.End < next.End)) next = t;
            if (next != null) return Left(next.End);
            if (swRunning) return Span(SwElapsed());
            return null;
        }

        // ---- every few ticks: anything due?
        void SkDue()
        {
            var now = DateTime.Now;
            foreach (var t in skTimers.ToArray())
            {
                if (t.Rung || t.End > now) continue;
                t.Rung = true;
                var tt = t;
                string what = string.IsNullOrEmpty(t.Label) ? (t.Alarm ? "Alarm" : "Time's up!") : t.Label;
                var c = SkShow(t.Alarm ? "Pebble" : "Pebble", t.Alarm ? "Alarm " + t.End.ToString("HH:mm") : "Time's up!", t.Alarm ? what : (string.IsNullOrEmpty(t.Label) ? Span(TimeSpan.FromSeconds(t.Total)) + " timer" : what),
                               0, t.Alarm ? new[] { "Stop", "Snooze 5 min" } : new[] { "Stop", "+5 min" }, delegate (int b)
                               {
                                   skTimers.Remove(tt);
                                   if (b == 1) { var n = new SkTimer { Id = skNextId++, End = DateTime.Now.AddMinutes(5), Label = tt.Label, Alarm = tt.Alarm, Total = 300 }; skTimers.Add(n); }
                                   SkSaveTimers();
                               });
                c.SoundLeft = 8; c.NextSound = ticks; c.SoundEvery = 270;
                c.OnClose = delegate { if (skTimers.Contains(tt)) { skTimers.Remove(tt); SkSaveTimers(); } };
                c.Accent = Sk.Gold;
                var pb = c.Who;
                if (pb != null && pb.State == SLEEP) { pb.State = LOOK; pb.Timer = 60; }       // Pebble, awake at once
            }
            foreach (var r in skReminders.ToArray())
            {
                if (r.Rung || r.Due > now) continue;
                r.Rung = true;
                var rr = r;
                bool late = (now - r.Due).TotalMinutes > 2;
                var c = SkShow("Pip", "Reminder" + (late ? " (was due " + r.Due.ToString("ddd HH:mm") + ")" : ""), r.Text, 0, new[] { "Done", "In 10 min", "In 1 hour" }, delegate (int b)
                {
                    skReminders.Remove(rr);
                    if (b == 1 || b == 2) skReminders.Add(new SkReminder { Id = skNextId++, Due = DateTime.Now.AddMinutes(b == 1 ? 10 : 60), Text = rr.Text });
                    SkSaveReminders();
                });
                c.Accent = Sk.Pink;
                c.SoundLeft = 3; c.NextSound = ticks; c.SoundEvery = 1800;
                c.OnClose = delegate { if (skReminders.Contains(rr)) { skReminders.Remove(rr); SkSaveReminders(); } };
            }
        }

        // ---- small helpers for times
        static string Span(TimeSpan s)
        {
            if (s.TotalSeconds < 0) s = TimeSpan.Zero;
            if (s.TotalHours >= 1) return string.Format("{0}:{1:00}:{2:00}", (int)s.TotalHours, s.Minutes, s.Seconds);
            return string.Format("{0}:{1:00}", s.Minutes, s.Seconds);
        }
        static string Left(DateTime end) { return Span(end - DateTime.Now); }
        static string Nice(TimeSpan s)
        {
            if (s.TotalSeconds < 60) return (int)Math.Round(s.TotalSeconds) + " s";
            if (s.TotalMinutes < 60) { int m = (int)Math.Round(s.TotalMinutes); return m + " min"; }
            int h = (int)s.TotalHours, mm = s.Minutes;
            return mm == 0 ? h + " h" : h + " h " + mm + " min";
        }
        static string When(DateTime d)
        {
            var now = DateTime.Now;
            if (d.Date == now.Date) return d.ToString("HH:mm");
            if (d.Date == now.Date.AddDays(1)) return "tomorrow " + d.ToString("HH:mm");
            return d.ToString("ddd d MMM HH:mm");
        }

        // ================================================================ timers, alarms, the stopwatch (Pebble, Puddle)
        bool swRunning; DateTime swStart; TimeSpan swAcc;
        readonly List<TimeSpan> swLaps = new List<TimeSpan>();
        TimeSpan SwElapsed() { return swAcc + (swRunning ? DateTime.Now - swStart : TimeSpan.Zero); }
        void SwToggle()
        {
            if (swRunning) { swAcc += DateTime.Now - swStart; swRunning = false; SkShow("Puddle", "Stopwatch stopped", Span(swAcc), 4); }
            else { swStart = DateTime.Now; swRunning = true; SkShow("Puddle", "Stopwatch going", "Click the button or type 'stopwatch' to stop", 3); }
        }
        void SwReset() { swRunning = false; swAcc = TimeSpan.Zero; swLaps.Clear(); }

        public void SkStartTimer(int seconds, string label)
        {
            if (seconds <= 0) return;
            var t = new SkTimer { Id = skNextId++, End = DateTime.Now.AddSeconds(seconds), Label = label, Total = seconds };
            skTimers.Add(t);
            SkSaveTimers();
            var p = Core("Pebble");
            SkShow("Pebble", "Timer: " + Span(TimeSpan.FromSeconds(seconds)), string.IsNullOrEmpty(label) ? Sk.P("I'll shout when it's done", "it'll ring when it's done") : label, 3, null, null, false);
            if (p != null && p.State == SLEEP) { p.State = LOOK; p.Timer = 40; }
        }
        public void SkStartAlarm(DateTime at, string label)
        {
            var t = new SkTimer { Id = skNextId++, End = at, Label = label, Alarm = true };
            skTimers.Add(t);
            SkSaveTimers();
            SkShow("Pebble", "Alarm set: " + When(at), string.IsNullOrEmpty(label) ? "in " + Nice(at - DateTime.Now) : label, 3, null, null, false);
        }
        public void SkRemind(DateTime at, string text)
        {
            skReminders.Add(new SkReminder { Id = skNextId++, Due = at, Text = text });
            skReminders.Sort((a, b) => a.Due.CompareTo(b.Due));
            SkSaveReminders();
            SkShow("Pip", "I'll remind you " + (at.Date == DateTime.Now.Date ? "at " : "") + When(at), text, 3, null, null, false);
        }

        // ---- reading "10", "10m", "1h30", "90s", "1:30" into seconds
        static readonly string Dur = @"(\d+(?:[.,]\d+)?)\s*(h|hr|hrs|hours?|m|min|mins|minutes?|s|sec|secs|seconds?)?(?:\s*(\d+)\s*(m|min|mins|minutes?|s|sec|secs|seconds?))?";
        static int ParseDur(Match m, int g0, string dflt = "m")
        {
            double v = double.Parse(m.Groups[g0].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
            string u = m.Groups[g0 + 1].Success && m.Groups[g0 + 1].Value.Length > 0 ? m.Groups[g0 + 1].Value : dflt;
            double s = v * (u.StartsWith("h") ? 3600 : u.StartsWith("s") ? 1 : 60);
            if (m.Groups[g0 + 2].Success && m.Groups[g0 + 2].Value.Length > 0)
            {
                double v2 = double.Parse(m.Groups[g0 + 2].Value, CultureInfo.InvariantCulture);
                string u2 = m.Groups[g0 + 3].Value;
                s += v2 * (u2.StartsWith("s") ? 1 : 60);
            }
            return (int)Math.Round(s);
        }
        // "7:30", "7pm", "19:00", "7.30am" -> the next such time (today, or tomorrow if it's passed)
        static bool ParseClock(string s, out DateTime at, bool tomorrow = false)
        {
            at = DateTime.MinValue;
            var m = Regex.Match(s.Trim(), @"^(\d{1,2})(?:[:.h](\d{2}))?\s*(am|pm|a|p)?$", RegexOptions.IgnoreCase);
            if (!m.Success) return false;
            int h = int.Parse(m.Groups[1].Value), mi = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0;
            string ap = m.Groups[3].Value.ToLowerInvariant();
            if (!m.Groups[2].Success && ap == "") return false;               // a lone number isn't a time
            if (ap.StartsWith("p") && h < 12) h += 12;
            if (ap.StartsWith("a") && h == 12) h = 0;
            if (h > 23 || mi > 59) return false;
            var d = DateTime.Today.AddHours(h).AddMinutes(mi);
            if (tomorrow) d = d.AddDays(1);
            else if (d <= DateTime.Now) d = d.AddDays(1);
            at = d; return true;
        }

        // ================================================================ building the box's rows from what's typed
        public List<SkRow> SkRows(string text)
        {
            var t = (text ?? "").Trim();
            var lo = t.ToLowerInvariant();
            var rows = new List<SkRow>();
            if (t.Length == 0) lo = "home";
            if (PageRows(rows, lo)) return rows;
            if (SiteRows(rows, t)) return rows;          // yt lofi · fb ... · gmail invoice
            Match m;

            // ---- timers
            if (lo == "timer" || lo == "timers" || lo == "t")
            {
                TimerRows(rows, true);
                foreach (int mins in new[] { 1, 5, 10, 15, 25, 45, 60 })
                {
                    int mm = mins;
                    rows.Add(new SkRow { Who = "Pebble", Icon = Sk.IClock, Title = "Timer " + (mins < 60 ? mins + " min" : "1 hour"), Click = delegate { SkStartTimer(mm * 60, null); } });
                }
                return rows;
            }
            if ((m = Regex.Match(lo, @"^(?:timer|t)\s+" + Dur + @"\s*(.*)$")).Success || (m = Regex.Match(lo, @"^()" + Dur.Substring(0, Dur.Length) + @"\s+(.*)$")).Success && false)
            {
                int secs = ParseDur(m, 1);
                string label = t.Substring(t.Length - m.Groups[5].Value.Length).Trim();
                rows.Add(new SkRow { Who = "Pebble", Icon = Sk.IClock, Primary = true, Title = "Start a " + Span(TimeSpan.FromSeconds(secs)) + " timer" + (label.Length > 0 ? ": " + label : ""), Sub = "done at " + DateTime.Now.AddSeconds(secs).ToString("HH:mm") + " · Enter", Click = delegate { SkStartTimer(secs, label); } });
                return rows;
            }
            if ((m = Regex.Match(lo, @"^(\d+(?:[.,]\d+)?)\s*(h|hr|hrs|hours?|m|min|mins|minutes?|s|sec|secs|seconds?)(?:\s+(.*))?$")).Success)
            {   // "10m pasta"
                double v = double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
                string u = m.Groups[2].Value;
                int secs = (int)Math.Round(v * (u.StartsWith("h") ? 3600 : u.StartsWith("s") ? 1 : 60));
                string label = m.Groups[3].Success ? t.Substring(t.Length - m.Groups[3].Value.Length).Trim() : "";
                rows.Add(new SkRow { Who = "Pebble", Icon = Sk.IClock, Primary = true, Title = "Start a " + Span(TimeSpan.FromSeconds(secs)) + " timer" + (label.Length > 0 ? ": " + label : ""), Sub = "done at " + DateTime.Now.AddSeconds(secs).ToString("HH:mm") + " · Enter", Click = delegate { SkStartTimer(secs, label); } });
                return rows;
            }
            if ((m = Regex.Match(lo, @"^alarm\s+(\S+(?:\s*(?:am|pm))?)\s*(.*)$")).Success)
            {
                DateTime at;
                string clock = m.Groups[1].Value;
                string rest = m.Groups[2].Value;
                var am = Regex.Match(t, @"^alarm\s+(\d{1,2}(?:[:.h]\d{2})?\s*(?:am|pm|a|p)?)\s*(.*)$", RegexOptions.IgnoreCase);
                if (am.Success && ParseClock(am.Groups[1].Value, out at))
                {
                    string label = am.Groups[2].Value.Trim();
                    rows.Add(new SkRow { Who = "Pebble", Icon = Sk.IBell, Primary = true, Title = "Set an alarm for " + When(at) + (label.Length > 0 ? ": " + label : ""), Sub = "in " + Nice(at - DateTime.Now) + " · Enter", Click = delegate { SkStartAlarm(at, label); } });
                }
                else rows.Add(new SkRow { Who = "Pebble", Icon = Sk.IBell, Title = "alarm 7:30   ·   alarm 6pm wake up", Sub = "a time, then what it's for (optional)" });
                return rows;
            }
            if (lo == "alarm" || lo == "alarms") { TimerRows(rows, true); rows.Add(new SkRow { Who = "Pebble", Icon = Sk.IBell, Title = "alarm 7:30   ·   alarm 6pm wake up", Sub = "type a time" }); return rows; }
            if (lo == "stopwatch" || lo == "sw" || lo == "stop watch")
            {
                rows.Add(new SkRow { Who = "Puddle", Icon = Sk.IStopwatch, Primary = true, Title = swRunning ? "Stop the stopwatch" : SwElapsed() > TimeSpan.Zero ? "Carry on" : "Start the stopwatch", Right = delegate { return Span(SwElapsed()); }, Click = SwToggle });
                if (SwElapsed() > TimeSpan.Zero) rows.Add(new SkRow { Who = "Puddle", Icon = Sk.IRefresh, Title = "Reset", Click = delegate { SwReset(); } });
                if (swRunning) rows.Add(new SkRow { Who = "Puddle", Icon = Sk.IAdd, Title = "Lap", Click = delegate { swLaps.Add(SwElapsed()); } });
                for (int i = swLaps.Count - 1; i >= 0 && i >= swLaps.Count - 5; i--) rows.Add(new SkRow { Who = "Puddle", Title = "Lap " + (i + 1), Right = Fixed(Span(swLaps[i])) });
                return rows;
            }

            // ---- reminders
            if (lo == "remind" || lo == "reminders" || lo == "reminder")
            {
                ReminderRows(rows, true);
                rows.Add(new SkRow { Who = "Pip", Icon = Sk.IBell, Title = "remind 20 call mum   ·   remind at 15:30 meeting   ·   remind tomorrow 9am bins", Sub = "how long (or when), then what" });
                return rows;
            }
            if (lo.StartsWith("remind"))
            {
                var rest = Regex.Replace(t, @"^remind(?:er)?\s+(?:me\s+)?", "", RegexOptions.IgnoreCase);
                DateTime at = DateTime.MinValue; string what = null;
                Match r;
                if ((r = Regex.Match(rest, @"^(?:in\s+)?" + Dur + @"\s+(?:to\s+)?(.+)$", RegexOptions.IgnoreCase)).Success)
                { at = DateTime.Now.AddSeconds(ParseDur(r, 1)); what = r.Groups[5].Value; }
                else if ((r = Regex.Match(rest, @"^(tomorrow\s+)?(?:at\s+)?(\d{1,2}(?:[:.h]\d{2})?\s*(?:am|pm|a|p)?)\s+(?:to\s+)?(.+)$", RegexOptions.IgnoreCase)).Success && ParseClock(r.Groups[2].Value, out at, r.Groups[1].Success && r.Groups[1].Value.Length > 0))
                { what = r.Groups[3].Value; }
                else if ((r = Regex.Match(rest, @"^tomorrow\s+(?:to\s+)?(.+)$", RegexOptions.IgnoreCase)).Success)
                { at = DateTime.Today.AddDays(1).AddHours(9); what = r.Groups[1].Value; }
                if (what != null && at > DateTime.Now)
                {
                    var a = at; var w = what.Trim();
                    rows.Add(new SkRow { Who = "Pip", Icon = Sk.IBell, Primary = true, Title = "Remind me " + When(a) + ": " + w, Sub = "in " + Nice(a - DateTime.Now) + " · Enter", Click = delegate { SkRemind(a, w); } });
                }
                else rows.Add(new SkRow { Who = "Pip", Icon = Sk.IBell, Title = "remind 20 call mum   ·   remind at 15:30 meeting", Sub = "how long (or when), then what" });
                return rows;
            }

            // ---- weather and clocks
            if (lo == "weather" || lo == "w" || lo == "forecast" || lo.StartsWith("weather ")) { WeatherRows(rows, lo.StartsWith("weather ") ? t.Substring(8).Trim() : null); return rows; }
            if (lo.StartsWith("city ")) { CityRows(rows, t.Substring(5).Trim()); return rows; }
            if (lo == "clock" || lo == "clocks" || lo == "time" || lo == "date" || lo == "calendar") { ClockRows(rows); return rows; }
            if ((m = Regex.Match(t, @"^clocks?\s+(add|remove|delete|del)\s+(.+)$", RegexOptions.IgnoreCase)).Success) { ClockEditRows(rows, m.Groups[1].Value.ToLowerInvariant() == "add", m.Groups[2].Value.Trim()); return rows; }

            // ---- music
            if (lo == "music" || lo == "media" || lo == "playing" || lo == "now playing" || lo == "youtube" || lo == "song") { MusicRows(rows); return rows; }
            if (lo == "pause" || lo == "play" || lo == "next" || lo == "skip" || lo == "prev" || lo == "previous" || lo == "back")
            {
                string verb = lo == "skip" ? "next" : lo == "previous" || lo == "back" ? "prev" : lo;
                var cur = SkMedia.Current();
                string what = cur != null ? (cur.Title ?? cur.App) : "whatever's playing";
                rows.Add(new SkRow { Who = "Ziggy", Icon = verb == "next" ? Sk.INext : verb == "prev" ? Sk.IPrev : verb == "pause" ? Sk.IPause : Sk.IPlay, Primary = true,
                                     Title = (verb == "next" ? "Next: skip " : verb == "prev" ? "Back: " : verb == "pause" ? "Pause " : "Play ") + what, Sub = "Enter",
                                     Click = delegate { SkMediaDo(cur, verb); } });
                MusicRows(rows);
                return rows;
            }
            if ((m = Regex.Match(lo, @"^(?:vol|volume)\s*(up|down|\+|-|\d{1,3})?%?$")).Success)
            {
                string a = m.Groups[1].Value;
                float now = AudioMeter.GetVolume();
                float to = a == "up" || a == "+" ? now + 0.1f : a == "down" || a == "-" ? now - 0.1f : a.Length > 0 ? int.Parse(a) / 100f : -1;
                if (to >= 0) { to = Math.Max(0, Math.Min(1, to)); float tt = to; rows.Add(new SkRow { Who = "Ziggy", Icon = Sk.IVol, Primary = true, Title = "Volume to " + (int)Math.Round(to * 100) + "%", Sub = "now " + (int)Math.Round(now * 100) + "% · Enter", Click = delegate { AudioMeter.SetVolume(tt); } }); }
                VolumeRow(rows);
                return rows;
            }
            if (lo == "mute" || lo == "unmute") { rows.Add(new SkRow { Who = "Waddles", Icon = Sk.IMute, Primary = true, Title = AudioMeter.GetMute() ? "Unmute" : "Mute", Sub = "the PC's sound · Enter", Click = delegate { SkMute(); } }); return rows; }

            // ---- quick actions
            if (lo == "actions" || lo == "action" || lo == "pc") { ActionRows(rows); return rows; }
            if (lo == "lock") { rows.Add(new SkRow { Who = "Waddles", Icon = Sk.ILock, Primary = true, Title = "Lock the PC", Sub = "Enter", Click = delegate { SkLock(); } }); return rows; }
            if (lo == "sleep" || lo == "suspend") { rows.Add(new SkRow { Who = "Waddles", Icon = Sk.IPower, Primary = true, Title = "Put the PC to sleep", Sub = "Enter", Click = delegate { SkSleep(); } }); return rows; }
            if ((m = Regex.Match(lo, @"^(?:dnd|quiet|do not disturb|focus)(?:\s+(off|on|" + Dur + @"))?$")).Success)
            {
                bool off = m.Groups[1].Value == "off" || (m.Groups[1].Value == "" && QuietOn);
                int secs = m.Groups[2].Success && m.Groups[2].Value.Length > 0 ? ParseDur(m, 2) : 3600;
                rows.Add(new SkRow { Who = "Waddles", Icon = Sk.IMoon, Primary = true, Title = off ? "End quiet time" : "Quiet time for " + Nice(TimeSpan.FromSeconds(secs)), Sub = off ? "Enter" : Sk.P("the penguins nap, no activities · Enter", "fewer pop-ups · Enter"), Click = delegate { SkQuiet(off ? 0 : secs); } });
                return rows;
            }
            if (lo == "bin" || lo == "empty bin" || lo == "recycle bin" || lo == "trash" || lo == "empty trash") { BinRow(rows, true); return rows; }

            // ---- coin, dice, picking
            if (lo == "coin" || lo == "flip" || lo == "flip a coin" || lo == "heads or tails") { rows.Add(new SkRow { Who = "Mochi", Icon = Sk.IShuffle, Primary = true, Title = "Flip a coin", Sub = "Enter", Click = delegate { SkCoin(); } }); return rows; }
            if ((m = Regex.Match(lo, @"^(?:roll|dice|die)(?:\s+(\d*)d(\d+))?$|^(\d*)d(\d+)$")).Success)
            {
                int n = 1, sides = 6;
                string ns = m.Groups[1].Success && m.Groups[1].Value.Length > 0 ? m.Groups[1].Value : m.Groups[3].Value;
                string ss = m.Groups[2].Success && m.Groups[2].Value.Length > 0 ? m.Groups[2].Value : m.Groups[4].Value;
                if (ns.Length > 0) n = Math.Max(1, Math.Min(10, int.Parse(ns)));
                if (ss.Length > 0) sides = Math.Max(2, Math.Min(1000, int.Parse(ss)));
                int nn = n, sd = sides;
                rows.Add(new SkRow { Who = "Mochi", Icon = Sk.IShuffle, Primary = true, Title = "Roll " + (n > 1 ? n.ToString() : "a") + " d" + sides, Sub = "Enter", Click = delegate { SkRoll(nn, sd); } });
                return rows;
            }
            if ((m = Regex.Match(t, @"^(?:pick|choose|decide)\s*(?:between|from)?\s*(.*)$", RegexOptions.IgnoreCase)).Success)
            {
                var items = SplitChoices(m.Groups[1].Value);
                if (items.Count >= 2) rows.Add(new SkRow { Who = "Pearl", Icon = Sk.IShuffle, Primary = true, Title = "Pick one of " + items.Count + ": " + string.Join(", ", items.ToArray()), Sub = "Enter", Click = delegate { SkPick(items); } });
                else rows.Add(new SkRow { Who = "Pearl", Icon = Sk.IShuffle, Title = "pick pizza, sushi, noodles   ·   pick tea or coffee", Sub = "a few things, separated by commas or 'or'" });
                return rows;
            }
            if (Regex.IsMatch(lo, @"^.+\s+or\s+.+\?$")) { var items = SplitChoices(t.TrimEnd('?')); rows.Add(new SkRow { Who = "Pearl", Icon = Sk.IShuffle, Primary = true, Title = "Pick for me: " + string.Join(" or ", items.ToArray()), Sub = "Enter", Click = delegate { SkPick(items); } }); return rows; }

            // ---- colour
            if (lo == "colour" || lo == "color" || lo == "colour picker" || lo == "color picker" || lo == "pick colour" || lo == "pick color" || lo == "eyedropper")
            { rows.Add(new SkRow { Who = "Doodle", Icon = Sk.IColour, Primary = true, Title = "Pick a colour from the screen", Sub = "click anywhere; Esc to cancel · Enter", Click = delegate { SkPickColour(); } }); return rows; }

            // ---- apps
            if (lo == "apps" || lo == "favourites" || lo == "favorites" || lo == "fav" || lo == "favs") { FavRows(rows, true); return rows; }
            if ((m = Regex.Match(t, @"^fav(?:ourite|orite)?s?\s+add\s+(.+)$", RegexOptions.IgnoreCase)).Success) { FavAddRows(rows, m.Groups[1].Value.Trim()); return rows; }
            if (lo == "downloads" || lo == "download") { rows.Add(new SkRow { Who = "Bolt", Icon = Sk.IDownload, Primary = true, Title = "Open the Downloads folder", Click = delegate { Launch(DownloadsDir()); } }); if (lastDownload != null && File.Exists(lastDownload)) rows.Add(DownloadRow(lastDownload)); return rows; }
            if ((m = Regex.Match(t, @"^(?:open|launch|run|start)\s+(.+)$", RegexOptions.IgnoreCase)).Success) { OpenRows(rows, m.Groups[1].Value.Trim(), true); if (rows.Count > 0) return rows; }

            // ---- the calculator, units
            string calc;
            if (UnitRows(rows, lo)) return rows;
            if (TryCalc(t, out calc))
            {
                string res = calc;
                rows.Add(new SkRow { Who = "Wobble", Icon = Sk.ICalc, Primary = true, Title = "= " + res, Sub = t + " · Enter copies it", Click = delegate { SkCopy(res, "Wobble", "= " + res); } });
                return rows;
            }
            if (lo == "calc" || lo == "calculator" || lo == "=" || lo == "maths" || lo == "math")
            {
                rows.Add(new SkRow { Who = "Wobble", Icon = Sk.ICalc, Title = "Type a sum: 12*7.5   ·   15% of 240   ·   (3+4)^2   ·   sqrt(2)", Sub = "or units: 5 ft in cm, 100 f in c, 3 kg in lb" });
                rows.Add(new SkRow { Who = "Wobble", Icon = Sk.IOpen, Primary = true, Title = "Open Windows Calculator", Click = delegate { Launch("calc.exe"); } });
                return rows;
            }

            // ---- stage 2's words
            if (Stage2Rows(rows, t, lo)) return rows;

            // ---- nothing matched: an app by that name?
            OpenRows(rows, t, false);
            bool apps = rows.Count > 0;
            WebRow(rows, t, !apps && rows.Count == 0);
            if (!apps) rows.Add(new SkRow { Icon = Sk.ISearch, IconColor = Sk.Dim, Title = "Try: timer 10 · remind 20 call mum · 12*7 · weather · yt lofi · gmail invoice", Sub = Sk.P("or click a penguin to see what it can do", "or pick a tab above") });
            return rows;
        }
        static Func<string> Fixed(string s) { return delegate { return s; }; }
        static List<string> SplitChoices(string s)
        {
            var l = new List<string>();
            foreach (var part in Regex.Split(s, @"\s*(?:,|;|/|\bor\b)\s*", RegexOptions.IgnoreCase)) { var p = part.Trim(); if (p.Length > 0) l.Add(p); }
            return l;
        }

        void HomeGoing(List<SkRow> rows)
        {
            int n0 = rows.Count;
            TimerRows(rows, false);
            if (swRunning || SwElapsed() > TimeSpan.Zero)
                rows.Add(new SkRow { Who = "Puddle", Icon = Sk.IStopwatch, Title = swRunning ? "Stopwatch" : "Stopwatch (stopped)", Right = delegate { return Span(SwElapsed()); }, Click = SwToggle }.Btn(swRunning ? Sk.IPause : Sk.IPlay, SwToggle).Btn(Sk.IRefresh, SwReset));
            ReminderRows(rows, false);
            if (QuietOn) rows.Add(new SkRow { Who = "Waddles", Icon = Sk.IMoon, Title = "Quiet time", Sub = "till " + quietEnd.ToString("HH:mm"), Click = delegate { SkQuiet(0); }, Close = delegate { SkQuiet(0); } });
            if (rows.Count > n0) rows.Insert(n0, new SkRow { Head = true, Title = "GOING ON" });
        }
        void HomePlaying(List<SkRow> rows)
        {
            var media = SkMedia.List();
            if (media.Count > 0)
            {
                rows.Add(new SkRow { Head = true, Title = "PLAYING" });
                foreach (var mi in media) rows.Add(MediaRow(mi));
            }
        }
        void HomeShelf(List<SkRow> rows)
        {
            if (skFavs.Count > 0)
            {
                rows.Add(new SkRow { Head = true, Title = Sk.P("JUNIPER'S SHELF", "THE SHELF") });
                for (int i = 0; i < skFavs.Count && i < 4; i++) rows.Add(FavRow(skFavs[i]));
            }
        }

        void TimerRows(List<SkRow> rows, bool head)
        {
            var l = new List<SkTimer>(skTimers);
            l.Sort((a, b) => a.End.CompareTo(b.End));
            if (head && l.Count > 0) rows.Add(new SkRow { Head = true, Title = "TIMERS AND ALARMS" });
            foreach (var t in l)
            {
                var tt = t;
                rows.Add(new SkRow
                {
                    Who = "Pebble", Icon = t.Alarm ? Sk.IBell : Sk.IClock,
                    Title = t.Alarm ? "Alarm " + When(t.End) : (string.IsNullOrEmpty(t.Label) ? Span(TimeSpan.FromSeconds(t.Total)) + " timer" : t.Label),
                    Sub = t.Alarm ? (string.IsNullOrEmpty(t.Label) ? null : t.Label) : "done at " + t.End.ToString("HH:mm"),
                    Right = delegate { return tt.End > DateTime.Now ? (tt.Alarm ? "in " + Nice(tt.End - DateTime.Now) : Left(tt.End)) : "done!"; },
                    RightColor = Sk.Gold,
                    Close = delegate { skTimers.Remove(tt); SkSaveTimers(); }
                });
            }
        }
        void ReminderRows(List<SkRow> rows, bool head)
        {
            if (head && skReminders.Count > 0) rows.Add(new SkRow { Head = true, Title = "REMINDERS" });
            int n = 0;
            foreach (var r in skReminders)
            {
                if (!head && n >= 4) break;
                n++;
                var rr = r;
                rows.Add(new SkRow { Who = "Pip", Icon = Sk.IBell, IconColor = Sk.Pink, Title = r.Text, Sub = When(r.Due), Right = delegate { return rr.Due > DateTime.Now ? "in " + Nice(rr.Due - DateTime.Now) : "now"; }, RightColor = Sk.Pink,
                                     Close = delegate { skReminders.Remove(rr); SkSaveReminders(); } });
            }
        }

        // ================================================================ the calculator (Wobble)
        bool TryCalc(string s, out string result)
        {
            result = null;
            var x = s.Trim().TrimStart('=').Trim();
            if (x.Length == 0 || !Regex.IsMatch(x, @"\d")) return false;
            x = Regex.Replace(x, @"(\d+(?:[.,]\d+)?)\s*%\s*of\s*", "($1/100)*", RegexOptions.IgnoreCase);
            if (!Regex.IsMatch(x, @"^[\d\s.,+\-*/x×÷^%()a-z]+$", RegexOptions.IgnoreCase)) return false;
            if (Regex.IsMatch(x, @"^\s*-?\d+(?:[.,]\d+)?\s*$")) return false;            // just a number
            try
            {
                var p = new Calc(x);
                double v = p.Run();
                if (double.IsNaN(v) || double.IsInfinity(v)) return false;
                result = Fmt(v);
                return true;
            }
            catch { return false; }
        }
        static string Fmt(double v)
        {
            if (Math.Abs(v) >= 1e15 || (Math.Abs(v) < 1e-6 && v != 0)) return v.ToString("G10", CultureInfo.InvariantCulture);
            double r = Math.Round(v, 10);
            return r.ToString("#,##0.##########", CultureInfo.InvariantCulture);
        }
        class Calc
        {
            readonly string s; int i;
            public Calc(string text) { s = text.Replace("×", "*").Replace("÷", "/").Replace("−", "-").Replace("π", "pi").Replace("√", "sqrt").Replace(",", "").ToLowerInvariant(); }
            public double Run() { double v = Sum(); Ws(); if (i < s.Length) throw new FormatException(); return v; }
            void Ws() { while (i < s.Length && s[i] == ' ') i++; }
            bool Eat(char c) { Ws(); if (i < s.Length && s[i] == c) { i++; return true; } return false; }
            double Sum()
            {
                double v = Prod();
                while (true) { if (Eat('+')) v += Prod(); else if (Eat('-')) v -= Prod(); else return v; }
            }
            double Prod()
            {
                double v = Pow();
                while (true)
                {
                    Ws();
                    if (Eat('*') || (i < s.Length && s[i] == 'x' && (i + 1 >= s.Length || !char.IsLetter(s[i + 1])) && ++i > 0)) v *= Pow();
                    else if (Eat('/')) v /= Pow();
                    else if (i < s.Length && (s[i] == '(' || char.IsLetter(s[i]))) v *= Pow();        // 2(3+4), 2pi
                    else return v;
                }
            }
            double Pow() { double b = Unary(); if (Eat('^')) return Math.Pow(b, Unary2()); return b; }
            double Unary2() { if (Eat('-')) return -Unary2(); return Pow(); }
            double Unary()
            {
                if (Eat('-')) return -Unary();
                if (Eat('+')) return Unary();
                double v = Atom();
                while (Eat('%')) v /= 100;
                return v;
            }
            double Atom()
            {
                Ws();
                if (Eat('(')) { double v = Sum(); if (!Eat(')')) throw new FormatException(); return v; }
                int st = i;
                if (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.'))
                {
                    while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
                    if (i < s.Length && s[i] == 'e' && i + 1 < s.Length && (char.IsDigit(s[i + 1]) || s[i + 1] == '-'))
                    { i += 2; while (i < s.Length && char.IsDigit(s[i])) i++; }
                    return double.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
                }
                while (i < s.Length && char.IsLetter(s[i])) i++;
                string w = s.Substring(st, i - st);
                switch (w)
                {
                    case "pi": return Math.PI;
                    case "e": return Math.E;
                    case "sqrt": return Math.Sqrt(Arg());
                    case "sin": return Math.Sin(Arg() * Math.PI / 180);
                    case "cos": return Math.Cos(Arg() * Math.PI / 180);
                    case "tan": return Math.Tan(Arg() * Math.PI / 180);
                    case "log": return Math.Log10(Arg());
                    case "ln": return Math.Log(Arg());
                    case "abs": return Math.Abs(Arg());
                    case "round": return Math.Round(Arg());
                    case "floor": return Math.Floor(Arg());
                    case "ceil": return Math.Ceiling(Arg());
                }
                throw new FormatException();
            }
            double Arg() { if (Eat('(')) { double v = Sum(); if (!Eat(')')) throw new FormatException(); return v; } return Unary(); }
        }

        // ---- units: "5 ft in cm"
        static readonly Dictionary<string, KeyValuePair<string, double>> Units = MakeUnits();
        static Dictionary<string, KeyValuePair<string, double>> MakeUnits()
        {
            var d = new Dictionary<string, KeyValuePair<string, double>>();
            Action<string, double, string[]> add = delegate (string kind, double f, string[] names) { foreach (var n in names) d[n] = new KeyValuePair<string, double>(kind, f); };
            add("len", 0.001, new[] { "mm", "millimetre", "millimetres", "millimeter", "millimeters" });
            add("len", 0.01, new[] { "cm", "centimetre", "centimetres", "centimeter", "centimeters" });
            add("len", 1, new[] { "m", "metre", "metres", "meter", "meters" });
            add("len", 1000, new[] { "km", "kilometre", "kilometres", "kilometer", "kilometers" });
            add("len", 0.0254, new[] { "in", "inch", "inches", "\"" });
            add("len", 0.3048, new[] { "ft", "foot", "feet", "'" });
            add("len", 0.9144, new[] { "yd", "yard", "yards" });
            add("len", 1609.344, new[] { "mi", "mile", "miles" });
            add("len", 1852, new[] { "nmi", "nm", "nautical mile", "nautical miles" });
            add("mass", 0.000001, new[] { "mg", "milligram", "milligrams" });
            add("mass", 0.001, new[] { "g", "gram", "grams", "gr" });
            add("mass", 1, new[] { "kg", "kilo", "kilos", "kilogram", "kilograms" });
            add("mass", 1000, new[] { "t", "tonne", "tonnes", "ton", "tons" });
            add("mass", 0.028349523125, new[] { "oz", "ounce", "ounces" });
            add("mass", 0.45359237, new[] { "lb", "lbs", "pound", "pounds" });
            add("mass", 6.35029318, new[] { "st", "stone", "stones" });
            add("vol", 0.001, new[] { "ml", "millilitre", "millilitres", "milliliter", "milliliters" });
            add("vol", 0.01, new[] { "cl" });
            add("vol", 1, new[] { "l", "litre", "litres", "liter", "liters" });
            add("vol", 3.785411784, new[] { "gal", "gallon", "gallons" });
            add("vol", 0.946352946, new[] { "qt", "quart", "quarts" });
            add("vol", 0.473176473, new[] { "pt", "pint", "pints" });
            add("vol", 0.2365882365, new[] { "cup", "cups" });
            add("vol", 0.0295735295625, new[] { "floz", "fl oz" });
            add("vol", 0.01478676478125, new[] { "tbsp", "tablespoon", "tablespoons" });
            add("vol", 0.00492892159375, new[] { "tsp", "teaspoon", "teaspoons" });
            add("speed", 1, new[] { "m/s", "mps" });
            add("speed", 1 / 3.6, new[] { "km/h", "kmh", "kph" });
            add("speed", 0.44704, new[] { "mph" });
            add("speed", 0.514444444, new[] { "kn", "knot", "knots" });
            add("area", 1, new[] { "m2", "m²", "sqm" });
            add("area", 1e6, new[] { "km2", "km²" });
            add("area", 1e4, new[] { "ha", "hectare", "hectares" });
            add("area", 4046.8564224, new[] { "acre", "acres" });
            add("area", 0.09290304, new[] { "ft2", "ft²", "sqft" });
            add("time", 1, new[] { "s", "sec", "secs", "second", "seconds" });
            add("time", 60, new[] { "min", "mins", "minute", "minutes" });
            add("time", 3600, new[] { "h", "hr", "hrs", "hour", "hours" });
            add("time", 86400, new[] { "d", "day", "days" });
            add("time", 604800, new[] { "wk", "week", "weeks" });
            add("data", 1, new[] { "b", "byte", "bytes" });
            add("data", 1024, new[] { "kb", "kib" });
            add("data", 1048576, new[] { "mb", "mib" });
            add("data", 1073741824, new[] { "gb", "gib" });
            add("data", 1099511627776, new[] { "tb", "tib" });
            add("temp", 0, new[] { "c", "°c", "celsius", "degc" });
            add("temp", 1, new[] { "f", "°f", "fahrenheit", "degf" });
            add("temp", 2, new[] { "k", "kelvin" });
            return d;
        }
        bool UnitRows(List<SkRow> rows, string lo)
        {
            var m = Regex.Match(lo, @"^\s*(-?[\d.,]+)\s*([a-z°²/""']+(?:\s?oz)?)\s+(?:in|to|as|into|=)\s+([a-z°²/""']+(?:\s?oz)?)\s*$");
            if (!m.Success) return false;
            KeyValuePair<string, double> a, b;
            string ua = m.Groups[2].Value.Trim(), ub = m.Groups[3].Value.Trim();
            if (!Units.TryGetValue(ua, out a) || !Units.TryGetValue(ub, out b) || a.Key != b.Key) return false;
            double v;
            if (!double.TryParse(m.Groups[1].Value.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return false;
            double r;
            if (a.Key == "temp")
            {
                double c = a.Value == 0 ? v : a.Value == 1 ? (v - 32) * 5 / 9 : v - 273.15;
                r = b.Value == 0 ? c : b.Value == 1 ? c * 9 / 5 + 32 : c + 273.15;
            }
            else r = v * a.Value / b.Value;
            string res = Fmt(Math.Round(r, Math.Abs(r) < 1 ? 6 : 3));
            string txt = res + " " + ub;
            rows.Add(new SkRow { Who = "Wobble", Icon = Sk.ICalc, Primary = true, Title = Fmt(v) + " " + ua + " = " + txt, Sub = "Enter copies " + res, Click = delegate { SkCopy(res, "Wobble", "= " + txt); } });
            return true;
        }
        void SkCopy(string text, string who, string title)
        {
            try { Clipboard.SetText(text); } catch { }
            SkShow(who, title, "copied", 3, null, null, false);
        }

        // ================================================================ Mochi's coin and dice, Pearl's picks
        void SkCoin()
        {
            bool heads = rnd.Next(2) == 0;
            var p = Core("Mochi");
            if (p != null && p.OnFloor && p.HopOff == 0 && p.State != GIG) p.HopV = -5f;
            OneAtATime(SkShow("Mochi", heads ? "Heads!" : "Tails!", Sk.P("the fish landed " + (heads ? "head" : "tail") + " up", "flipped a coin"), 6, new[] { "Again" }, delegate (int b) { if (b == 0) SkCoin(); }), "fun");
        }
        void SkRoll(int n, int sides)
        {
            var vals = new List<string>(); int sum = 0;
            for (int i = 0; i < n; i++) { int v = 1 + rnd.Next(sides); sum += v; vals.Add(v.ToString()); }
            OneAtATime(SkShow("Mochi", n > 1 ? sum + "  (" + string.Join(" + ", vals.ToArray()) + ")" : vals[0], "rolled " + (n > 1 ? n.ToString() : "a") + " d" + sides, 6, new[] { "Again" }, delegate (int b) { if (b == 0) SkRoll(n, sides); }), "fun");
        }
        void SkPick(List<string> items)
        {
            if (items.Count == 0) return;
            string pick = items[rnd.Next(items.Count)];
            OneAtATime(SkShow("Pearl", pick + "!", "out of " + string.Join(", ", items.ToArray()), 8, new[] { "Again" }, delegate (int b) { if (b == 0) SkPick(items); }), "fun");
        }

        // ================================================================ Waddles' quick actions
        DateTime quietEnd;
        bool QuietOn { get { return quietEnd > DateTime.Now; } }
        public bool SkIsQuiet() { return QuietOn; }
        void SkQuiet(int secs)
        {
            if (secs <= 0) { quietEnd = DateTime.MinValue; SkShow("Waddles", "Quiet time's over", "everyone's up again", 3); foreach (var p in penguins) if (p.State == SLEEP && p.Job == null) p.Timer = Math.Min(p.Timer, 40 + rnd.Next(60)); return; }
            quietEnd = DateTime.Now.AddSeconds(secs);
            ClearStage();
            foreach (var p in penguins) if (p.OnFloor && p.Job == null && (p.State == WALK || p.State == LOOK || p.State == IDLE)) { p.State = SLEEP; p.Timer = 900 + rnd.Next(600); p.Tick = 0; }
            SkShow("Waddles", "Quiet time till " + quietEnd.ToString("HH:mm"), Sk.P("shh... everyone's napping", "fewer pop-ups till then"), 4, null, null, false);
        }
        void SkQuietTick()
        {
            if (!QuietOn || ticks % 60 != 0) return;
            foreach (var p in penguins) if (p.State == SLEEP) p.Timer = Math.Max(p.Timer, 300);
        }
        void SkLock() { SkNative.LockWorkStation(); }
        void SkSleep()
        {
            SkShow("Waddles", "Put the PC to sleep?", null, 15, new[] { "Sleep", "Not now" }, delegate (int b) { if (b == 0) Application.SetSuspendState(PowerState.Suspend, false, false); });
        }
        void SkMute() { bool m = !AudioMeter.GetMute(); AudioMeter.SetMute(m); SkShow("Waddles", m ? "Muted" : "Sound on", null, 2, null, null, false); }
        long BinSize(out long items)
        {
            var q = new SkNative.SHQUERYRBINFO { cbSize = Marshal.SizeOf(typeof(SkNative.SHQUERYRBINFO)) };
            items = 0;
            try { if (SkNative.SHQueryRecycleBin(null, ref q) == 0) { items = q.i64NumItems; return q.i64Size; } } catch { }
            return -1;
        }
        static string Bytes(long b)
        {
            if (b < 1024) return b + " B";
            if (b < 1048576) return (b / 1024.0).ToString("0", CultureInfo.InvariantCulture) + " KB";
            if (b < 1073741824) return (b / 1048576.0).ToString("0.#", CultureInfo.InvariantCulture) + " MB";
            return (b / 1073741824.0).ToString("0.##", CultureInfo.InvariantCulture) + " GB";
        }
        void BinRow(List<SkRow> rows, bool primary)
        {
            long items, size = BinSize(out items);
            rows.Add(new SkRow { Who = "Waddles", Icon = Sk.IBin, Primary = primary, Id = "bin", Title = items == 0 ? "The Recycle Bin is empty" : "Empty the Recycle Bin", Sub = items > 0 ? items + " item" + (items == 1 ? "" : "s") + ", " + Bytes(size) + " · Windows will ask to be sure" : null,
                                 Click = items == 0 ? (Action)null : delegate { SkNative.SHEmptyRecycleBin(IntPtr.Zero, null, 0); } });
        }
        void ActionRows(List<SkRow> rows)
        {
            rows.Add(new SkRow { Who = "Waddles", Icon = Sk.ILock, Title = "Lock the PC", Leave = true, Click = delegate { SkLock(); } });
            rows.Add(new SkRow { Who = "Waddles", Icon = Sk.IPower, Title = "Sleep", Leave = true, Click = delegate { SkSleep(); } });
            rows.Add(new SkRow { Who = "Waddles", Icon = Sk.IMute, Id = "mute", Title = AudioMeter.GetMute() ? "Unmute" : "Mute", Click = delegate { SkMute(); } });
            rows.Add(new SkRow { Who = "Waddles", Icon = Sk.IMoon, Id = "quiet", Title = QuietOn ? "End quiet time" : "Quiet time (1 hour)", Sub = QuietOn ? "till " + quietEnd.ToString("HH:mm") : Sk.P("the penguins nap and leave you be", "fewer pop-ups for an hour"), Click = delegate { SkQuiet(QuietOn ? 0 : 3600); } });
            BinRow(rows, false);
            VolumeRow(rows);
        }

        // ================================================================ Ziggy: music, videos (anything Windows' media controls know: YouTube in a browser, Spotify...)
        SkRow MediaRow(SkMedia.Info mi)
        {
            var info = mi;
            var r = new SkRow { Who = "Ziggy", Picture = mi.Thumb, Title = string.IsNullOrEmpty(mi.Title) ? mi.App : mi.Title,
                                Sub = (string.IsNullOrEmpty(mi.Artist) ? "" : mi.Artist + " · ") + mi.App + (mi.Playing ? "" : " · paused"), Icon = mi.Playing ? Sk.IPlay : Sk.IPause };
            r.Btn(Sk.IPrev, delegate { SkMediaDo(info, "prev"); });
            r.Btn(mi.Playing ? Sk.IPause : Sk.IPlay, delegate { SkMediaDo(info, mi.Playing ? "pause" : "play"); });
            r.Btn(Sk.INext, delegate { SkMediaDo(info, "next"); });
            return r;
        }
        void VolumeRow(List<SkRow> rows)
        {
            var r = new SkRow { Who = "Ziggy", Icon = AudioMeter.GetMute() ? Sk.IMute : Sk.IVol, Title = "Volume", Right = delegate { return AudioMeter.GetMute() ? "muted" : (int)Math.Round(AudioMeter.GetVolume() * 100) + "%"; } };
            r.Btn(Sk.IMinus, delegate { AudioMeter.SetVolume(AudioMeter.GetVolume() - 0.06f); });
            r.Btn(Sk.IMute, delegate { AudioMeter.SetMute(!AudioMeter.GetMute()); });
            r.Btn(Sk.IAdd, delegate { AudioMeter.SetVolume(AudioMeter.GetVolume() + 0.06f); });
            rows.Add(r);
        }
        void MusicRows(List<SkRow> rows)
        {
            var l = SkMedia.List();
            if (l.Count == 0) rows.Add(new SkRow { Who = "Ziggy", Icon = Sk.IPlay, Title = "Nothing's playing", Sub = "play something (YouTube, Spotify...) and it shows up here" });
            foreach (var mi in l) rows.Add(MediaRow(mi));
            VolumeRow(rows);
        }
        void SkMediaDo(SkMedia.Info mi, string verb)
        {
            bool ok = SkMedia.Do(mi, verb);
            var z = Core("Ziggy");
            if (z != null && verb != "pause" && z.OnFloor && z.HopOff == 0 && z.State != GIG) z.HopV = -3f;
            if (!ok) SkShow("Ziggy", "Nothing to " + (verb == "prev" ? "go back to" : verb), "play something first", 3, null, null, false);
        }

        // ================================================================ Doodle's colour picker
        void SkPickColour()
        {
            if (skBox != null && skBox.Visible) skBox.Hide();
            var f = new SkColourPicker();
            f.Picked += delegate (Color c)
            {
                string hex = "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
                string rgb = "rgb(" + c.R + ", " + c.G + ", " + c.B + ")";
                try { Clipboard.SetText(hex); } catch { }
                var card = SkShow("Doodle", hex + " copied", rgb, 12, new[] { "Copy RGB", "Another" }, delegate (int b)
                {
                    if (b == 0) try { Clipboard.SetText(rgb); } catch { }
                    if (b == 1) SkPickColour();
                });
                card.Swatch = c; SkRender(card);
                var d = Core("Doodle"); if (d != null) Feel(d, Art.Happy, 200);
            };
            f.Show();
            f.Activate();
        }

        // ================================================================ Juniper's shelf: favourite apps, files, folders (and any app by name)
        SkRow FavRow(SkFav f)
        {
            var ff = f;
            return new SkRow { Who = "Juniper", Icon = Directory.Exists(f.Path) ? Sk.IFolder : Sk.IStar, Picture = IconOf(f.Path), Title = f.Label, Sub = f.Path.Length > 60 ? "…" + f.Path.Substring(f.Path.Length - 58) : f.Path,
                               Click = delegate { Launch(ff.Path); }, Close = delegate { skFavs.Remove(ff); SkSaveFavs(); } };
        }
        void FavRows(List<SkRow> rows, bool all)
        {
            rows.Add(new SkRow { Head = true, Title = Sk.P("JUNIPER'S SHELF", "THE SHELF") });
            foreach (var f in skFavs) rows.Add(FavRow(f));
            rows.Add(new SkRow { Who = "Juniper", Icon = Sk.IAdd, Title = "Add a file or app…", Sub = "or drop files and folders onto this box, or type 'fav add notepad'", Click = delegate { FavBrowse(false); } });
            rows.Add(new SkRow { Who = "Juniper", Icon = Sk.IFolder, Title = "Add a folder…", Click = delegate { FavBrowse(true); } });
        }
        void FavBrowse(bool folder)
        {
            if (skBox != null) skBox.Hold = true;
            try
            {
                if (folder)
                    using (var d = new FolderBrowserDialog()) { if (d.ShowDialog() == DialogResult.OK) SkAddFav(d.SelectedPath); }
                else
                    using (var d = new OpenFileDialog { Title = Sk.P("Add to Juniper's shelf", "Add to the shelf"), Multiselect = true, DereferenceLinks = false })
                    { if (d.ShowDialog() == DialogResult.OK) foreach (var fn in d.FileNames) SkAddFav(fn); }
            }
            finally { if (skBox != null) { skBox.Hold = false; skBox.Open("", "apps"); } }
        }
        public void SkAddFav(string path)
        {
            if (string.IsNullOrEmpty(path) || skFavs.Exists(f => string.Equals(f.Path, path, StringComparison.OrdinalIgnoreCase))) return;
            string label = Path.GetFileNameWithoutExtension(path.TrimEnd('\\'));
            if (label.Length == 0) label = path;
            skFavs.Add(new SkFav { Path = path, Label = label });
            SkSaveFavs();
            SkShow("Juniper", "On the shelf: " + label, null, 3, null, null, false);
        }
        void FavAddRows(List<SkRow> rows, string what)
        {
            if (File.Exists(what) || Directory.Exists(what)) { rows.Add(new SkRow { Who = "Juniper", Icon = Sk.IAdd, Primary = true, Title = "Add " + what, Click = delegate { SkAddFav(what); } }); return; }
            foreach (var a in FindApps(what, 5))
            {
                var aa = a;
                rows.Add(new SkRow { Who = "Juniper", Icon = Sk.IAdd, Primary = rows.Count == 0, Picture = IconOf(a.Value), Title = "Add " + a.Key, Sub = a.Value, Click = delegate { SkAddFav(aa.Value); } });
            }
            if (rows.Count == 0) rows.Add(new SkRow { Who = "Juniper", Icon = Sk.IAdd, Title = "No app called '" + what + "'", Sub = "try part of its name, or a full path" });
        }
        static readonly Dictionary<string, string> BuiltIn = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "calc", "calc.exe" }, { "calculator", "calc.exe" }, { "notepad", "notepad.exe" }, { "paint", "mspaint.exe" },
            { "explorer", "explorer.exe" }, { "files", "explorer.exe" }, { "file explorer", "explorer.exe" }, { "settings", "ms-settings:" },
            { "task manager", "taskmgr.exe" }, { "taskmgr", "taskmgr.exe" }, { "cmd", "cmd.exe" }, { "terminal", "wt.exe" }, { "powershell", "powershell.exe" },
            { "control panel", "control.exe" }, { "snipping tool", "ms-screenclip:" }, { "snip", "ms-screenclip:" }, { "downloads", "shell:Downloads" },
            { "documents", "shell:Personal" }, { "pictures", "shell:My Pictures" }, { "desktop", "shell:Desktop" }, { "bluetooth", "ms-settings:bluetooth" },
            { "wifi", "ms-settings:network-wifi" }, { "display", "ms-settings:display" }, { "sound", "ms-settings:sound" }, { "apps & features", "ms-settings:appsfeatures" }
        };
        List<KeyValuePair<string, string>> appCache; DateTime appCacheAt;
        List<KeyValuePair<string, string>> FindApps(string q, int max)
        {
            if (appCache == null || (DateTime.Now - appCacheAt).TotalMinutes > 30)
            {
                appCache = new List<KeyValuePair<string, string>>();
                foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), Environment.GetFolderPath(Environment.SpecialFolder.StartMenu) })
                {
                    try
                    {
                        foreach (var f in Directory.GetFiles(root, "*.lnk", SearchOption.AllDirectories))
                        {
                            string n = Path.GetFileNameWithoutExtension(f);
                            if (n.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("readme", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            if (!appCache.Exists(a => a.Key.Equals(n, StringComparison.OrdinalIgnoreCase))) appCache.Add(new KeyValuePair<string, string>(n, f));
                        }
                    }
                    catch { }
                }
                appCacheAt = DateTime.Now;
            }
            var res = new List<KeyValuePair<string, string>>();
            string ql = q.ToLowerInvariant();
            string b;
            if (BuiltIn.TryGetValue(q, out b)) res.Add(new KeyValuePair<string, string>(Cap(q), b));
            foreach (var f in skFavs) if (f.Label.ToLowerInvariant().StartsWith(ql)) res.Add(new KeyValuePair<string, string>(f.Label, f.Path));
            foreach (var a in appCache) if (a.Key.ToLowerInvariant().StartsWith(ql) && !res.Exists(x => x.Key == a.Key)) res.Add(a);
            foreach (var a in appCache)
                if (res.Count < max && !res.Exists(x => x.Key == a.Key) && Regex.IsMatch(a.Key.ToLowerInvariant(), @"\b" + Regex.Escape(ql))) res.Add(a);
            if (res.Count > max) res.RemoveRange(max, res.Count - max);
            return res;
        }
        static string Cap(string s) { return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }
        void OpenRows(List<SkRow> rows, string q, bool asked)
        {
            if (q.Length < 2) return;
            foreach (var a in FindApps(q, asked ? 6 : 4))
            {
                var aa = a;
                rows.Add(new SkRow { Who = "Juniper", Icon = Sk.IOpen, Picture = IconOf(a.Value), Primary = rows.Count == 0, Title = "Open " + a.Key, Sub = rows.Count == 0 ? "Enter" : null, Click = delegate { Launch(aa.Value); } });
            }
            if (asked && rows.Count == 0 && (File.Exists(q) || Directory.Exists(q) || Regex.IsMatch(q, @"^(https?://|www\.)", RegexOptions.IgnoreCase)))
                rows.Add(new SkRow { Who = "Juniper", Icon = Sk.IOpen, Primary = true, Title = "Open " + q, Click = delegate { Launch(q.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? "https://" + q : q); } });
        }
        readonly Dictionary<string, Bitmap> iconCache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        Bitmap IconOf(string path)
        {
            Bitmap b;
            if (string.IsNullOrEmpty(path) || path.Contains(":") && !path.Contains(":\\")) return null;
            if (iconCache.TryGetValue(path, out b)) return b;
            b = null;
            try
            {
                string full = path;
                if (!Path.IsPathRooted(full)) full = Path.Combine(Environment.SystemDirectory, full);
                if (File.Exists(full)) using (var ic = Icon.ExtractAssociatedIcon(full)) if (ic != null) b = ic.ToBitmap();
            }
            catch { }
            iconCache[path] = b;
            return b;
        }
        public void Launch(string path)
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) { SkShow("Juniper", "Couldn't open that", ex.Message, 5, null, null, false); }
        }
        static string DownloadsDir()
        {
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders"))
                {
                    var v = k == null ? null : k.GetValue("{374DE290-123F-4565-9164-39C4925E467B}") as string;
                    if (!string.IsNullOrEmpty(v)) p = Environment.ExpandEnvironmentVariables(v);
                }
            }
            catch { }
            return p;
        }

        // ================================================================ hovering a penguin: the time, on its name tag
        string SkHoverClock(Penguin p)
        {
            if (!p.Hovered || p.State == HELD) return null;
            var n = DateTime.Now;
            string extra = "";
            SkTimer next = null;
            foreach (var t in skTimers) if (t.End > n && (next == null || t.End < next.End)) next = t;
            if (p.Name == "Pebble" && next != null) extra = "  ·  " + (next.Alarm ? "alarm " + next.End.ToString("HH:mm") : Left(next.End).Substring(0, Math.Max(0, Left(next.End).Length - 3)) + " min left");
            if (p.Name == "Bubbles" && wx != null) extra = "  ·  " + Math.Round(wx.Temp) + "°";
            return n.ToString("HH:mm") + "  ·  " + n.ToString("ddd d MMM") + extra;
        }

        // ================================================================ clicking a penguin: its ring of skills
        void SkClicked(Penguin p)
        {
            if (!skRingOn) return;
            if (skRing != null) skRing.Close();
            var items = RingFor(p);
            if (items.Count == 0) return;
            skRing = new SkRing(this, p, items);
        }
        public void SkRingClosed(SkRing r) { if (skRing == r) skRing = null; }

        public class RingItem { public string Glyph, Label; public Action Act; public bool Hot; }
        static RingItem RI(string g, string l, Action a) { return new RingItem { Glyph = g, Label = l, Act = a }; }
        List<RingItem> RingFor(Penguin p)
        {
            var l = new List<RingItem>();
            switch (p.Name)
            {
                case "Pebble":
                    l.Add(RI(Sk.IClock, "5 min", delegate { SkStartTimer(300, null); }));
                    l.Add(RI(Sk.IClock, "10 min", delegate { SkStartTimer(600, null); }));
                    l.Add(RI(Sk.IClock, "25 min", delegate { SkStartTimer(1500, "Focus time"); }));
                    l.Add(RI(Sk.IBell, "Alarm…", delegate { SkOpenPage("timer"); }));
                    l.Add(RI(Sk.IMore, "Timers", delegate { SkOpenPage("timer"); }));
                    break;
                case "Puddle":
                    l.Add(RI(swRunning ? Sk.IPause : Sk.IStopwatch, swRunning ? Span(SwElapsed()) : "Stopwatch", SwToggle));
                    if (SwElapsed() > TimeSpan.Zero) l.Add(RI(Sk.IRefresh, "Reset", SwReset));
                    l.Add(RI(Sk.IMore, "More", delegate { SkOpenPage("timer"); }));
                    break;
                case "Pip":
                    l.Add(RI(Sk.IBell, "In 10 min", delegate { mRemindMin = 10; SkOpenPage("reminders"); }));
                    l.Add(RI(Sk.IBell, "In 1 hour", delegate { mRemindMin = 60; SkOpenPage("reminders"); }));
                    l.Add(RI(Sk.IMore, "Reminders", delegate { SkOpenPage("reminders"); }));
                    break;
                case "Bubbles":
                    l.Add(RI(WeatherGlyph(), WeatherShort(), delegate { SkOpenPage("weather"); }));
                    l.Add(RI(Sk.IGlobe, "Clocks", delegate { SkOpenPage("clocks"); }));
                    l.Add(RI(Sk.ICalendar, DateTime.Now.ToString("d MMM"), delegate { SkOpenPage("clocks"); }));
                    break;
                case "Wobble":
                    l.Add(RI(Sk.ICalc, "Sum…", delegate { SkOpenPage("calc"); }));
                    l.Add(RI(Sk.IOpen, "Calculator", delegate { Launch("calc.exe"); }));
                    break;
                case "Doodle":
                    l.Add(RI(Sk.IColour, "Colour", delegate { SkPickColour(); }));
                    break;
                case "Ziggy":
                {
                    var cur = SkMedia.Current();
                    l.Add(RI(Sk.IPrev, "Back", delegate { SkMediaDo(cur, "prev"); }));
                    l.Add(RI(cur != null && cur.Playing ? Sk.IPause : Sk.IPlay, cur != null && cur.Playing ? "Pause" : "Play", delegate { SkMediaDo(cur, cur != null && cur.Playing ? "pause" : "play"); }));
                    l.Add(RI(Sk.INext, "Next", delegate { SkMediaDo(cur, "next"); }));
                    l.Add(RI(Sk.IMinus, "Quieter", delegate { AudioMeter.SetVolume(AudioMeter.GetVolume() - 0.08f); }));
                    l.Add(RI(Sk.IAdd, "Louder", delegate { AudioMeter.SetVolume(AudioMeter.GetVolume() + 0.08f); }));
                    l.Add(RI(Sk.IMore, "Playing", delegate { SkOpenPage("music"); }));
                    break;
                }
                case "Mochi":
                    l.Add(RI(Sk.IShuffle, "Coin", delegate { SkCoin(); }));
                    l.Add(RI("⚅", "Dice", delegate { SkRoll(1, 6); }));
                    break;
                case "Pearl":
                    l.Add(RI(Sk.IShuffle, "Pick for me", delegate { SkOpenPage("fun"); }));
                    break;
                case "Waddles":
                    l.Add(RI(Sk.ILock, "Lock", delegate { SkLock(); }));
                    l.Add(RI(Sk.IPower, "Sleep", delegate { SkSleep(); }));
                    l.Add(RI(AudioMeter.GetMute() ? Sk.IVol : Sk.IMute, AudioMeter.GetMute() ? "Unmute" : "Mute", delegate { SkMute(); }));
                    l.Add(RI(Sk.IMoon, QuietOn ? "Wake up" : "Quiet", delegate { SkQuiet(QuietOn ? 0 : 3600); }));
                    l.Add(RI(Sk.IBin, "Bin", delegate { SkOpenPage("clean up"); }));
                    break;
                case "Juniper":
                    for (int i = 0; i < skFavs.Count && i < 5; i++) { var f = skFavs[i]; l.Add(RI(Directory.Exists(f.Path) ? Sk.IFolder : Sk.IStar, f.Label.Length > 10 ? f.Label.Substring(0, 9) + "…" : f.Label, delegate { Launch(f.Path); })); }
                    l.Add(RI(Sk.IApps, skFavs.Count == 0 ? "Add apps" : "Shelf", delegate { SkOpenPage("apps"); }));
                    break;
            }
            Stage2Ring(p, l);
            l.Add(RI(Sk.IMore, "Menu", delegate { SkOpenPage("home"); }));
            return l;
        }
    }

    // ---------------------------------------------------------------- the little round button (drag it anywhere; click: the command box)
    class SkButton : SkLayer
    {
        readonly PenguinApp app;
        bool down, dragged; Point downAt, startPos; bool hover;
        public const int Size0 = 38;
        public int Extra;                  // the badge's width, left of the round button
        public SkButton(PenguinApp a)
        {
            app = a;
            MouseDown += delegate (object s, MouseEventArgs e) { if (e.Button != MouseButtons.Left) return; down = true; dragged = false; downAt = System.Windows.Forms.Cursor.Position; startPos = new Point(X, Y); Capture = true; };
            MouseMove += delegate (object s, MouseEventArgs e)
            {
                if (!hover) { hover = true; Refresh2(); }
                if (!down) return;
                var c = System.Windows.Forms.Cursor.Position;
                if (!dragged && Math.Abs(c.X - downAt.X) + Math.Abs(c.Y - downAt.Y) > 4) dragged = true;
                if (dragged) { MoveTo(startPos.X + c.X - downAt.X, startPos.Y + c.Y - downAt.Y); app.SkFollowButton(); }
            };
            MouseUp += delegate (object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right) { app.SkSettingsFromButton(); return; }
                if (!down) return;
                down = false; Capture = false;
                if (dragged) { Keep(); app.SkSaveButtonPos(X + Extra, Y); app.SkFollowButton(); Refresh2(true); }
                else app.SkToggleBox();
            };
            MouseLeave += delegate { hover = false; Refresh2(); };
        }
        int Px { get { return (int)Math.Round(Size0 * Math.Max(1f, Zoom.Z * 0.85f)); } }
        public void Place()
        {
            Refresh2(true);
            var saved = app.SkButtonPos();
            var wa = Screen.PrimaryScreen.WorkingArea;
            if (saved != null) MoveTo(saved.Value.X - Extra, saved.Value.Y);
            else MoveTo(wa.Right - W - 14, wa.Bottom - H - 14);
            Keep();
        }
        void Keep()
        {   // stay on a screen (the edge tab sticks to the nearer side)
            var wa = Screen.FromPoint(new Point(X + W / 2, Y + H / 2)).WorkingArea;
            if (app.SkButtonStyle == 3) { MoveTo(LeftSide ? wa.Left : wa.Right - W, Math.Max(wa.Top, Math.Min(wa.Bottom - H, Y))); return; }
            MoveTo(Math.Max(wa.Left, Math.Min(wa.Right - W, X)), Math.Max(wa.Top, Math.Min(wa.Bottom - H, Y)));
        }
        public void Refresh2(bool force = false)
        {
            string badge = app.SkBadgeText();
            bool quiet = app.SkIsQuiet();
            int style = app.SkButtonStyle;
            var cur = System.Windows.Forms.Cursor.Position;
            bool near = X > -30000 && new Rectangle(X - 70, Y - 70, W + 140, H + 140).Contains(cur);
            string pill = style == 2 ? (badge != null ? "\u23F1 " + badge : DateTime.Now.ToString("HH:mm") + (app.WeatherShort() != "Weather" ? "  \u00b7  " + app.WeatherShort() : "")) : "";
            string key = style + "|" + badge + "|" + hover + "|" + quiet + "|" + (style == 1 && near) + "|" + pill + "|" + (style == 3 && LeftSide) + "|" + Sk.Gold.ToArgb();
            if (!force && key == lastKey) return;
            lastKey = key;
            Bitmap b;
            int extra = 0;
            if (style == 2) b = DrawPill(pill, badge != null, quiet);
            else if (style == 3) b = DrawEdge(badge != null, quiet);
            else b = DrawCircle(badge, quiet, style == 1 && !hover && !near && !down, out extra);
            using (b)
            {
                int oldW = W, oldX = X;
                SetImage(b);
                Extra = extra;
                if (style == 3) { if (oldX > -30000) Keep(); }                             // stays stuck to its edge
                else if (oldW > 1 && oldW != W && oldX > -30000) MoveTo(oldX + oldW - W, Y);     // keep the right end where it was
            }
        }
        string lastKey = "~";
        bool LeftSide { get { var wa = Screen.FromPoint(new Point(X + W / 2, Y + H / 2)).WorkingArea; return X + W / 2 < wa.Left + wa.Width / 2; } }
        public bool OnLeft { get { return LeftSide; } }
        Bitmap DrawCircle(string badge, bool quiet, bool faint, out int extra)
        {
            int s = Px;
            extra = 0;
            SizeF bs = SizeF.Empty;
            if (badge != null) using (var tmp = new Bitmap(1, 1)) using (var mg = Graphics.FromImage(tmp)) { bs = mg.MeasureString(badge, Sk.SmallB); extra = (int)bs.Width + 14; }
            var b = new Bitmap(s + extra + 2, s + 2, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(b))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                if (badge != null)
                {   // the next timer, in a pill to the button's left
                    using (var path = Sk.Round(new RectangleF(1, s * 0.22f, s * 0.5f + extra, s * 0.56f), s * 0.28f))
                    using (var f = new SolidBrush(Color.FromArgb(235, Sk.Card))) g.FillPath(f, path);
                    using (var t = new SolidBrush(Sk.Gold)) g.DrawString(badge, Sk.SmallB, t, 8, s / 2f - bs.Height / 2);
                }
                var r = new RectangleF(extra + 1, 1, s - 2, s - 2);
                using (var f = new SolidBrush(Color.FromArgb(hover ? 250 : 225, hover ? Sk.CardHi : Sk.Bg))) g.FillEllipse(f, r);
                using (var e = new Pen(Color.FromArgb(hover ? 255 : 190, quiet ? Sk.Ice : Sk.Gold), 1.6f)) g.DrawEllipse(e, r);
                var face = Sk.Face(quiet ? "Pebble" : "Waddles");
                if (face != null) g.DrawImage(face, new RectangleF(extra + s * 0.16f, s * 0.14f, s * 0.68f, s * 0.68f));
                if (quiet) Sk.Glyph(g, Sk.IMoon, s * 0.22f, Sk.Ice, new RectangleF(extra + s * 0.55f, 0, s * 0.45f, s * 0.45f));
            }
            if (!faint || badge != null) return b;
            // faded: barely there until the mouse comes near
            var f2 = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(f2))
            using (var ia = new ImageAttributes())
            {
                ia.SetColorMatrix(new ColorMatrix { Matrix33 = 0.22f });
                g.Clear(Color.Transparent);
                g.DrawImage(b, new Rectangle(0, 0, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, ia);
            }
            b.Dispose();
            return f2;
        }
        Bitmap DrawPill(string text, bool timer, bool quiet)
        {   // a little bar: the time and the weather, or the running timer
            int h = (int)Math.Round(Px * 0.74f);
            float tw;
            using (var tmp = new Bitmap(1, 1)) using (var mg = Graphics.FromImage(tmp)) tw = SkText.Width(mg, text, Sk.SmallB);
            int w = (int)tw + 26 + (quiet ? 16 : 0);
            var b = new Bitmap(w + 2, h + 2, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(b))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                var r = new RectangleF(1, 1, w - 1, h - 1);
                using (var p = Sk.Round(r, h / 2f))
                {
                    using (var f = new SolidBrush(Color.FromArgb(hover ? 250 : 230, hover ? Sk.CardHi : Sk.Bg))) g.FillPath(f, p);
                    using (var e = new Pen(Color.FromArgb(hover ? 255 : 190, quiet ? Sk.Ice : Sk.Gold), 1.4f)) g.DrawPath(e, p);
                }
                float x = 13;
                if (quiet) { Sk.Glyph(g, Sk.IMoon, 9, Sk.Ice, new RectangleF(x - 2, 1, 16, h)); x += 16; }
                SkText.Draw(g, text, Sk.SmallB, timer ? Sk.Gold : Sk.Ink, new RectangleF(x, 1, w - x, h));
            }
            return b;
        }
        Bitmap DrawEdge(bool timer, bool quiet)
        {   // a slim handle stuck to the side of the screen; wider when the mouse is on it
            int h = (int)Math.Round(Px * 1.5f), w = hover || down ? 14 : 7;
            var b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(b))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var c = quiet ? Sk.Ice : Sk.Gold;
                using (var p = Sk.Round(new RectangleF(0.5f, 0.5f, w - 1, h - 1), (w - 1) / 2f))
                using (var f = new SolidBrush(Color.FromArgb(hover || timer ? 240 : 150, c))) g.FillPath(f, p);
                if (timer)
                    using (var d = new SolidBrush(Sk.Bg)) g.FillEllipse(d, w / 2f - 2, h / 2f - 2, 4, 4);   // a dot: a timer is running
            }
            return b;
        }
    }

    // ---------------------------------------------------------------- the command box
    // Text drawn centred on a line (so it lines up with the icons beside it)
    static class SkText
    {
        static readonly StringFormat left = Make(StringAlignment.Near), centre = Make(StringAlignment.Center), right = Make(StringAlignment.Far);
        static StringFormat Make(StringAlignment a)
        {
            var f = new StringFormat(StringFormat.GenericTypographic) { Alignment = a, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
            f.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
            return f;
        }
        public static void Draw(Graphics g, string s, Font f, Color c, RectangleF r, int align = 0)
        {
            if (string.IsNullOrEmpty(s)) return;
            using (var b = new SolidBrush(c)) g.DrawString(s, f, b, r, align == 0 ? left : align == 1 ? centre : right);
        }
        public static float Width(Graphics g, string s, Font f) { return string.IsNullOrEmpty(s) ? 0 : g.MeasureString(s, f, 2000, left).Width; }
    }

    class SkBox : Form
    {
        readonly PenguinApp app;
        readonly TextBox input = new TextBox();
        readonly SkRowsPanel list;
        readonly Timer tick = new Timer();
        readonly List<KeyValuePair<RectangleF, string>> chips = new List<KeyValuePair<RectangleF, string>>();
        int hoverChip = -1;
        public bool Hold;                 // a dialog is open on top: don't close when we lose focus
        public string Page = "home";      // the page picked from the bar (when nothing's typed)
        public bool BarFocus = true;      // the arrow keys are on the page bar (else on the rows)
        public const int Wd = 500, Pad = 16, HeadH = 62, SearchH = 40, ChipH = 26, ChipGap = 5, ChipRowGap = 6;
        // every page can be reached by clicking: (icon, label, page)
        public static readonly string[][] Pages = {
            new[] { "\uE80F", "Home", "home" }, new[] { "\uE70B", "Notes", "notes" }, new[] { Sk.IClock, "Time", "time" },
            new[] { Sk.ICalc, "Calc", "calc" }, new[] { "\uE753", "Weather", "weather" }, new[] { Sk.ICalendar, "Calendar", "calendar" },
            new[] { "\uE8D6", "Music", "music" }, new[] { Sk.IShuffle, "Fun", "fun" }, new[] { Sk.IApps, "Apps", "apps" }, new[] { Sk.IGlobe, "Web", "web" },
            new[] { Sk.ICamera, "Screen", "screen" }, new[] { Sk.IPower, "PC", "pc" }, new[] { "\uE9D9", "Performance", "performance" },
            new[] { "\uE713", "Settings", "settings" } };

        public SkBox(PenguinApp a)
        {
            app = a;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;
            BackColor = Sk.Bg;
            DoubleBuffered = true;
            AllowDrop = true;
            Width = Wd;
            Font = Sk.Body;

            input.BorderStyle = BorderStyle.None;
            input.BackColor = Sk.Card;
            input.ForeColor = Sk.Ink;
            input.Font = Sk.Big;
            input.Width = Wd - Pad * 2 - 50;
            input.Location = new Point(Pad + 38, HeadH + (SearchH - input.Height) / 2 + 1);
            input.TextChanged += delegate { BarFocus = input.Text.Length == 0; Rebuild(); };
            Controls.Add(input);

            list = new SkRowsPanel(this);
            list.Location = new Point(0, 140);
            list.Width = Wd;
            Controls.Add(list);

            KeyDown += OnKey;
            KeyPress += delegate (object s, KeyPressEventArgs e)
            {   // no search bar: typing on the calculator page goes to its keys
                if (SearchOn || Page != "calc" || input.Text.Length > 0) return;
                string k = null; char c = e.KeyChar;
                if (char.IsDigit(c) || c == '.' || c == '(' || c == ')' || c == '%' || c == '^' || c == '+') k = c.ToString();
                else if (c == '-') k = "−"; else if (c == '*' || c == 'x') k = "×"; else if (c == '/') k = "÷"; else if (c == '\b') k = "⌫"; else if (c == '=') k = "=";
                if (k != null) { e.Handled = true; app.SkCalcKey(k); Rebuild(true); }
            };
            Deactivate += delegate { if (!Hold && Visible) Hide(); };
            DragEnter += delegate (object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Link; };
            DragDrop += delegate (object s, DragEventArgs e)
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && app.SkDropEats(Page)) { app.SkEatDrop(files); return; }     // on Clean up: Mochi eats them (no penguin needed)
                if (files != null) foreach (var f in files) app.SkAddFav(f);
                Open("", "apps");
            };
            MouseDown += delegate (object s, MouseEventArgs e)
            {   // press a tab and drag it to move it in the bar
                int h = ChipAt(e.Location);
                chipDown = e.Button == MouseButtons.Left && h > 0 ? h : -1; chipDrag = false; chipDownPt = e.Location;
            };
            MouseMove += delegate (object s, MouseEventArgs e)
            {
                if (chipDown >= 0 && (e.Button & MouseButtons.Left) != 0)
                {
                    if (!chipDrag && Math.Abs(e.X - chipDownPt.X) + Math.Abs(e.Y - chipDownPt.Y) > 6) { chipDrag = true; Capture = true; }
                    if (chipDrag) { chipAt = e.Location; chipTarget = ChipSlot(e.Location); Invalidate(); return; }
                }
                int h = ChipAt(e.Location); if (h != hoverChip) { hoverChip = h; Invalidate(); }
            };
            MouseLeave += delegate { if (hoverChip != -1) { hoverChip = -1; Invalidate(); } };
            MouseUp += delegate (object s, MouseEventArgs e)
            {
                if (chipDrag)
                {
                    string id = chips[chipDown].Value; int to = chipTarget;
                    chipDrag = false; chipDown = -1; Capture = false;
                    app.SkMovePageTo(id, to); Invalidate(); return;
                }
                chipDown = -1;
                if (Dim) { app.SkCloseOver(); return; }
                int h = ChipAt(e.Location);
                if (h >= 0) { string pg = chips[h].Value; Go(pg == Page && input.Text.Length == 0 && pg != "home" ? "home" : pg); }
                else if (new Rectangle(Wd - 220, 0, 220, HeadH).Contains(e.Location)) Go("weather");
                else if (new Rectangle(0, 0, 220, HeadH).Contains(e.Location)) Go("clocks");
            };
            tick.Interval = 500;
            tick.Tick += delegate
            {
                if (!Visible) return;
                list.Live();
                Invalidate(new Rectangle(0, 0, Wd, HeadH));
                string cur = input.Text.Trim().Length > 0 ? input.Text.Trim() : Page;
                if (DateTime.Now.Second % 3 == 0 && (cur == "home" || cur == "music" || cur == "performance")) Rebuild(true);
            };
            tick.Start();
        }
        protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80 /*TOOLWINDOW*/; return cp; } }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {   // the arrow keys never reach KeyDown when a text box has focus; take them here
            Keys k = keyData & Keys.KeyCode;
            if ((keyData & Keys.Alt) != 0 && (keyData & Keys.Control) == 0 && (k == Keys.Up || k == Keys.Down) && !BarFocus)
            { if (list.MoveSel(k == Keys.Up ? -1 : 1)) return true; }
            if ((keyData & (Keys.Control | Keys.Alt)) == 0 && (k == Keys.Up || k == Keys.Down || k == Keys.Left || k == Keys.Right || k == Keys.Tab))
            {
                bool caret = input.Focused && input.Text.Length > 0 && (k == Keys.Left || k == Keys.Right);
                if (!caret) { OnKey(this, new KeyEventArgs(keyData)); return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        void OnKey(object s, KeyEventArgs e)
        {
            bool shift = e.Shift;
            switch (e.KeyCode)
            {
                case Keys.Escape:
                    e.Handled = true; e.SuppressKeyPress = true;
                    if (app.SkCloseOver()) break;
                    if (input.Text.Length > 0) input.Text = "";
                    else if (!BarFocus) { BarFocus = true; list.Invalidate(); Invalidate(); }
                    else if (Page != "home") Go("home");
                    else Hide();
                    break;
                case Keys.Enter:
                    e.Handled = true; e.SuppressKeyPress = true;
                    if (BarFocus && input.Text.Length == 0) { if (list.Enter()) { BarFocus = false; Invalidate(); } }
                    else list.Activate();
                    break;
                case Keys.Tab:
                    e.Handled = true; Step(shift ? -1 : 1); break;
                case Keys.Left: case Keys.Right:
                    e.Handled = true;
                    int d = e.KeyCode == Keys.Left ? -1 : 1;
                    if (BarFocus) Step(d); else list.Sideways(d);
                    break;
                case Keys.Down:
                    e.Handled = true;
                    if (BarFocus) { if (list.Enter()) { BarFocus = false; Invalidate(); } }
                    else list.UpDown(1);
                    break;
                case Keys.Up:
                    e.Handled = true;
                    if (!BarFocus && !list.UpDown(-1)) { BarFocus = true; list.Invalidate(); Invalidate(); }
                    break;
                case Keys.Delete:
                    if (!BarFocus && (!SearchOn || input.Text.Length == 0)) { e.Handled = true; list.DeleteSel(); }
                    break;
            }
        }
        void Step(int d)
        {
            var bar = app.SkBar();
            int i = bar.FindIndex(p => p[2] == Page);
            i = ((i < 0 ? 0 : i) + d + bar.Count) % bar.Count;
            Go(bar[i][2]);
            BarFocus = true;
        }

        bool SearchOn { get { return app.SkSearchBar; } }
        int ChipsTop { get { return HeadH + (SearchOn ? SearchH + 10 : 2); } }
        int ChipAt(Point pt) { for (int i = 0; i < chips.Count; i++) if (chips[i].Key.Contains(pt)) return i; return -1; }
        int chipDown = -1, chipTarget = -1; bool chipDrag; Point chipDownPt, chipAt;
        int ChipSlot(Point pt)
        {   // where a dragged tab would go: before the nearest tab, or after it (Home stays first)
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < chips.Count; i++)
            {
                var r = chips[i].Key;
                float dx = pt.X - (r.X + r.Width / 2), dy = (pt.Y - (r.Y + r.Height / 2)) * 3;
                float d = dx * dx + dy * dy;
                if (d < bd) { bd = d; best = i; }
            }
            if (best < 0) return chips.Count;
            var b = chips[best].Key;
            int slot = pt.X > b.X + b.Width / 2 ? best + 1 : best;
            return Math.Max(1, slot);
        }
        public bool Dim;
        public void SetDim(bool d) { if (d == Dim) return; Dim = d; Invalidate(); list.Invalidate(); }
        public bool Typed { get { return input.Text.Trim().Length > 0; } }
        public string Showing { get { return input.Text.Trim().Length > 0 ? input.Text : Page; } }

        public void Go(string page)
        {
            app.SkPickSub(page);
            Page = PenguinApp.SkCanon(page);
            BarFocus = true;
            if (input.Text.Length > 0) input.Text = "";      // (rebuilds)
            Rebuild();
            if (SearchOn) input.Focus();
        }
        public void Open(string text, string page = null)
        {
            if (page != null) { app.SkPickSub(page); Page = PenguinApp.SkCanon(page); }
            else if (text.Length == 0) Page = app.SkStartPage(Page);
            input.Visible = SearchOn;
            input.Text = SearchOn ? text : "";
            input.SelectionStart = input.Text.Length;
            if (!SearchOn && text.Trim().Length > 0) Page = PenguinApp.SkCanon(text.Trim());     // no bar: show it as a page
            BarFocus = input.Text.Length == 0;
            Rebuild();
            Place();
            if (!Visible) Show();
            Activate();
            SkNative.SetForegroundWindow(Handle);
            if (SearchOn) input.Focus(); else list.Focus();
        }
        public void Follow() { Place(); }
        void Place()
        {
            var b = app.SkButtonRect;
            Rectangle wa;
            int x, y;
            if (b.Width > 0 && app.SkButtonStyle == 3)
            {   // beside the edge tab, level with it
                wa = Screen.FromPoint(new Point(b.X + b.Width / 2, b.Y + b.Height / 2)).WorkingArea;
                x = app.SkButtonOnLeft ? b.Right + 10 : b.Left - 10 - Width;
                y = b.Top + b.Height / 2 - Height / 2;
            }
            else if (b.Width > 0)
            {
                wa = Screen.FromPoint(new Point(b.X + b.Width / 2, b.Y + b.Height / 2)).WorkingArea;
                x = b.Right - Width; y = b.Top - 10 - Height;
                if (y < wa.Top) y = b.Bottom + 10;
                if (x < wa.Left) x = b.Left;
            }
            else
            {
                wa = Screen.PrimaryScreen.WorkingArea;
                x = wa.Right - Width - 16; y = wa.Bottom - Height - 16;
            }
            x = Math.Max(wa.Left + 4, Math.Min(wa.Right - Width - 4, x));
            y = Math.Max(wa.Top + 4, Math.Min(wa.Bottom - Height - 4, y));
            Location = new Point(x, y);
        }
        public void Rebuild() { Rebuild(false); }
        public void Rebuild(bool keepScroll)
        {
            input.Visible = SearchOn;
            var rows = app.SkRows(Showing);
            int top = ChipsTop + ChipsHeight() + 12;
            list.Top = top;
            list.SetRows(rows, keepScroll);
            // one height for every page: the rows scroll inside it
            var wa = Screen.FromPoint(Visible ? Location : Cursor.Position).WorkingArea;
            int h = Math.Max(360, Math.Min(app.SkMenuH, wa.Height - 40));
            list.Height = Math.Max(40, h - top - 10);
            list.FitKeys();
            list.Clamp();
            if (Height != h) { Height = h; Region = RoundRegion(Wd, h); if (Visible) Place(); }
            Invalidate();
        }
        static float ChipW(Graphics g, string label) { return 8 + 14 + 5 + SkText.Width(g, label, Sk.Small) + 10; }
        int ChipsHeight()
        {
            float x = Pad; int rows = 1;
            using (var g = CreateGraphics())
                foreach (var c in app.SkBar())
                {
                    float w = ChipW(g, c[1]);
                    if (x + w > Wd - Pad) { x = Pad; rows++; }
                    x += w + ChipGap;
                }
            return rows * ChipH + (rows - 1) * ChipRowGap;
        }
        static Region RoundRegion(int w, int h) { using (var p = Sk.Round(new RectangleF(0, 0, w, h), 16)) return new Region(p); }
        public void Done() { Hide(); }
        public void CloseOver() { app.SkCloseOver(); }
        public void Used(SkRow r) { if (!Typed) app.SkUsed(r.From ?? Page, r); }
        public void Pin(SkRow r)
        {   // right-click a row: put it on Home (or take it off)
            if (Typed) return;
            string page = r.From ?? Page;
            if (!app.SkPinnable(page, r)) return;
            bool on = app.SkIsPinned(page, r);
            var m = new ContextMenuStrip { ShowImageMargin = false, BackColor = Sk.Card, ForeColor = Sk.Ink, Font = Sk.Body };
            m.Items.Add(on ? "Remove from Home" : "Add to Home", null, delegate { app.SkPin(page, r); Rebuild(true); });
            Hold = true;
            m.Closed += delegate { Hold = false; BeginInvoke(new Action(delegate { if (Visible) Activate(); m.Dispose(); })); };
            m.Show(System.Windows.Forms.Cursor.Position);
        }
        public void Enter() { list.Activate(); }

        // A line of text, asked for in a little box (for when there's no search bar, or a page needs words)
        public string Ask(string title, string hint, string initial, int lines = 1)
        {
            Hold = true;
            try { return SkPrompt.Ask(this, title, hint, initial, lines); }
            finally { Hold = false; Activate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using (var edge = new Pen(Sk.Line, 1.5f)) using (var p = Sk.Round(new RectangleF(0.75f, 0.75f, Width - 1.5f, Height - 1.5f), 16)) g.DrawPath(edge, p);
            // the time and date on the left, the weather on the right
            var now = DateTime.Now;
            SkText.Draw(g, now.ToString("HH:mm"), Sk.Clock, Sk.Ink, new RectangleF(Pad - 2, 8, 160, 30));
            SkText.Draw(g, now.ToString("dddd d MMMM") + "  ·  " + AmLich.Short(now), Sk.Small, Sk.Dim, new RectangleF(Pad, 38, 230, 16));
            string wx = app.WeatherHeader();
            if (wx != null)
            {
                var gl = new RectangleF(Wd - Pad - 34, 11, 34, 40);
                Sk.Glyph(g, app.WeatherGlyph(), 17, Sk.Gold, gl);
                SkText.Draw(g, wx, Sk.Bold, Sk.Ink, new RectangleF(Wd - 260, 12, 260 - Pad - 40, 20), 2);
                SkText.Draw(g, app.WeatherCity(), Sk.Small, Sk.Dim, new RectangleF(Wd - 260, 34, 260 - Pad - 40, 16), 2);
            }
            // the search bar (optional)
            if (SearchOn)
            {
                var ib = new RectangleF(Pad, HeadH, Wd - Pad * 2, SearchH);
                using (var p = Sk.Round(ib, 10)) using (var f = new SolidBrush(Sk.Card)) g.FillPath(f, p);
                using (var p = Sk.Round(ib, 10)) using (var e2 = new Pen(input.Focused && !BarFocus ? Color.FromArgb(170, Sk.Gold) : Sk.Line, 1.2f)) g.DrawPath(e2, p);
                Sk.Glyph(g, Sk.ISearch, 11, Sk.Dim, new RectangleF(Pad + 8, HeadH, 24, SearchH));
                if (input.Text.Length == 0)
                    SkText.Draw(g, "type a command, or use the arrow keys", Sk.Body, Color.FromArgb(130, Sk.Dim), new RectangleF(input.Left, HeadH, input.Width, SearchH));
            }
            // the pages
            chips.Clear();
            bool typed = input.Text.Trim().Length > 0;
            float x = Pad, y = ChipsTop;
            var bar = app.SkBar();
            for (int i = 0; i < bar.Count; i++)
            {
                var c = bar[i];
                float w = ChipW(g, c[1]);
                if (x + w > Wd - Pad) { x = Pad; y += ChipH + ChipRowGap; }
                var r = new RectangleF(x, y, w, ChipH);
                chips.Add(new KeyValuePair<RectangleF, string>(r, c[2]));
                bool on = !typed && Page == c[2];
                using (var p = Sk.Round(r, ChipH / 2f)) using (var f = new SolidBrush(on ? Sk.Gold : hoverChip == i ? Sk.CardHi : Sk.Card)) g.FillPath(f, p);
                if (on && BarFocus) using (var p = Sk.Round(new RectangleF(r.X - 2.5f, r.Y - 2.5f, r.Width + 5, r.Height + 5), ChipH / 2f + 2.5f)) using (var pen = new Pen(Color.FromArgb(200, Sk.Ink), 1.5f)) g.DrawPath(pen, p);
                Sk.Glyph(g, c[0], 9, on ? Sk.Bg : Sk.Gold, new RectangleF(r.X + 8, r.Y, 14, ChipH));
                SkText.Draw(g, c[1], on ? Sk.SmallB : Sk.Small, on ? Sk.Bg : Sk.Ink, new RectangleF(r.X + 8 + 14 + 5, r.Y, w - 27, ChipH));
                if (chipDrag && i == chipDown) using (var p = Sk.Round(r, ChipH / 2f)) using (var f = new SolidBrush(Color.FromArgb(170, Sk.Bg))) g.FillPath(f, p);
                x += w + ChipGap;
            }
            if (chipDrag && chipDown >= 0 && chipDown < chips.Count)
            {   // where it will land, and the tab under the mouse
                RectangleF at = chipTarget < chips.Count ? chips[chipTarget].Key : chips[chips.Count - 1].Key;
                float lx = chipTarget < chips.Count ? at.X - ChipGap / 2f - 1 : at.Right + ChipGap / 2f - 1;
                using (var p = new Pen(Sk.Gold, 2.5f)) g.DrawLine(p, lx, at.Y - 2, lx, at.Bottom + 2);
                var c = bar.Find(q => q[2] == chips[chipDown].Value);
                float w = chips[chipDown].Key.Width;
                var fr = new RectangleF(chipAt.X - w / 2, chipAt.Y - ChipH / 2f, w, ChipH);
                using (var p = Sk.Round(fr, ChipH / 2f)) { using (var f = new SolidBrush(Sk.CardHi)) g.FillPath(f, p); using (var e2 = new Pen(Sk.Gold, 1.5f)) g.DrawPath(e2, p); }
                if (c != null) { Sk.Glyph(g, c[0], 9, Sk.Gold, new RectangleF(fr.X + 8, fr.Y, 14, ChipH)); SkText.Draw(g, c[1], Sk.Small, Sk.Ink, new RectangleF(fr.X + 27, fr.Y, w - 27, ChipH)); }
            }
            // a hairline between the bar and the rows
            using (var pen = new Pen(Sk.Line)) g.DrawLine(pen, Pad, list.Top - 7, Wd - Pad, list.Top - 7);
            if (Dim) using (var f = new SolidBrush(Color.FromArgb(150, 10, 12, 18))) using (var p = Sk.Round(new RectangleF(0, 0, Width, Height), 16)) g.FillPath(f, p);
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); if (SearchOn) input.Focus(); }
    }

    // A small "type it here" box
    static class SkPrompt
    {
        public static string Ask(Form owner, string title, string hint, string initial, int lines = 1)
        {
            using (var f = new Form())
            {
                f.FormBorderStyle = FormBorderStyle.None; f.StartPosition = FormStartPosition.Manual; f.ShowInTaskbar = false; f.TopMost = true;
                f.BackColor = Sk.Card; f.Width = owner.Width - 40; f.Height = lines > 1 ? 96 + lines * 22 : 118; f.KeyPreview = true;
                f.Location = new Point(owner.Left + 20, owner.Top + 60);
                var t = new Label { Text = title, ForeColor = Sk.Gold, Font = Sk.Bold, AutoSize = false, Location = new Point(14, 10), Size = new Size(f.Width - 28, 20), BackColor = Sk.Card };
                var h = new Label { Text = hint ?? "", ForeColor = Sk.Dim, Font = Sk.Small, AutoSize = false, Location = new Point(14, 30), Size = new Size(f.Width - 28, 16), BackColor = Sk.Card };
                var box = new TextBox { Text = (initial ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n"), BorderStyle = BorderStyle.FixedSingle, BackColor = Sk.Bg, ForeColor = Sk.Ink, Font = lines > 1 ? Sk.Body : Sk.Big, Location = new Point(14, 50), Width = f.Width - 28 };
                if (lines > 1) { box.Multiline = true; box.AcceptsReturn = true; box.ScrollBars = ScrollBars.Vertical; box.Height = lines * 22; }
                int by = box.Bottom + 10;
                var ok = new Button { Text = "OK", FlatStyle = FlatStyle.Flat, BackColor = Sk.Gold, ForeColor = Sk.Bg, Font = Sk.SmallB, Size = new Size(70, 26), Location = new Point(f.Width - 14 - 70, by), DialogResult = DialogResult.OK };
                var no = new Button { Text = "Cancel", FlatStyle = FlatStyle.Flat, BackColor = Sk.CardHi, ForeColor = Sk.Ink, Font = Sk.SmallB, Size = new Size(70, 26), Location = new Point(f.Width - 14 - 146, by), DialogResult = DialogResult.Cancel };
                ok.FlatAppearance.BorderSize = 0; no.FlatAppearance.BorderSize = 0;
                f.Controls.AddRange(new Control[] { t, h, box, ok, no });
                if (lines == 1) f.AcceptButton = ok; f.CancelButton = no;
                if (lines > 1) box.KeyDown += delegate (object s, KeyEventArgs e) { if (e.Control && e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; f.DialogResult = DialogResult.OK; } };
                f.Paint += delegate (object s, PaintEventArgs e) { using (var p = new Pen(Sk.Gold, 1.5f)) e.Graphics.DrawRectangle(p, 0, 0, f.Width - 1, f.Height - 1); };
                f.Shown += delegate { box.Focus(); if (lines == 1) box.SelectAll(); else box.SelectionStart = box.Text.Length; };
                var r = f.ShowDialog(owner);
                string v = lines > 1 ? box.Text.Replace("\r\n", "\n").Trim() : box.Text.Trim();
                return r == DialogResult.OK && v.Length > 0 ? v : null;
            }
        }
    }


    // The rows under the page bar
    class SkRowsPanel : Panel
    {
        readonly SkBox box;
        List<SkRow> rows = new List<SkRow>();
        int hover = -1, hoverBtn = -1, sel = -1, selBtn = -1, scroll;
        const int RowH = 46, HeadH = 32, CellsH = 72, Side = 10, Av = 30, BtnH = 30, BtnGap = 6;
        public SkRowsPanel(SkBox b)
        {
            box = b;
            DoubleBuffered = true;
            BackColor = Sk.Bg;
            SetStyle(ControlStyles.Selectable, true);
            MouseDown += delegate (object s, MouseEventArgs e)
            {   // a row of a group can be dragged to a new place
                int h, hb; Hit(e.Location, out h, out hb);
                dragRow = e.Button == MouseButtons.Left && h >= 0 && rows[h].Group != null && rows[h].OnMove != null && hb == -1 ? h : -1;
                dragging = false; dragDown = e.Location;
            };
            MouseMove += delegate (object s, MouseEventArgs e)
            {
                if (dragRow >= 0 && (e.Button & MouseButtons.Left) != 0)
                {
                    if (!dragging && Math.Abs(e.Y - dragDown.Y) > 6) { dragging = true; Capture = true; }
                    if (dragging)
                    {
                        dragY = e.Y;
                        if (e.Y < 24) Scroll(scroll - 12); else if (e.Y > Height - 24) Scroll(scroll + 12);
                        dragSlot = DragSlot(e.Y); Invalidate(); return;
                    }
                }
                int h, hb; Hit(e.Location, out h, out hb); if (h != hover || hb != hoverBtn) { hover = h; hoverBtn = hb; Invalidate(); }
            };
            MouseLeave += delegate { hover = -1; hoverBtn = -1; Invalidate(); };
            MouseUp += delegate (object s, MouseEventArgs e)
            {
                if (dragging)
                {
                    var gi = GroupRows(rows[dragRow].Group);
                    int from = gi.IndexOf(dragRow), to = dragSlot > from ? dragSlot - 1 : dragSlot;
                    var mv = rows[dragRow].OnMove;
                    dragging = false; dragRow = -1; Capture = false;
                    if (to != from && to >= 0) { try { mv(from, to); } catch { } box.Rebuild(true); }
                    Invalidate(); return;
                }
                dragRow = -1;
                if (box.Dim) { box.CloseOver(); return; }      // a click on the dimmed menu closes the result
                int h, hb; Hit(e.Location, out h, out hb);
                if (h < 0) return;
                if (e.Button == MouseButtons.Right) { box.Pin(rows[h]); return; }
                if (e.Button != MouseButtons.Left) return;
                sel = h; selBtn = hb == 99 ? -1 : hb; box.BarFocus = false; box.Invalidate();
                Run(rows[h], hb);
            };
            MouseWheel += delegate (object s, MouseEventArgs e) { Scroll(scroll - e.Delta / 3); };
        }
        int dragRow = -1, dragY, dragSlot; bool dragging; Point dragDown;
        List<int> GroupRows(string grp) { var l = new List<int>(); for (int i = 0; i < rows.Count; i++) if (rows[i].Group == grp) l.Add(i); return l; }
        int DragSlot(int y)
        {   // how many of the group's rows sit above the mouse
            var gi = GroupRows(rows[dragRow].Group); int n = 0;
            foreach (var i in gi) if (TopOf(i) - scroll + Hh(rows[i]) / 2 < y) n++;
            return n;
        }
        public bool MoveSel(int d)
        {   // Alt+Up / Alt+Down: move the selected row in its group
            if (sel < 0 || sel >= rows.Count || rows[sel].Group == null || rows[sel].OnMove == null) return false;
            string grp = rows[sel].Group;
            var gi = GroupRows(grp); int at = gi.IndexOf(sel), to = at + d;
            if (to < 0 || to >= gi.Count) return true;
            try { rows[sel].OnMove(at, to); } catch { }
            box.Rebuild(true);
            var g2 = GroupRows(grp); if (to < g2.Count) { sel = g2[to]; selBtn = -1; Reveal(); }
            Invalidate();
            return true;
        }
        void Scroll(int to) { int total = Total(); scroll = total <= Height ? 0 : Math.Max(0, Math.Min(total - Height, to)); Invalidate(); }
        int Hh(SkRow r)
        {
            if (r.Head) return HeadH;
            if (r.Cells != null) return CellsH;
            if (r.Month != null) return MonthRows(r.Month.Value) * 30 + 34;
            if (r.Keys != null) return KeyRows(r) * KeyH + 8;
            if (r.Seg != null) return 44;
            return RowH;
        }
        static int KeyRows(SkRow r) { return (r.Keys.Length + r.KeyCols - 1) / r.KeyCols; }
        static int MonthRows(DateTime d) { var f = new DateTime(d.Year, d.Month, 1); int lead = ((int)f.DayOfWeek + 6) % 7; return (lead + DateTime.DaysInMonth(d.Year, d.Month) + 6) / 7; }
        int Total() { int t = 0; foreach (var r in rows) t += Hh(r); return t + 4; }
        int TopOf(int i) { int t = 0; for (int k = 0; k < i; k++) t += Hh(rows[k]); return t; }
        public void SetRows(List<SkRow> r, bool keepScroll = false)
        {
            // keep the keyboard's place when the same page is redrawn
            int oldSel = sel, oldBtn = selBtn;
            bool same = keepScroll && rows.Count == r.Count;
            rows = r;
            if (!keepScroll) scroll = 0;
            if (same && oldSel >= 0 && oldSel < rows.Count && Selectable(rows[oldSel])) { sel = oldSel; selBtn = ValidBtn(rows[sel], oldBtn) ? oldBtn : -1; }
            else { sel = rows.FindIndex(x => x.Primary && Selectable(x)); if (sel < 0) sel = rows.FindIndex(Selectable); selBtn = sel >= 0 ? FirstBtn(rows[sel]) : -1; }
            // (the box sets the height: the same for every page)
            Invalidate();
        }
        int KeyH = 36;
        public void FitKeys()
        {   // a keypad shrinks (or grows a little) so the whole page fits without scrolling
            var k = rows.Find(x => x.Keys != null);
            if (k == null) return;
            int other = 0; foreach (var r in rows) if (r != k) other += Hh(r);
            KeyH = Math.Max(26, Math.Min(40, (Height - other - 12) / KeyRows(k)));
            Invalidate();
        }
        public void Live() { Invalidate(); }
        public void Clamp() { Scroll(scroll); }

        // ---- the keyboard
        static bool Selectable(SkRow r) { return !r.Head && (r.Click != null || r.Buttons != null || r.Keys != null || r.Close != null || r.Seg != null); }
        static int FirstBtn(SkRow r) { return r.Seg != null ? 200 + r.SegOn : r.Keys != null ? 100 : r.Click != null ? -1 : r.Buttons != null ? 0 : r.Close != null ? 99 : -1; }
        static bool ValidBtn(SkRow r, int b)
        {
            if (b >= 200) return r.Seg != null && b - 200 < r.Seg.Length;
            if (b == -1) return r.Click != null;
            if (b == 99) return r.Close != null;
            if (b >= 100) return r.Keys != null && b - 100 < r.Keys.Length;
            return r.Buttons != null && b < r.Buttons.Count;
        }
        List<int> Stops(SkRow r)
        {   // left to right: the row itself, its buttons, its cross
            var l = new List<int>();
            if (r.Click != null) l.Add(-1);
            if (r.Buttons != null) for (int k = 0; k < r.Buttons.Count; k++) l.Add(k);
            if (r.Close != null) l.Add(99);
            return l;
        }
        public bool Enter()
        {   // coming down from the page bar
            int seg = rows.FindIndex(x => x.Seg != null);
            if (seg >= 0) { sel = seg; selBtn = 200 + rows[seg].SegOn; Reveal(); Invalidate(); return true; }
            if (sel < 0 || sel >= rows.Count || !Selectable(rows[sel])) { sel = rows.FindIndex(Selectable); if (sel < 0) return false; selBtn = FirstBtn(rows[sel]); }
            Reveal(); Invalidate(); return true;
        }
        public bool UpDown(int d)
        {
            if (sel < 0) return false;
            var r = rows[sel];
            if (r.Keys != null)
            {   // inside the keypad first
                int k = selBtn >= 100 ? selBtn - 100 : 0, n = k + d * r.KeyCols;
                if (n >= 0 && n < r.Keys.Length) { selBtn = 100 + n; Reveal(); Invalidate(); return true; }
            }
            int col = r.Keys != null && selBtn >= 100 ? (selBtn - 100) % r.KeyCols : 0;
            for (int i = sel + d; i >= 0 && i < rows.Count; i += d)
            {
                if (!Selectable(rows[i])) continue;
                sel = i;
                var nr = rows[i];
                if (nr.Keys != null) selBtn = 100 + (d > 0 ? col : (KeyRows(nr) - 1) * nr.KeyCols + col);
                else selBtn = FirstBtn(nr);
                if (nr.Keys != null && selBtn - 100 >= nr.Keys.Length) selBtn = 100 + nr.Keys.Length - 1;
                Reveal(); Invalidate(); return true;
            }
            if (d < 0) { scroll = 0; Invalidate(); }
            return d > 0;      // past the top: back to the page bar
        }
        public void Sideways(int d)
        {
            if (sel < 0) return;
            var r = rows[sel];
            if (r.Seg != null)
            {   // the arrows flip the switch straight away
                int s2 = r.SegOn + d;
                if (s2 >= 0 && s2 < r.Seg.Length) Run(r, 200 + s2);
                return;
            }
            if (r.Keys != null)
            {
                int k = Math.Max(0, selBtn - 100) + d;
                if (k >= 0 && k < r.Keys.Length) selBtn = 100 + k;
                Invalidate(); return;
            }
            var stops = Stops(r);
            int at = stops.IndexOf(selBtn);
            if (at < 0) at = 0; else at = Math.Max(0, Math.Min(stops.Count - 1, at + d));
            if (stops.Count > 0) selBtn = stops[at];
            Invalidate();
        }
        public void Activate()
        {
            if (sel >= 0 && sel < rows.Count && Selectable(rows[sel])) { Run(rows[sel], selBtn); return; }
            var p = rows.Find(r => r.Primary && r.Click != null);
            if (p != null) Run(p, -1);
        }
        public void RunPrimary() { Activate(); }
        public void DeleteSel() { if (sel >= 0 && sel < rows.Count && rows[sel].Close != null) Run(rows[sel], 99); }
        void Reveal()
        {
            if (sel < 0) return;
            int t = TopOf(sel), h = Hh(rows[sel]);
            if (rows[sel].Keys != null && selBtn >= 100) { t += 4 + ((selBtn - 100) / rows[sel].KeyCols) * KeyH; h = KeyH; }
            if (t < scroll) Scroll(t - 6);
            else if (t + h > scroll + Height) Scroll(t + h - Height + 6);
        }

        void Run(SkRow r, int btn)
        {
            try
            {
                box.Used(r);
                if (btn >= 200 && r.Seg != null)
                {
                    if (r.OnSeg != null) r.OnSeg(btn - 200);
                    box.Rebuild(false);
                    sel = rows.FindIndex(x => x.Seg != null); if (sel >= 0) selBtn = 200 + rows[sel].SegOn;
                    Invalidate(); return;
                }
                if (btn == 99) { if (r.Close != null) { r.Close(); box.Rebuild(true); } return; }
                if (btn >= 100 && r.Keys != null) { if (r.OnKey != null) r.OnKey(r.Keys[btn - 100]); box.Rebuild(true); return; }
                if (btn >= 0 && r.Buttons != null && btn < r.Buttons.Count) { r.Buttons[btn].Value(); if (box.Visible) box.Rebuild(true); return; }
                if (r.Click == null) return;
                r.Click();
                if (r.Stay && !r.Leave) { if (box.Visible) box.Rebuild(true); return; }
                if (!r.Head && box.Visible && !box.Hold) box.Done();
            }
            catch { }
        }

        // ---- where things are on a row
        float BtnWidth(SkRow r, int k) { return r.BtnW != null && k < r.BtnW.Length ? r.BtnW[k] : BtnH; }
        void Hit(Point pt, out int row, out int btn)
        {
            row = -1; btn = -1;
            int y = -scroll;
            for (int i = 0; i < rows.Count; i++)
            {
                int h = Hh(rows[i]);
                if (pt.Y >= y && pt.Y < y + h && !rows[i].Head)
                {
                    row = i;
                    var r = rows[i];
                    if (r.Seg != null)
                    {
                        float sw = (Width - Side * 2 - 4f) / r.Seg.Length;
                        int idx = (int)((pt.X - Side - 2) / sw);
                        if (pt.X >= Side + 2 && idx >= 0 && idx < r.Seg.Length) btn = 200 + idx; else row = -1;
                        return;
                    }
                    if (r.Keys != null)
                    {
                        float kw = (Width - Side * 2 - 8f) / r.KeyCols;
                        int c = (int)((pt.X - Side - 4) / kw), rr = (pt.Y - y - 4) / KeyH;
                        int idx = rr * r.KeyCols + c;
                        if (pt.X >= Side + 4 && c < r.KeyCols && idx >= 0 && idx < r.Keys.Length) btn = 100 + idx; else row = -1;
                        return;
                    }
                    float bx = Width - Side - 8;
                    if (r.Close != null) { if (pt.X >= bx - 24 && pt.X < bx) btn = 99; bx -= 28; }
                    if (r.Buttons != null)
                        for (int k = r.Buttons.Count - 1; k >= 0; k--) { float bw = BtnWidth(r, k); if (pt.X >= bx - bw && pt.X < bx) btn = k; bx -= bw + BtnGap; }
                    return;
                }
                y += h;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            bool kb = !box.BarFocus;           // show where the keyboard is
            int y = -scroll, W = Width;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                int h = Hh(r);
                if (y + h < 0 || y > Height) { y += h; continue; }
                bool isSel = kb && i == sel;
                if (r.Head)
                {
                    var hr = new RectangleF(Side + 8, y + 12, W, h - 14);
                    SkText.Draw(g, r.Title, Sk.Head, Sk.Dim, hr);
                    float tw = SkText.Width(g, r.Title, Sk.Head);
                    using (var p = new Pen(Sk.Line)) g.DrawLine(p, Side + 8 + tw + 8, hr.Y + hr.Height / 2, W - Side - 8, hr.Y + hr.Height / 2);
                    y += h; continue;
                }
                if (r.Keys != null) { DrawKeys(g, r, i, y, W, isSel); y += h; continue; }
                if (r.Seg != null) { DrawSeg(g, r, i, y, W, isSel); y += h; continue; }
                var box0 = new RectangleF(Side, y + 3, W - Side * 2, h - 6);
                bool hv = i == hover && hoverBtn == -1 && r.Click != null;
                if (hv || (isSel && selBtn == -1) || i == hover)
                    using (var p = Sk.Round(box0, 10)) using (var f = new SolidBrush(hv || (isSel && selBtn == -1) ? Sk.CardHi : Sk.Card)) g.FillPath(f, p);
                if (isSel)
                    using (var p = Sk.Round(box0, 10)) using (var e2 = new Pen(Color.FromArgb(selBtn == -1 ? 210 : 90, Sk.Gold), 1.5f)) g.DrawPath(e2, p);
                if (r.Cells != null) { DrawCells(g, r, y, W); y += h; continue; }
                if (r.Month != null) { DrawMonth(g, r.Month.Value, y, W); y += h; continue; }
                float cy = y + h / 2f;
                if (r.Group != null && r.OnMove != null)
                {   // the grip: drag here (or anywhere on the row) to move it
                    using (var f = new SolidBrush(Color.FromArgb(i == hover ? 200 : 90, Sk.Dim)))
                        for (int gx = 0; gx < 2; gx++) for (int gy = -1; gy <= 1; gy++) g.FillEllipse(f, Side + 3 + gx * 4, cy + gy * 5 - 1, 2.4f, 2.4f);
                }
                if (dragging && i == dragRow) using (var p = Sk.Round(box0, 10)) using (var f = new SolidBrush(Color.FromArgb(60, Sk.Gold))) g.FillPath(f, p);
                // left: a picture (thumbnail / app icon), or the penguin's face with a little icon
                float x = Side + 10;
                var av = new RectangleF(x, cy - Av / 2f, Av, Av);
                if (r.Picture != null)
                {
                    float k = Math.Min(Av / (float)r.Picture.Width, Av / (float)r.Picture.Height);
                    float pw = r.Picture.Width * k, ph = r.Picture.Height * k;
                    g.DrawImage(r.Picture, new RectangleF(av.X + (Av - pw) / 2, av.Y + (Av - ph) / 2, pw, ph));
                    var face = Sk.Face(r.Who);
                    if (face != null) g.DrawImage(face, new RectangleF(av.Right - 12, av.Bottom - 14, 18, 18));
                }
                else if (r.Icon != null) Sk.Badge(g, r.Icon, r.IconColor, av);
                else if (r.Who != null) { var face = Sk.Face(r.Who); if (face != null) g.DrawImage(face, av); }
                if (r.Pinned)
                {
                    var pr = new RectangleF(av.Right - 9, av.Y - 3, 13, 13);
                    using (var f = new SolidBrush(Sk.Bg)) g.FillEllipse(f, pr);
                    Sk.Glyph(g, "\uE718", 6, Sk.Gold, pr);
                }
                x = av.Right + 12;
                // right: the cross, buttons, the right-hand text
                float right = W - Side - 8;
                if (r.Close != null)
                {
                    bool on = (i == hover && hoverBtn == 99) || (isSel && selBtn == 99);
                    var cr = new RectangleF(right - 24, cy - 12, 24, 24);
                    if (isSel && selBtn == 99) using (var f = new SolidBrush(Color.FromArgb(60, Sk.Red))) g.FillEllipse(f, cr);
                    Sk.Glyph(g, Sk.IClose, 8, on ? Sk.Red : Color.FromArgb(i == hover || isSel ? 200 : 90, Sk.Dim), cr);
                    right -= 28;
                }
                if (r.Buttons != null)
                {
                    if (r.BtnW == null || r.BtnW.Length != r.Buttons.Count)
                    {
                        r.BtnW = new float[r.Buttons.Count];
                        for (int k = 0; k < r.Buttons.Count; k++) { string bl = r.Buttons[k].Key; r.BtnW[k] = Sk.IsMdl(bl) || bl.Length <= 1 ? BtnH : Math.Max(BtnH, SkText.Width(g, bl, Sk.SmallB) + 20); }
                    }
                    for (int k = r.Buttons.Count - 1; k >= 0; k--)
                    {
                        float bw = r.BtnW[k];
                        var br = new RectangleF(right - bw, cy - BtnH / 2f, bw, BtnH);
                        bool hb = (i == hover && hoverBtn == k) || (isSel && selBtn == k);
                        using (var p = Sk.Round(br, BtnH / 2f)) using (var f = new SolidBrush(hb ? Sk.Gold : i == hover || isSel ? Sk.Line : Sk.Card)) g.FillPath(f, p);
                        string bl = r.Buttons[k].Key;
                        if (Sk.IsMdl(bl)) Sk.Glyph(g, bl, 9, hb ? Sk.Bg : Sk.Ink, br);
                        else SkText.Draw(g, bl, Sk.SmallB, hb ? Sk.Bg : Sk.Ink, br, 1);
                        right -= bw + BtnGap;
                    }
                    right -= 4;
                }
                if (r.Right != null)
                {
                    string rt = "";
                    try { rt = r.Right(); } catch { }
                    float rw = SkText.Width(g, rt, Sk.Bold);
                    SkText.Draw(g, rt, Sk.Bold, r.RightColor, new RectangleF(right - rw - 2, cy - 11, rw + 4, 22), 2);
                    right -= rw + 12;
                }
                // the words, centred as a block
                if (r.Sub != null)
                {
                    SkText.Draw(g, r.Title ?? "", Sk.Bold, Sk.Ink, new RectangleF(x, cy - 17, right - x, 18));
                    SkText.Draw(g, r.Sub, Sk.Small, Sk.Dim, new RectangleF(x, cy + 1, right - x, 16));
                }
                else SkText.Draw(g, r.Title ?? "", Sk.Bold, Sk.Ink, new RectangleF(x, cy - 10, right - x, 20));
                y += h;
            }
            // a thin scroll bar when the page is longer than the box
            int total = Total();
            if (total > Height)
            {
                float th = Math.Max(30, Height * (float)Height / total), ty = (Height - th) * scroll / (float)(total - Height);
                using (var p = Sk.Round(new RectangleF(W - 5, ty + 2, 3, th - 4), 1.5f)) using (var f = new SolidBrush(Color.FromArgb(110, Sk.Dim))) g.FillPath(f, p);
            }
            if (dragging && dragRow >= 0)
            {   // where it will land, and the row under the mouse
                var gi = GroupRows(rows[dragRow].Group);
                int ly = dragSlot < gi.Count ? TopOf(gi[dragSlot]) - scroll : TopOf(gi[gi.Count - 1]) + Hh(rows[gi[gi.Count - 1]]) - scroll;
                using (var p = new Pen(Sk.Gold, 2.5f)) g.DrawLine(p, Side + 4, ly, Width - Side - 4, ly);
                var fr = new RectangleF(Side + 14, dragY - 18, Width - Side * 2 - 28, 36);
                using (var p = Sk.Round(fr, 10)) { using (var f = new SolidBrush(Color.FromArgb(235, Sk.CardHi))) g.FillPath(f, p); using (var e2 = new Pen(Sk.Gold, 1.5f)) g.DrawPath(e2, p); }
                SkText.Draw(g, rows[dragRow].Title, Sk.Bold, Sk.Ink, new RectangleF(fr.X + 14, fr.Y, fr.Width - 20, fr.Height));
            }
            if (box.Dim) using (var f = new SolidBrush(Color.FromArgb(150, 10, 12, 18))) g.FillRectangle(f, ClientRectangle);
        }
        void DrawSeg(Graphics g, SkRow r, int row, int y, int W, bool isSel)
        {
            var track = new RectangleF(Side + 2, y + 6, W - Side * 2 - 4, 32);
            using (var p = Sk.Round(track, 16)) using (var f = new SolidBrush(Sk.Card)) g.FillPath(f, p);
            float sw = track.Width / r.Seg.Length;
            for (int k = 0; k < r.Seg.Length; k++)
            {
                var sr = new RectangleF(track.X + k * sw + 3, track.Y + 3, sw - 6, track.Height - 6);
                bool on = k == r.SegOn, hv = hover == row && hoverBtn == 200 + k;
                if (on || hv) using (var p = Sk.Round(sr, sr.Height / 2)) using (var f = new SolidBrush(on ? Sk.Gold : Sk.CardHi)) g.FillPath(f, p);
                if (on && isSel) using (var p = Sk.Round(new RectangleF(sr.X - 2, sr.Y - 2, sr.Width + 4, sr.Height + 4), sr.Height / 2 + 2)) using (var pen = new Pen(Sk.Ink, 1.5f)) g.DrawPath(pen, p);
                SkText.Draw(g, r.Seg[k], on ? Sk.SmallB : Sk.Small, on ? Sk.Bg : Sk.Ink, sr, 1);
            }
        }
        void DrawKeys(Graphics g, SkRow r, int row, int y, int W, bool isSel)
        {
            float kw = (W - Side * 2 - 8f) / r.KeyCols;
            for (int k = 0; k < r.Keys.Length; k++)
            {
                int c = k % r.KeyCols, rr = k / r.KeyCols;
                var kr = new RectangleF(Side + 4 + c * kw + 3, y + 4 + rr * KeyH + 3, kw - 6, KeyH - 6);
                bool hv = hover == row && hoverBtn == 100 + k, sk = isSel && selBtn == 100 + k;
                string key = r.Keys[k];
                bool op = !(key.Length == 1 && (char.IsDigit(key[0]) || key == "."));
                using (var p = Sk.Round(kr, 9)) using (var f = new SolidBrush(hv || sk ? Sk.Gold : key == "=" ? Color.FromArgb(Sk.Gold.R * 2 / 5, Sk.Gold.G * 2 / 5, Sk.Gold.B * 2 / 5) : op ? Sk.Card : Sk.CardHi)) g.FillPath(f, p);
                if (sk) using (var p = Sk.Round(new RectangleF(kr.X - 2, kr.Y - 2, kr.Width + 4, kr.Height + 4), 11)) using (var pen = new Pen(Sk.Ink, 1.5f)) g.DrawPath(pen, p);
                var kc = hv || sk ? Sk.Bg : op ? Sk.Gold : Sk.Ink;
                if (key == "⌫") Sk.Glyph(g, key, 12, kc, kr); else SkText.Draw(g, key, KeyH < 32 ? Sk.Bold : Sk.Big, kc, kr, 1);
            }
        }
        static readonly Font Tiny = new Font("Segoe UI", 6.75f);
        void DrawMonth(Graphics g, DateTime d, int y, int W)
        {   // the month, with the lunar day (âm lịch) small under each date; mùng 1 and rằm stand out
            var first = new DateTime(d.Year, d.Month, 1);
            int lead = ((int)first.DayOfWeek + 6) % 7, days = DateTime.DaysInMonth(d.Year, d.Month);
            float cw = (W - 80f) / 7, x0 = 40;
            string[] names = { "Mo", "Tu", "We", "Th", "Fr", "Sa", "Su" };
            for (int c = 0; c < 7; c++) SkText.Draw(g, names[c], Sk.SmallB, c >= 5 ? Sk.Gold : Sk.Dim, new RectangleF(x0 + c * cw, y + 8, cw, 20), 1);
            using (var gold = new SolidBrush(Sk.Gold))
                for (int day = 1; day <= days; day++)
                {
                    int i = lead + day - 1, c = i % 7, r = i / 7;
                    var date = new DateTime(d.Year, d.Month, day);
                    var rc = new RectangleF(x0 + c * cw, y + 30 + r * 30, cw, 20);
                    bool today = date == DateTime.Today;
                    if (today) g.FillEllipse(gold, rc.X + cw / 2 - 10, rc.Y, 20, 20);
                    SkText.Draw(g, day.ToString(), today ? Sk.SmallB : Sk.Small, today ? Sk.Bg : c >= 5 ? Sk.Dim : Sk.Ink, rc, 1);
                    var l = AmLich.Of(date);
                    bool big = l.D == 1 || l.D == 15;
                    string ls = l.D == 1 ? "1/" + l.M + (l.Leap ? "n" : "") : l.D.ToString();
                    SkText.Draw(g, ls, Tiny, big ? Sk.Red : Color.FromArgb(120, Sk.Dim), new RectangleF(rc.X, rc.Y + 18, cw, 11), 1);
                }
        }
        void DrawCells(Graphics g, SkRow r, int y, int W)
        {
            int n = r.Cells.Length;
            if (n == 0) return;
            float cw = (W - Side * 2 - 16f) / n;
            for (int i = 0; i < n; i++)
            {
                var c = r.Cells[i];
                float x = Side + 8 + i * cw;
                bool icon = c[1].Length > 0;
                SkText.Draw(g, c[0], Sk.Small, Sk.Dim, new RectangleF(x, y + 8, cw, 16), 1);
                if (icon) Sk.Glyph(g, c[1], 12, Sk.Gold, new RectangleF(x, y + 24, cw, 22));
                SkText.Draw(g, c[2], Sk.SmallB, Sk.Ink, new RectangleF(x, icon ? y + 46 : y + 30, cw, 16), 1);
                if (c.Length > 3 && c[3].Length > 0) SkText.Draw(g, c[3], Sk.Small, Sk.Ice, new RectangleF(x, y + 60, cw, 14), 1);
            }
        }
    }

    // ---------------------------------------------------------------- the ring of skills round a penguin you clicked
    class SkRing : SkLayer
    {
        readonly PenguinApp app;
        readonly Penguin p;
        readonly List<PenguinApp.RingItem> items;
        readonly PointF[] at;
        int hover = -1, born, lastHover = -2;
        const float R = 15;          // button radius (world units)
        float cx, cy;                // the centre in the bitmap
        public SkRing(PenguinApp a, Penguin pen, List<PenguinApp.RingItem> it)
        {
            app = a; p = pen; items = it;
            born = Environment.TickCount;
            int n = items.Count;
            float rad = Rad(n);
            float span = Math.Min(170, (n <= 5 ? 38 : 26) * (n - 1));
            at = new PointF[n];
            float w = rad * 2 + 70, h = rad + 60;
            cx = w / 2; cy = rad + 22;
            for (int i = 0; i < n; i++)
            {
                double ang = (n == 1 ? 90 : 90 + span / 2 - span * i / (n - 1)) * Math.PI / 180;
                at[i] = new PointF(cx + (float)Math.Cos(ang) * rad, cy - (float)Math.Sin(ang) * rad);
            }
            Draw();
            // centred on the penguin's middle
            int sx = Zoom.Scr((int)p.X) - (int)(cx * Zoom.Z), sy = Zoom.Scr((int)(p.Y - Art.H * 0.45f)) - (int)(cy * Zoom.Z);
            var wa = Screen.FromPoint(new Point(sx + W / 2, sy + H / 2)).WorkingArea;
            MoveTo(Math.Max(wa.Left, Math.Min(wa.Right - W, sx)), Math.Max(wa.Top, Math.Min(wa.Bottom - H, sy)));
            MouseMove += delegate (object s, MouseEventArgs e) { int hv = HitAt(e.Location); if (hv != hover) { hover = hv; Draw(); } };
            MouseLeave += delegate { if (hover != -1) { hover = -1; Draw(); } };
            MouseUp += delegate (object s, MouseEventArgs e)
            {
                int hv = HitAt(e.Location);
                if (e.Button == MouseButtons.Left && hv >= 0) { var act = items[hv].Act; Close(); try { act(); } catch { } }
                else if (hv < 0) Close();
            };
        }
        static float Rad(int n) { return n <= 3 ? 48 : n <= 5 ? 60 : 76; }
        int HitAt(Point px)
        {
            float x = px.X / Zoom.Z, y = px.Y / Zoom.Z;
            for (int i = 0; i < at.Length; i++) { float dx = x - at[i].X, dy = y - at[i].Y; if (dx * dx + dy * dy <= (R + 3) * (R + 3)) return i; }
            return -1;
        }
        void Draw()
        {
            if (hover == lastHover) return;
            lastHover = hover;
            float z = Zoom.Z;
            int n = items.Count;
            float rad = Rad(n);
            float w = rad * 2 + 70, h = rad + 60;
            using (var b = new Bitmap((int)(w * z), (int)(h * z), PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    g.ScaleTransform(z, z);
                    // a faint "hit area" so the gaps between buttons still count as the ring (clicks there close it, not fall through)
                    using (var faint = new SolidBrush(Color.FromArgb(1, 0, 0, 0))) g.FillRectangle(faint, 0, 0, w, h);
                    for (int i = 0; i < n; i++)
                    {
                        var c = at[i]; bool hv = i == hover;
                        float r = hv ? R + 2 : R;
                        using (var sh = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillEllipse(sh, c.X - r + 1, c.Y - r + 2, r * 2, r * 2);
                        using (var f = new SolidBrush(hv ? Sk.Gold : Color.FromArgb(245, Sk.Bg))) g.FillEllipse(f, c.X - r, c.Y - r, r * 2, r * 2);
                        using (var e = new Pen(Color.FromArgb(230, Sk.Gold), 1.3f)) g.DrawEllipse(e, c.X - r, c.Y - r, r * 2, r * 2);
                        Sk.Glyph(g, items[i].Glyph, Sk.IsMdl(items[i].Glyph) ? 9.5f : 12f, hv ? Sk.Bg : Sk.Ink, new RectangleF(c.X - r, c.Y - r, r * 2, r * 2));
                        if (hv || n <= 5)
                        {
                            string lab = items[i].Label;
                            var sz = g.MeasureString(lab, Sk.Small);
                            float lw = sz.Width + 8, ly = c.Y + r + 1;
                            var lr = new RectangleF(c.X - lw / 2, ly, lw, sz.Height + 1);
                            using (var path = Sk.Round(lr, 6)) using (var f = new SolidBrush(Color.FromArgb(hv ? 250 : 215, Sk.Bg))) g.FillPath(f, path);
                            using (var t = new SolidBrush(hv ? Sk.Gold : Sk.Ink))
                            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                                g.DrawString(lab, Sk.Small, t, lr, sf);
                        }
                    }
                    // whose skills: the name, in the middle
                    using (var t = new SolidBrush(Color.FromArgb(230, Sk.Gold)))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                    using (var path = Sk.Round(new RectangleF(cx - 34, cy - 7, 68, 16), 8))
                    using (var f = new SolidBrush(Color.FromArgb(200, Sk.Bg)))
                    { g.FillPath(f, path); g.DrawString(p.Name, Sk.SmallB, t, new RectangleF(cx - 40, cy - 6, 80, 16), sf); }
                }
                SetImage(b);
            }
        }
        public void Step()
        {
            if (IsDisposed) return;
            int age = Environment.TickCount - born;
            var c = System.Windows.Forms.Cursor.Position;
            bool over = Contains(c);
            if (over) born = Math.Max(born, Environment.TickCount - 3000);
            if (age > 7000 && !over) { Close(); return; }
            if (age > 250 && !over && (Control.MouseButtons & (MouseButtons.Left | MouseButtons.Right)) != 0) Close();   // clicked somewhere else
        }
        protected override void OnFormClosed(FormClosedEventArgs e) { app.SkRingClosed(this); base.OnFormClosed(e); }
    }

    // ---------------------------------------------------------------- Doodle's eyedropper: the screen, frozen, with a magnifier
    class SkColourPicker : Form
    {
        public event Action<Color> Picked;
        readonly Bitmap shot;
        readonly Rectangle vs;
        Point cur;
        public SkColourPicker()
        {
            vs = SystemInformation.VirtualScreen;
            shot = new Bitmap(vs.Width, vs.Height, PixelFormat.Format32bppRgb);
            using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(vs.Left, vs.Top, 0, 0, vs.Size);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = vs;
            TopMost = true;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
            KeyPreview = true;
            KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
            MouseMove += delegate (object s, MouseEventArgs e) { var old = cur; cur = e.Location; Invalidate(new Rectangle(old.X - 10, old.Y - 10, 200, 200)); Invalidate(new Rectangle(cur.X - 10, cur.Y - 10, 200, 200)); Invalidate(Loupe(old)); Invalidate(Loupe(cur)); };
            MouseUp += delegate (object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right) { Close(); return; }
                var c = shot.GetPixel(Math.Max(0, Math.Min(shot.Width - 1, e.X)), Math.Max(0, Math.Min(shot.Height - 1, e.Y)));
                Close();
                if (Picked != null) Picked(Color.FromArgb(c.R, c.G, c.B));
            };
        }
        Rectangle Loupe(Point p)
        {
            int x = p.X + 20, y = p.Y + 20;
            if (x + 150 > Width) x = p.X - 170;
            if (y + 176 > Height) y = p.Y - 196;
            return new Rectangle(x, y, 150, 176);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.DrawImage(shot, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
            var l = Loupe(cur);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.FillRectangle(new SolidBrush(Sk.Bg), l);
            g.DrawImage(shot, new Rectangle(l.X + 3, l.Y + 3, 144, 144), new Rectangle(cur.X - 6, cur.Y - 6, 12, 12), GraphicsUnit.Pixel);
            g.DrawRectangle(Pens.White, l.X + 3 + 6 * 12, l.Y + 3 + 6 * 12, 12, 12);
            var c = shot.GetPixel(Math.Max(0, Math.Min(shot.Width - 1, cur.X)), Math.Max(0, Math.Min(shot.Height - 1, cur.Y)));
            using (var sw = new SolidBrush(Color.FromArgb(c.R, c.G, c.B))) g.FillRectangle(sw, l.X + 4, l.Y + 152, 18, 18);
            using (var ink = new SolidBrush(Sk.Ink)) g.DrawString("#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"), Sk.Bold, ink, l.X + 28, l.Y + 152);
            using (var p = new Pen(Sk.Gold, 2)) g.DrawRectangle(p, l);
        }
        protected override void OnFormClosed(FormClosedEventArgs e) { shot.Dispose(); base.OnFormClosed(e); }
    }

    // ---------------------------------------------------------------- what's playing (Windows' media controls: browsers' YouTube, Spotify, ...)
    static class SkMedia
    {
        public class Info { public string Id, App, Title, Artist; public bool Playing; public object Session; public Bitmap Thumb; }
        static object mgrObj, opObj; static bool failed;
        static readonly Dictionary<string, object> propOps = new Dictionary<string, object>();
        static readonly Dictionary<string, string[]> props = new Dictionary<string, string[]>();
        static readonly Dictionary<string, object> thumbOps = new Dictionary<string, object>();
        static readonly Dictionary<string, Bitmap> thumbs = new Dictionary<string, Bitmap>();
        static readonly Dictionary<string, string> thumbFor = new Dictionary<string, string>();

        public static List<Info> List()
        {
            if (failed) return new List<Info>();
            try { return Query(); } catch { failed = true; return new List<Info>(); }
        }
        public static Info Current()
        {
            var l = List();
            var p = l.Find(i => i.Playing);
            return p ?? (l.Count > 0 ? l[0] : null);
        }
        public static string AppName(string id)
        {
            string s = (id ?? "").ToLowerInvariant();
            if (s.Contains("chrome")) return "Chrome";
            if (s.Contains("msedge") || s.Contains("edge")) return "Edge";
            if (s.Contains("firefox") || s.Contains("308046b0af4a39cb")) return "Firefox";
            if (s.Contains("spotify")) return "Spotify";
            if (s.Contains("opera")) return "Opera";
            if (s.Contains("brave")) return "Brave";
            if (s.Contains("vlc")) return "VLC";
            if (s.Contains("zune") || s.Contains("media")) return "Media Player";
            int bang = s.LastIndexOf('!'); if (bang > 0) s = s.Substring(0, bang);
            s = Path.GetFileNameWithoutExtension(s);
            return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : "Something";
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager Mgr()
        {
            var mgr = mgrObj as Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
            if (mgr != null) return mgr;
            if (opObj == null) opObj = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var op = (Windows.Foundation.IAsyncOperation<Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager>)opObj;
            if (op.Status == Windows.Foundation.AsyncStatus.Started) return null;
            if (op.Status != Windows.Foundation.AsyncStatus.Completed) { failed = true; return null; }
            mgr = op.GetResults(); mgrObj = mgr;
            return mgr;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static List<Info> Query()
        {
            var l = new List<Info>();
            var mgr = Mgr();
            if (mgr == null) return l;
            int k = 0;
            foreach (var ses in mgr.GetSessions())
            {
                string id = (ses.SourceAppUserModelId ?? "") + "#" + (k++);
                var inf = new Info { Id = id, App = AppName(ses.SourceAppUserModelId), Session = ses };
                try { inf.Playing = ses.GetPlaybackInfo().PlaybackStatus == Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; } catch { }
                // the title (fetched in the background; asked again every few seconds)
                object op;
                if (propOps.TryGetValue(id, out op))
                {
                    var pop = (Windows.Foundation.IAsyncOperation<Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties>)op;
                    if (pop.Status == Windows.Foundation.AsyncStatus.Completed)
                    {
                        try
                        {
                            var mp = pop.GetResults();
                            props[id] = new[] { mp.Title, mp.Artist };
                            string tkey = (mp.Title ?? "") + "|" + (mp.Artist ?? "");
                            string had;
                            if (mp.Thumbnail != null && (!thumbFor.TryGetValue(id, out had) || had != tkey))
                            { thumbFor[id] = tkey; thumbOps[id] = mp.Thumbnail.OpenReadAsync(); }
                        }
                        catch { }
                        propOps.Remove(id);
                    }
                    else if (pop.Status != Windows.Foundation.AsyncStatus.Started) propOps.Remove(id);
                }
                else if (Environment.TickCount % 3000 < 1500 || !props.ContainsKey(id))
                {
                    try { propOps[id] = ses.TryGetMediaPropertiesAsync(); } catch { }
                }
                string[] pr;
                if (props.TryGetValue(id, out pr)) { inf.Title = pr[0]; inf.Artist = pr[1]; }
                // the picture: open the stream, then load its bytes (both in the background, checked on later calls)
                if (thumbOps.TryGetValue(id, out op))
                {
                    var job = op as object[];
                    if (job == null)
                    {
                        var top = (Windows.Foundation.IAsyncOperation<Windows.Storage.Streams.IRandomAccessStreamWithContentType>)op;
                        if (top.Status == Windows.Foundation.AsyncStatus.Completed)
                        {
                            try
                            {
                                var st = top.GetResults();
                                uint size = (uint)Math.Min(st.Size, 4 * 1024 * 1024);
                                var rd = new Windows.Storage.Streams.DataReader(st.GetInputStreamAt(0));
                                thumbOps[id] = new object[] { rd, rd.LoadAsync(size), size, st };
                            }
                            catch { thumbOps.Remove(id); }
                        }
                        else if (top.Status != Windows.Foundation.AsyncStatus.Started) thumbOps.Remove(id);
                    }
                    else
                    {
                        var rd = (Windows.Storage.Streams.DataReader)job[0];
                        var lop = (Windows.Storage.Streams.DataReaderLoadOperation)job[1];
                        if (lop.Status != Windows.Foundation.AsyncStatus.Started)
                        {
                            thumbOps.Remove(id);
                            try
                            {
                                if (lop.Status == Windows.Foundation.AsyncStatus.Completed)
                                {
                                    var bytes = new byte[lop.GetResults()];
                                    rd.ReadBytes(bytes);
                                    using (var ms = new MemoryStream(bytes))
                                    using (var img = Image.FromStream(ms))
                                    {
                                        var bm = new Bitmap(img);
                                        Bitmap old; if (thumbs.TryGetValue(id, out old) && old != null) old.Dispose();
                                        thumbs[id] = bm;
                                    }
                                }
                            }
                            catch { }
                            try { rd.Dispose(); ((IDisposable)job[3]).Dispose(); } catch { }
                        }
                    }
                }
                Bitmap th; if (thumbs.TryGetValue(id, out th)) inf.Thumb = th;
                l.Add(inf);
            }
            return l;
        }

        public static bool Do(Info i, string verb)
        {
            try { return DoIt(i, verb); } catch { return false; }
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static bool DoIt(Info i, string verb)
        {
            var ses = (i != null ? i.Session : null) as Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
            if (ses == null) { var mgr = Mgr(); if (mgr != null) ses = mgr.GetCurrentSession(); }
            if (ses == null) return false;
            switch (verb)
            {
                case "play": ses.TryPlayAsync(); break;
                case "pause": ses.TryPauseAsync(); break;
                case "toggle": ses.TryTogglePlayPauseAsync(); break;
                case "next": ses.TrySkipNextAsync(); break;
                case "prev": ses.TrySkipPreviousAsync(); break;
            }
            return true;
        }
    }
}
