// Desktop Helper - the desktop tools from Desktop Penguins, on their own: no penguins, no scenery.
// A small button (bottom right) or the tray icon opens the menu: timers, reminders, notes and to-dos, a calculator,
// the weather, clocks and the lunar calendar, music controls, screenshots, the clipboard, clean-up and the PC's health.
// It keeps its own settings (registry: Software\DesktopHelper) and its own notes folder (Documents\Helper Notes).
//
// The tools themselves live in Skills*.cs and are shared with Desktop Penguins; Sk.Plain switches off the penguin talk.
//
// Build (no extra installs needed on Windows 10/11), all on one line:
//   C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /out:DesktopHelper.exe /r:C:\Windows\System32\WinMetadata\Windows.Foundation.winmd /r:C:\Windows\System32\WinMetadata\Windows.Media.winmd /r:C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Runtime.dll /r:C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Runtime.InteropServices.WindowsRuntime.dll HelperHost.cs Shared.cs Skills.cs SkillsWeather.cs SkillsStage2.cs SkillsMenu.cs SkillsNotes.cs /r:System.Web.Extensions.dll /r:Microsoft.VisualBasic.dll /r:C:\Windows\System32\WinMetadata\Windows.Graphics.winmd /r:C:\Windows\System32\WinMetadata\Windows.Storage.winmd /r:C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Runtime.WindowsRuntime.dll
// Run:  DesktopHelper.exe

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace DesktopPenguins
{
    // Stand-ins for the penguin app's parts the tools mention (there are never any penguins here)
    class Penguin
    {
        public string Name; public int State, Timer, Tick, Dir = 1, HopOff, BubbleTimer; public object Job, Base, Rider;
        public float X, Y, TargetX, HopV; public bool OnFloor, Hovered;
        public Form Win; public Looks Me = new Looks();
        public class Looks { public bool Small; }
    }
    class Personality { public int Accessory; public static Personality For(string name) { return new Personality(); } }
    static class BubbleArt { public const int Heart = 0, Hearts = 1, Star = 2, Bang = 3, Cloud = 4, Fish = 5, Pillow = 6; }
    static class Zoom
    {
        public static float Z = 1f;
        public static int Scr(int v) { return v; }
        public static int Wld(int v) { return v; }
        public static Point CursorPos { get { return Cursor.Position; } }
    }
    static class Art
    {
        public const int Stand = 2, WaveA = 6, WaveB = 7, Umbrella = 11, Happy = 1, Smug = 2, Worried = 3, Determined = 4, Bright = 5, ShiverA = 95, ShiverB = 96;
        public const int H = 60;
        public static Bitmap Render(int frame, int accessory) { return null; }
        public static IntPtr ToHBitmap(Bitmap src)
        {
            var bi = new Native.BITMAPINFOHEADER();
            bi.biSize = Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER));
            bi.biWidth = src.Width; bi.biHeight = -src.Height;   // top-down
            bi.biPlanes = 1; bi.biBitCount = 32;
            IntPtr bits;
            IntPtr hbm = Native.CreateDIBSection(IntPtr.Zero, ref bi, 0, out bits, IntPtr.Zero, 0);
            var data = src.LockBits(new Rectangle(0, 0, src.Width, src.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            var row = new byte[src.Width * 4];
            for (int y = 0; y < src.Height; y++)
            {
                Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), row, 0, row.Length);
                Marshal.Copy(row, 0, new IntPtr(bits.ToInt64() + (long)y * row.Length), row.Length);
            }
            src.UnlockBits(data);
            return hbm;
        }
    }

    partial class PenguinApp : ApplicationContext
    {
        const int FALL = 0, LOOK = 2, SLEEP = 5, WALK = 1, HELD = 8, THROWN = 9, OFF = 14, GOTO = 15, SUMMON = 30, FLY = 31, IDLE = 65, GIG = 83;
        readonly List<Penguin> penguins = new List<Penguin>();
        readonly Random rnd = new Random();
        int ticks;
        uint idleMs;
        bool hiddenFs;
        Rectangle[] workAreas = new Rectangle[0];
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Timer timer = new Timer();
        const string SettingsKey = @"Software\DesktopHelper";

        PenguinApp()
        {
            Sk.Plain = true;
            menu.Items.Add(new ToolStripMenuItem("Desktop Helper") { Enabled = false });
            menu.Items.Add(new ToolStripMenuItem("Quit", null, delegate { Quit(); }));
            tray.Icon = MakeIcon();
            tray.Text = "Desktop Helper";
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate (object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) SkOpenBox(""); };
            tray.Visible = true;
            SkInit();
            timer.Interval = 30;
            timer.Tick += OnTick;
            timer.Start();
        }
        void OnTick(object sender, EventArgs e)
        {
            ticks++;
            if (ticks % 10 == 0)
            {
                bool fs = FullscreenActive();
                if (fs != fsNow) { fsNow = fs; SkHidden(fs); }
                var lii = new Native.LASTINPUTINFO();
                lii.cbSize = Marshal.SizeOf(typeof(Native.LASTINPUTINFO));
                if (Native.GetLastInputInfo(ref lii)) idleMs = unchecked((uint)Environment.TickCount - lii.dwTime);
            }
            try { SkTick(); } catch { }
        }
        bool FullscreenActive()
        {
            int st;   // Windows' own signal: 2 busy (fullscreen app), 3 D3D fullscreen, 4 presentation mode
            if (Native.SHQueryUserNotificationState(out st) == 0 && st >= 2 && st <= 4) return true;

            var fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;
            var sb = new StringBuilder(64);
            Native.GetClassName(fg, sb, 64);
            string cls = sb.ToString();
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") return false;
            int style = Native.GetWindowLong(fg, -16);
            if ((style & 0x00C00000) == 0x00C00000) return false;      // has a title bar: an ordinary (maybe maximized) window
            Native.RECT r;
            if (!Native.GetWindowRect(fg, out r)) return false;
            var b = Screen.FromHandle(fg).Bounds;                      // borderless and covering the whole monitor
            return r.Left <= b.Left && r.Top <= b.Top && r.Right >= b.Right && r.Bottom >= b.Bottom;
        }
        void Quit()
        {
            timer.Stop();
            try { SkQuit(); } catch { }
            tray.Visible = false;
            tray.Dispose();
            ExitThread();
        }

        // (no penguins: these do nothing)
        Penguin Core(string name) { return null; }
        void Feel(Penguin p, int m, int dur) { }
        void Say(Penguin p, int icon, int duration = 60) { }
        void SendTo(Penguin p, object job, float x, int face, int then) { }
        void ClearStage() { }
        void Shoo() { }
        static bool InHabit(Penguin p) { return false; }
        static int HeadOf(Penguin p) { return 40; }
        static float Clamp(float v, float lo, float hi) { return Math.Max(lo, Math.Min(hi, v)); }
        Rectangle WorkAreaAt(float x) { return Screen.FromPoint(new Point((int)x, 0)).WorkingArea; }

        static Icon MakeIcon()
        {   // a gold rounded square with a little lightning bolt
            using (var b = new Bitmap(32, 32, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var p = Sk.Round(new RectangleF(1, 1, 30, 30), 8)) using (var f = new SolidBrush(Color.FromArgb(255, 214, 70))) g.FillPath(f, p);
                    Sk.Fit(g, "\uE945", Sk.Icons(16), Color.FromArgb(28, 32, 44), new RectangleF(1, 1, 30, 30), 18);
                }
                return Icon.FromHandle(b.GetHicon());
            }
        }

        [STAThread]
        static void Main(string[] args)
        {
            bool created;
            var mutex = new System.Threading.Mutex(true, "DesktopHelper_SingleInstance", out created);
            if (!created) return;
            try { Native.SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.Run(new PenguinApp());
            GC.KeepAlive(mutex);
        }
    }
}
