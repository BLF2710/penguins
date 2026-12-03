// Desktop Penguins - little cartoon penguins that drift onto your desktop
// (by umbrella, or tumbling), waddle along the taskbar and the tops of your
// windows, climb window sides, ride on each other's heads, greet each other,
// and get up to things: belly-slides, waving, naps, dances, hops, flights.
//
// Interact:  hover = they look at you, click = jump, drag/fling = throw them,
//            right-click = menu, shake a window = they fly off,
//            Ctrl+Alt+P = shoo them away for a minute (again = bring them back).
//
// Build (no extra installs needed on Windows 10/11), all on one line:
//   C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /out:DesktopPenguins.exe /r:C:\Windows\System32\WinMetadata\Windows.Foundation.winmd /r:C:\Windows\System32\WinMetadata\Windows.Media.winmd /r:C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Runtime.dll /r:C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Runtime.InteropServices.WindowsRuntime.dll DesktopPenguins.cs
// Run:  DesktopPenguins.exe [numberOfPenguins]     (default and minimum 6: the core six)
//       DesktopPenguins.exe --preview sheet.png    (save all frames to an image)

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
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public int biSize, biWidth, biHeight;
            public short biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        }

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int index);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bmi, uint usage,
            out IntPtr bits, IntPtr section, uint offset);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hWnd, int attr, out RECT r, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hWnd, int attr, out int v, int size);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hWnd, ref POINT pt);

        [StructLayout(LayoutKind.Sequential)] public struct LASTINPUTINFO { public int cbSize; public uint dwTime; }
        [DllImport("user32.dll")] public static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

        [StructLayout(LayoutKind.Sequential)]
        public struct GUITHREADINFO
        {
            public int cbSize, flags;
            public IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret;
            public RECT rcCaret;
        }
        [DllImport("user32.dll")] public static extern bool GetGUIThreadInfo(uint threadId, ref GUITHREADINFO info);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int cmd);
        [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int state);
    }

    // How loud the speakers are right now (0..1), from Windows' own audio meter.
    // Only the level is read: nothing is recorded or listened to.
    static class AudioMeter
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCom { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        }

        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioMeterInformation
        {
            [PreserveSig] int GetPeakValue(out float peak);
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int GetChannelCount(out int count);
            [PreserveSig] int SetMasterVolumeLevel(float level, IntPtr ctx);
            [PreserveSig] int SetMasterVolumeLevelScalar(float level, IntPtr ctx);
            [PreserveSig] int GetMasterVolumeLevel(out float level);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
            [PreserveSig] int SetChannelVolumeLevel(int ch, float level, IntPtr ctx);
            [PreserveSig] int SetChannelVolumeLevelScalar(int ch, float level, IntPtr ctx);
            [PreserveSig] int GetChannelVolumeLevel(int ch, out float level);
            [PreserveSig] int GetChannelVolumeLevelScalar(int ch, out float level);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, IntPtr ctx);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }

        static IAudioMeterInformation meter;
        static IAudioEndpointVolume volume;
        static int reopenAt;

        // Loudness of whatever is playing (0 when muted, silent or there's no sound device).
        public static float Level(int tick)
        {
            if (tick >= reopenAt)
            {   // every ~10 s pick up the current default device (headphones plugged in, etc.)
                reopenAt = tick + 330;
                Close();
                Open();
            }
            if (meter == null) return 0;
            try
            {
                float peak, vol;
                bool mute;
                if (meter.GetPeakValue(out peak) != 0) { Close(); return 0; }
                if (volume != null)
                {
                    if (volume.GetMute(out mute) == 0 && mute) return 0;
                    if (volume.GetMasterVolumeLevelScalar(out vol) == 0 && vol < 0.03f) return 0;
                }
                return peak;
            }
            catch { Close(); return 0; }
        }

        static void Open()
        {
            try
            {
                var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                IMMDevice dev;
                if (en.GetDefaultAudioEndpoint(0 /*render*/, 1 /*multimedia*/, out dev) != 0 || dev == null) return;
                object o;
                var iid = typeof(IAudioMeterInformation).GUID;
                if (dev.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) return;
                meter = (IAudioMeterInformation)o;
                iid = typeof(IAudioEndpointVolume).GUID;
                if (dev.Activate(ref iid, 23, IntPtr.Zero, out o) == 0) volume = (IAudioEndpointVolume)o;
            }
            catch { Close(); }
        }

        static void Close()
        {
            try { if (meter != null) Marshal.ReleaseComObject(meter); } catch { }
            try { if (volume != null) Marshal.ReleaseComObject(volume); } catch { }
            meter = null; volume = null;
        }
    }

    // Is a video / song playing? Windows' media controls know, even when you're muted.
    // Only each app's id and its play / pause state are read.
    static class MediaSessions
    {
        static object opObj, mgrObj;        // typed as object so this class still loads on Windows without the API
        static bool failed;

        // Is something from this app (by its process name) playing right now?
        public static bool Playing(string proc)
        {
            if (failed || string.IsNullOrEmpty(proc)) return false;
            try { return Query(proc); }
            catch { failed = true; return false; }   // older Windows without these controls: just use the sound
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static bool Query(string proc)
        {
            var mgr = mgrObj as Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
            if (mgr == null)
            {
                if (opObj == null) opObj = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                var op = (Windows.Foundation.IAsyncOperation<Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager>)opObj;
                if (op.Status == Windows.Foundation.AsyncStatus.Started) return false;     // still starting up
                if (op.Status != Windows.Foundation.AsyncStatus.Completed) { failed = true; return false; }
                mgr = op.GetResults();
                mgrObj = mgr;
            }
            foreach (var ses in mgr.GetSessions())
            {
                if (ses.GetPlaybackInfo().PlaybackStatus != Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) continue;
                string id = (ses.SourceAppUserModelId ?? "").ToLowerInvariant();
                if (id.Contains(proc) || (proc == "firefox" && id.Contains("308046b0af4a39cb"))) return true;   // Firefox's app id
            }
            return false;
        }
    }

    // ---------------------------------------------------------------- artwork

    static class Art
    {
        public const float Scale = 1.2f;              // overall penguin size (1 = the original small ones)
        public const int W = 53, H = 63;             // sprite window size in pixels (room for umbrella / Zs)
        public const int HeadH = 34;                  // feet-to-top-of-head height in pixels (for stacking)
        const float K = 0.24f * Scale;                // pixels per design unit
        const float DW = W / K, DH = H / K;           // canvas in design units
        const float PX = (DW - 150f) / 2f, PY = DH - 125f; // where the 150x125 penguin box sits (bottom centre)
        const int SS = 4;                             // supersampling factor

        public const int WalkA = 0, WalkB = 1, Stand = 2, ArmsUp = 3, FlyA = 4, FlyB = 5, WaveA = 6, WaveB = 7,
                         SleepA = 8, SleepB = 9, Slide = 10, Umbrella = 11, Spin90 = 12, Spin180 = 13, Spin270 = 14,
                         ClimbA = 15, ClimbB = 16, BuildA = 17, BuildB = 18, PullA = 19, PullB = 20,
                         YawnA = 21, YawnB = 22, SwayL = 23, SwayR = 24, TypeA = 25, TypeB = 26,
                         ShakeL = 27, ShakeR = 28, DiveA = 29, DiveB = 30, PlantA = 31, PlantB = 32,
                         DazedA = 33, DazedB = 34, PetA = 35, PetB = 36, Blink = 37, Tease = 38, EatA = 39, EatB = 40, SlideB = 41, Leap = 42, PoseA = 43, PoseB = 44,
                         SleepWalkA = 45, SleepWalkB = 46, Adjust = 47, Crouch = 48, GuitarA = 49, GuitarB = 50,
                         Nod = 51, Doze = 52, HumA = 53, HumB = 54, BalanceA = 55, BalanceB = 56, Stretch = 57, TapA = 58,
                         FluffA = 59, FluffB = 60, PillowA = 61, PillowB = 62, Grump = 63, GrumpA = 64, GrumpB = 65,
                         RepairA = 66, RepairB = 67, Back = 68, Attention = 69, Salute = 70, PatA = 71, PatB = 72,
                         TiptoeA = 73, TiptoeB = 74, JuggleA = 75, JuggleB = 76,
                         Sit = 77, SitBlink = 78, SitEatA = 79, SitEatB = 80, SitSleepA = 81, SitSleepB = 82, SitNod = 83,
                         FishA = 84, FishB = 85, FishTug = 86, FishSleep = 87, FishCatch = 88,
                         HugRunA = 89, HugRunB = 90, HugA = 91, HugB = 92, HugSqueeze = 93, HugSleep = 94,
                         ShiverA = 95, ShiverB = 96, SnugA = 97, SnugM = 98, SnugB = 99,
                         KnitA = 100, KnitB = 101, DrawA = 102, DrawB = 103,
                         FlagA = 104, FlagB = 105, FlagStand = 106,   // flipper up, a flag held high (like the umbrella)
                         StyleWalk = 107,                              // each of the twelve's own walk: two steps each (107-130)
                         PaintA = 131, PaintB = 132,                   // Doodle at her easel, brush in flipper
                         LungeA = 133, LungeB = 134, Flex = 135,       // Bolt warming up
                         AngelA = 136, AngelB = 137, Curtsy = 138,     // Pearl: on her back in the snow, flapping; a curtsy
                         SniffA = 139, SniffB = 140, DigA = 141, DigB = 142, BellyA = 143, BellyB = 144,   // Mochi foraging
                         SkateA = 145, SkateB = 146, SkateSpin = 147, SkateBow = 148,                            // Puddle on her ice rink
                         ScopeA = 149, ScopeB = 150, MapA = 151, MapB = 152, PointWay = 153,               // Bubbles charting a course
                         PourA = 154, PourB = 155, MugGive = 156, MugHold = 157, Sip = 158,               // Juniper's cocoa (and everyone's mugs)
                         ShowPage = 159,                                                                    // Doodle holding up a sketch
                         // Flipmas
                         Shove = 160, ShakeHandA = 161, ShakeHandB = 162, HangA = 163, HangB = 164, GiftHold = 165, CarryA = 166, CarryB = 167,
                         UnwrapA = 168, UnwrapB = 169, TangleA = 170, TangleB = 171, TangleFlat = 172, StarHold = 173, Steady = 174,
                         CarolA = 175, CarolB = 176, CookieA = 177, CookieB = 178, GiftHug = 179,
                         // ...each decorator's own: Wobble's coil of lights and his wrench; Waddles' garland; Juniper knitting stockings;
                         // Mochi hopping up with a cookie; Pearl draping her pearls; Pebble's slow reach; Doodle's long brush
                         LightsA = 180, LightsB = 181, WrenchUp = 182, GarlandA = 183, GarlandB = 184, GarlandToss = 185,
                         KnitRedA = 186, KnitRedB = 187, StockingUp = 188, CookieHopA = 189, CookieHopB = 190,
                         PearlDrapeA = 191, PearlDrapeB = 192, PebbleReachA = 193, PebbleReachB = 194, BrushA = 195, BrushB = 196;
        public const int Styles = 12;
        public const int Frames = 197;

        // ---- moods: the same face, feeling different things (only where the eyes are open)
        public const int Plain = 0, Happy = 1, Blush = 2, Grumpy = 3, Sad = 4, Surprised = 5, Sleepy = 6, Determined = 7,
                         Smug = 8, Bright = 9, Worried = 10, Soft = 11, Grin = 12, Moods = 13;
        static int mood;                // the mood being drawn by the current Render call
        public static bool MoodUsed;    // ...and whether that frame showed it (false: the face isn't an open-eyed one)

        // Their own walks, step A then step B: armL, armR, back foot x/y, front foot x/y, lean (degrees, + = forward)
        static readonly float[][] Gait = {
            new float[] { 4, 7, -2, -2, 2, 0, 7 },        new float[] { 7, 4, 2, 0, -2, -2, 7 },          // Pebble: a stooped shuffle
            new float[] { 30, 36, -3, -3, 3, 0, -8 },     new float[] { 36, 30, 3, 0, -3, -3, 8 },        // Waddles: a proper waddle
            new float[] { 48, 8, -5, -6, 4, 0, -10 },     new float[] { 6, 42, 2, 0, -3, -3, 6 },         // Wobble: tottering
            new float[] { 38, 38, -6, -5, 5, 0, 13 },     new float[] { 38, 38, 5, 0, -6, -5, 13 },       // Puddle: leaning in, flippers back
            new float[] { 4, 46, -5, -5, 4, 0, -5 },      new float[] { 40, 6, 4, 0, -5, -5, -3 },        // Ziggy: a swagger
            new float[] { 32, 32, -4, -8, 3, -3, 5 },     new float[] { 20, 20, 3, 0, -4, -2, 0 },        // Pip: skipping
            new float[] { 1, 1, -2, -11, 2, 0, -1 },      new float[] { 1, 1, 2, 0, -2, -11, -1 },        // Bubbles: a march, high steps
            new float[] { 16, 16, -2, -2, 2, 0, -3 },     new float[] { 16, 16, 2, 0, -2, -2, 3 },        // Juniper: small tidy steps
            new float[] { 2, 62, -7, -8, 6, 0, 11 },      new float[] { 62, 2, 6, 0, -7, -8, 11 },        // Bolt: jogging, pumping
            new float[] { -8, -8, -3, -6, 3, 0, -9 },     new float[] { -8, -8, 3, 0, -3, -6, -9 },       // Doodle: nose up, flippers tucked
            new float[] { 22, 26, -3, -4, 3, 0, -6 },     new float[] { 26, 22, 3, 0, -3, -4, 6 },        // Mochi: a bouncy roly-poly
            new float[] { 36, 36, -4, -8, 3, -3, -4 },    new float[] { 24, 24, 3, 0, -4, -2, 4 } };      // Pearl: skipping, swaying

        static void StyleWalkDraw(Graphics g, int s, int b)
        {
            var v = Gait[s * 2 + b];
            if (v[6] != 0) { g.TranslateTransform(75, 116); g.RotateTransform(v[6]); g.TranslateTransform(-75, -116); }
            Penguin(g, v[0], v[1], v[2], v[3], v[4], v[5], false);
        }

        // Bolt's, Pearl's and Mochi's own poses.
        static void OwnPose(Graphics g, int frame)
        {
            switch (frame)
            {
                case LungeA: AtFeet(g, 12); PenguinF(g, 70, 30, -18, 0, 15, -1, 0); break;                // a deep lunge forward
                case LungeB: AtFeet(g, -9); PenguinF(g, 30, 70, 15, -1, -18, 0, 0); break;                // ...and back, stretching
                case Flex:                                                                                  // ta-da: flippers up, chest out, facing you
                    AtFeet(g, 0); g.TranslateTransform(0, 2); PenguinF(g, 112, 112, -7, 0, 7, 0, 0, 0f, true);
                    using (var drop = new SolidBrush(Color.FromArgb(150, 200, 235)))
                    { g.FillEllipse(drop, 40, 6, 5, 7); g.FillEllipse(drop, 106, 10, 4, 6); }                // a bit of sweat
                    break;
                case AngelA: case AngelB:                                                                   // flat on her back, flapping
                {
                    bool up = frame == AngelA;
                    Rotated(g, DW / 2, DH - 30, -90);
                    PenguinF(g, up ? 150 : 50, up ? 150 : 50, up ? -10 : 0, 0, up ? 10 : 0, 0, 3, 0f, true);
                    break;
                }
                case Curtsy:                                                                                // a dip, flippers out low
                    AtFeet(g, 0); g.TranslateTransform(0, 7); PenguinF(g, 52, 52, -12, -1, 10, 0, 3, 0f, true); break;
                case SniffA: case SniffB:                                                                   // nose in the air, on tiptoe
                    AtFeet(g, -10); g.TranslateTransform(0, frame == SniffA ? -3 : -5);
                    PenguinF(g, 22, 22, -3, 3, 2, 3, 0);
                    if (frame == SniffB)
                        using (var w = new Pen(Color.FromArgb(200, 255, 255, 255), 2.2f))
                        { w.StartCap = w.EndCap = LineCap.Round; g.DrawArc(w, 112, 18, 10, 10, -60, 120); g.DrawArc(w, 118, 13, 14, 18, -60, 120); }
                    break;
                case DigA: case DigB:                                                                       // bent right over, digging
                    AtFeet(g, 34); PenguinF(g, frame == DigA ? 40 : 120, frame == DigA ? 120 : 40, -4, 0, 4, 0, 0);
                    if (frame == DigB)
                        using (var sn = new SolidBrush(Color.FromArgb(235, 245, 255)))
                        { g.FillEllipse(sn, 20, 60, 9, 8); g.FillEllipse(sn, 8, 44, 7, 6); g.FillEllipse(sn, 26, 34, 6, 5); }
                    break;
                case BellyA: case BellyB:                                                                   // sat down, patting a full tummy
                    SitAt(g, 0); PenguinF(g, 8, 10, 0, 0, 0, 0, 3); NearFlipper(g, frame == BellyA ? -34 : -18); break;
                case SkateA: case SkateB:                                                                   // gliding on one foot, flippers out
                    AtFeet(g, 9);
                    if (frame == SkateA) PenguinF(g, 98, 92, -22, -13, 0, 0, 0);
                    else PenguinF(g, 92, 98, 0, 0, -26, -12, 0);
                    break;
                case SkateSpin:                                                                             // up on one toe, flippers in, spinning
                    AtFeet(g, 0); PenguinF(g, 168, 168, -2, -7, 2, 0, 3, 0f, true);
                    using (var w = new Pen(Color.FromArgb(170, 200, 230, 255), 2.4f))
                    { w.StartCap = w.EndCap = LineCap.Round; g.DrawArc(w, 22, 60, 106, 36, 20, 140); g.DrawArc(w, 30, 78, 90, 30, 200, 120); }
                    break;
                case SkateBow:                                                                                   // a deep bow, flippers swept back
                    AtFeet(g, 24); PenguinF(g, 40, 14, -16, -5, 0, 0, 3); break;
                case ScopeA: case ScopeB:                                                                   // the brass spyglass up to one eye
                {
                    bool up = frame == ScopeB;
                    At(g); PenguinF(g, 10, 12, 0, 0, 0, 0, 0);
                    Spyglass(g, 86, 25, up ? -9 : 0);
                    NearFlipper(g, up ? 156 : 148);
                    break;
                }
                case MapA: case MapB:                                                                       // studying the map (or the map upside down)
                    At(g); PenguinF(g, 40, 40, 0, 0, 0, 0, 0);
                    NearFlipper(g, 78);
                    Chart(g, 82, 44, frame == MapB);
                    break;
                case PointWay:                                                                              // "THAT way!" - map rolled under a flipper
                    At(g); PenguinF(g, 12, 96, 0, 0, 0, 0, 0);
                    using (var paper = new SolidBrush(Color.FromArgb(236, 220, 180)))
                    using (var ed = new Pen(Color.FromArgb(160, 130, 80), 1.6f))
                    { g.FillRectangle(paper, 36, 66, 14, 30); g.DrawRectangle(ed, 36, 66, 14, 30); g.DrawEllipse(ed, 36, 63, 14, 6); }
                    break;
                case PourA: case PourB:                                                                     // pouring from the kettle into the mugs below
                {
                    bool b = frame == PourB;
                    At(g); PenguinF(g, 12, b ? 74 : 62, 0, 0, 0, 0, 3);
                    NearFlipper(g, b ? 74 : 62);
                    Kettle(g, b ? 128 : 124, b ? 66 : 62, b ? 38 : 24, b);
                    break;
                }
                case MugGive:                                                                               // "here you go"
                    At(g); PenguinF(g, 12, 92, 0, 0, 0, 0, 3); NearFlipper(g, 92); Mug(g, 116, 38, true); break;
                case MugHold:                                                                               // a warm mug, held close
                    At(g); PenguinF(g, 12, 34, 0, 0, 0, 0, 0); NearFlipper(g, 34); Mug(g, 82, 58, true); break;
                case Sip:                                                                                   // mmm
                    At(g); PenguinF(g, 12, 128, 0, 0, 0, 0, 3); NearFlipper(g, 128); Mug(g, 90, 20, false); break;
                case ShowPage:                                                                              // ta-da: the sketch held up high, facing you
                    At(g); PenguinF(g, 158, 158, -3, 0, 3, 0, 0, 0f, true); break;
                // ---- Flipmas
                case Shove:                                                                                 // both flippers in someone's back: go on...
                    AtFeet(g, 16); PenguinF(g, -40, 96, -14, 0, 6, 0, 0); NearFlipper(g, 96); break;
                case ShakeHandA: case ShakeHandB:                                                           // a flipper out, shaking on it
                {
                    float a = frame == ShakeHandA ? 100 : 84;
                    At(g); PenguinF(g, 12, a, 0, 0, 0, 0, 0); NearFlipper(g, a); break;
                }
                case HangA: case HangB:                                                                     // up on tiptoe, hanging something on the tree
                {
                    bool a = frame == HangA;
                    At(g); g.TranslateTransform(0, -3); PenguinF(g, 24, a ? 150 : 136, -2, 3, 2, 3, 0);
                    NearFlipper(g, a ? 150 : 136);
                    if (a) Bauble(g, 123, 26, Color.FromArgb(235, 60, 70));
                    else Sparkle(g, 136, 16, 7);
                    break;
                }
                case GiftHold:                                                                              // a present held out in front
                    At(g); PenguinF(g, -50, 72, 0, 0, 0, 0, 0); NearFlipper(g, 72); break;
                case CarryA:                                                                                // ...and carried along
                    At(g); PenguinF(g, -50, 70, -4, -5, 3, 0, 0); NearFlipper(g, 70); break;
                case CarryB:
                    At(g); PenguinF(g, -50, 70, 3, 0, -4, -5, 0); NearFlipper(g, 70); break;
                case UnwrapA: case UnwrapB:                                                                 // tearing into the paper
                {
                    bool a = frame == UnwrapA;
                    AtFeet(g, 8); PenguinF(g, -40, a ? 104 : 64, 0, 0, 0, 0, a ? 0 : 3); NearFlipper(g, a ? 104 : 64);
                    PaperBits(g, a);
                    break;
                }
                case TangleA: case TangleB:                                                                 // Wobble, all wound up in the lights
                    AtFeet(g, frame == TangleA ? -8 : 7); PenguinF(g, 4, 4, -4, 0, 4, 0, 0); WoundLights(g, false, false); break;
                case TangleFlat:                                                                            // ...and down he goes. Oh, they work!
                    At(g); ProneF(g, 118, 88, -6, 96, 108, 0, 1); WoundLights(g, true, true); break;
                case StarHold:                                                                              // the star, held up as high as it goes
                    At(g); PenguinF(g, 166, 166, -4, -3, 4, -3, 0, 0f, true); BigStar(g, 75, -12, 19, true); break;
                case Steady:                                                                                // holding the tree up (bravely)
                    AtFeet(g, 12); PenguinF(g, -30, 124, -7, 0, 5, 0, 0); NearFlipper(g, 124); break;
                case CarolA: case CarolB:                                                                   // singing from the songbook, swaying
                {
                    bool a = frame == CarolA;
                    AtFeet(g, a ? -5 : 5); PenguinF(g, -40, 64, 0, 0, 0, 0, a ? 0 : 3); NearFlipper(g, 64); Songbook(g, 124, 62);
                    break;
                }
                case CookieA:                                                                               // a gingerbread penguin... chomp
                    At(g); PenguinF(g, 12, 124, 0, 0, 0, 0, 0); NearFlipper(g, 124); Gingerbread(g, 116, 28, 1.7f, false); break;
                case CookieB:                                                                               // mmm (crumbs)
                    At(g); PenguinF(g, 12, 92, 0, 0, 0, 0, 3); NearFlipper(g, 92); Gingerbread(g, 136, 46, 1.7f, true); Crumbs(g); break;
                case GiftHug:                                                                               // holding it close: best present ever
                    At(g); PenguinF(g, -30, 38, 0, 0, 0, 0, 3); NearFlipper(g, 38); break;
                case LightsA: case LightsB:                                                                 // Wobble with an armful of lights, tottering
                {
                    bool a = frame == LightsA;
                    AtFeet(g, a ? -5 : 5); PenguinF(g, -30, 60, 0, 0, 0, 0, 0); LightCoil(g, a); NearFlipper(g, 60);
                    break;
                }
                case WrenchUp:                                                                              // the wrench, held up proudly
                    At(g); g.TranslateTransform(0, -3); PenguinF(g, 12, 160, -2, 3, 2, 3, 0); NearFlipper(g, 160);
                    Wrench(g, Hand(160), -20); Sparkle(g, 128, 4, 6); break;
                case GarlandA: case GarlandB:                                                               // Waddles swinging the fish garland, skipping-rope style
                {
                    bool a = frame == GarlandA;
                    At(g); PenguinF(g, -20, a ? 80 : 112, 0, 0, 0, 0, 3);
                    var l = HandL(-20); var r = Hand(a ? 80 : 112);
                    BeadLoop(g, l, a ? new PointF(80, 128) : new PointF(110, 120), a ? new PointF(130, 120) : new PointF(160, 96), r);
                    NearFlipper(g, a ? 80 : 112);
                    break;
                }
                case GarlandToss:                                                                           // ...and up it goes
                    At(g); PenguinF(g, 150, 150, -3, -2, 3, -2, 0, 0f, true);
                    BeadLoop(g, new PointF(28, 6), new PointF(48, -20), new PointF(102, -20), new PointF(122, 6));
                    Sparkle(g, 75, -10, 6); break;
                case KnitRedA: case KnitRedB:                                                               // Juniper knitting a stocking: click, click...
                    At(g); PenguinF(g, 12, frame == KnitRedA ? 44 : 50, 0, 0, 0, 0, 3); KnitStocking(g, frame - KnitRedA); break;
                case StockingUp:                                                                            // ...one done: held up high (whose is it?)
                    At(g); PenguinF(g, 12, 160, 0, 0, 0, 0, 0); NearFlipper(g, 160);
                    Stocking(g, Hand(160).X - 6, Hand(160).Y - 2, 1.6f); Sparkle(g, 132, 16, 6); break;
                case CookieHopA:                                                                            // Mochi, crouched for a hop, cookie held up
                    AtFeet(g, 8); g.TranslateTransform(0, 3); PenguinF(g, 20, 110, -3, 0, 3, 0, 0); NearFlipper(g, 110);
                    Gingerbread(g, Hand(110).X + 2, Hand(110).Y - 5, 1.5f, false); break;
                case CookieHopB:                                                                            // ...and up! (to the top branch, nearly)
                    At(g); g.TranslateTransform(0, -11); PenguinF(g, 20, 162, -4, -6, 4, -6, 3); NearFlipper(g, 162);
                    Gingerbread(g, Hand(162).X + 2, Hand(162).Y - 6, 1.5f, false); Sparkle(g, 140, 6, 5); break;
                case PearlDrapeA: case PearlDrapeB:                                                         // Pearl with her pearls held up between both flippers, swaying
                {
                    bool a = frame == PearlDrapeA;
                    float al = a ? 150 : 128, ar = a ? 128 : 150;
                    At(g); PenguinF(g, al, ar, -3, 0, 3, 0, 3, 0f, true);
                    var l = HandL(al); var r = Hand(ar);
                    PearlLoop(g, l, new PointF(l.X + 22, 66), new PointF(r.X - 22, 66), r);
                    NearFlipper(g, ar);
                    break;
                }
                case PebbleReachA: case PebbleReachB:                                                       // Pebble, stooped, reaching up ever so slowly with his moon
                {
                    float a = frame == PebbleReachA ? 112 : 120;
                    AtFeet(g, 8); PenguinF(g, 4, a, -2, -2, 2, 0, 3); NearFlipper(g, a);
                    MoonOrnament(g, Hand(a).X + 3, Hand(a).Y - 6, 3.4f); break;
                }
                case BrushA: case BrushB:                                                                   // Doodle with her palette and a long brush, dabbing
                {
                    bool a = frame == BrushA;
                    float ar = a ? 104 : 124;
                    At(g); PenguinF(g, -30, ar, 0, 0, 0, 0, a ? 0 : 3);
                    Palette(g, HandL(-30));
                    NearFlipper(g, ar);
                    LongBrush(g, Hand(ar), ar, !a);
                    break;
                }
            }
        }

        // ---- Flipmas bits
        // where a flipper ends up (penguin-box units): the near one at angle a from hanging down, and the far one
        static PointF Hand(float a) { double r = a * Math.PI / 180; return new PointF(100 + 38 * (float)Math.Sin(r), 54 + 38 * (float)Math.Cos(r)); }
        static PointF HandL(float a) { double r = a * Math.PI / 180; return new PointF(50 - 38 * (float)Math.Sin(r), 54 + 38 * (float)Math.Cos(r)); }

        // An armful of fairy lights: a tangle of wire and bulbs, a strand dangling to the floor
        static void LightCoil(Graphics g, bool a)
        {
            using (var wire = new Pen(Color.FromArgb(40, 95, 55), 2.4f))
            {
                g.DrawEllipse(wire, 96, 66, 34, 22); g.DrawEllipse(wire, 102, 62, 28, 26); g.DrawEllipse(wire, 92, 72, 36, 18);
                g.DrawBezier(wire, 124, 88, 132, 100, a ? 128 : 140, 108, a ? 136 : 150, 122);
            }
            float[][] bs = { new float[] { 98, 74 }, new float[] { 112, 64 }, new float[] { 128, 70 }, new float[] { 104, 88 }, new float[] { 122, 90 }, new float[] { 114, 78 } };
            for (int i = 0; i < bs.Length; i++) Bulb(g, bs[i][0], bs[i][1], 7f, BulbCols[i % 5], false);
            Bulb(g, a ? 131 : 141, 104, 7f, BulbCols[3], false);
            Bulb(g, a ? 136 : 150, 118, 7f, BulbCols[1], false);
        }

        // Wobble's wrench, held at p (tilted)
        static void Wrench(Graphics g, PointF p, float tilt)
        {
            var st = g.Save(); g.TranslateTransform(p.X, p.Y); g.RotateTransform(tilt);
            using (var steel = new LinearGradientBrush(new RectangleF(-8, -30, 16, 34), Color.FromArgb(235, 240, 248), Color.FromArgb(130, 140, 155), 0f))
            using (var e = new Pen(Color.FromArgb(80, 85, 100), 1.2f))
            {
                g.FillRectangle(steel, -2.6f, -22, 5.2f, 24); g.DrawRectangle(e, -2.6f, -22, 5.2f, 24);
                g.FillEllipse(steel, -7, -33, 14, 13); g.DrawEllipse(e, -7, -33, 14, 13);
            }
            using (var gap = new SolidBrush(Color.FromArgb(70, 75, 90))) g.FillRectangle(gap, -2.2f, -34, 4.4f, 7);    // the jaw
            g.Restore(st);
        }

        // A loop of Waddles' garland from a to b: red beads, and little fish hanging off it
        static void BeadLoop(Graphics g, PointF a, PointF c1, PointF c2, PointF b)
        {
            var r = new[] { a, c1, c2, b };
            using (var bead = new SolidBrush(Color.FromArgb(215, 40, 50)))
            using (var hi = new SolidBrush(Color.FromArgb(255, 170, 170)))
                for (int i = 0; i <= 26; i++)
                {
                    var p = Bez(r, i / 26f);
                    g.FillEllipse(bead, p.X - 2.6f, p.Y - 2.6f, 5.2f, 5.2f);
                    g.FillEllipse(hi, p.X - 1.4f, p.Y - 1.8f, 1.8f, 1.5f);
                }
            for (int i = 1; i <= 3; i++)
            {
                var p = Bez(r, i / 4f);
                Fish(g, p.X, p.Y + 8, 90 + (i % 2 == 0 ? 12 : -12), 14);
            }
        }

        // One knitted stocking (red, white cuff), its top-left at (x, y)
        public static void Stocking(Graphics g, float x, float y, float k)
        {
            var st = g.Save(); g.TranslateTransform(x, y); g.ScaleTransform(k, k);
            using (var b = new SolidBrush(Color.FromArgb(220, 50, 55)))
            using (var e = new Pen(Color.FromArgb(130, 20, 30), 0.8f))
            {
                g.FillRectangle(b, 0, 2, 8, 12); g.FillEllipse(b, -0.5f, 9, 13, 7);
                g.DrawLine(e, 0, 2, 0, 12); g.DrawArc(e, -0.5f, 9, 13, 7, 90, 270);
            }
            using (var row = new Pen(Color.FromArgb(255, 220, 220), 0.9f)) { g.DrawLine(row, 1, 7, 7, 7); g.DrawLine(row, 1, 10, 7, 10); }
            using (var cuff = new SolidBrush(Color.FromArgb(250, 250, 252))) g.FillRectangle(cuff, -1, -1, 10, 4);
            g.Restore(st);
        }

        // Juniper's needles over a red stocking in the making, the red ball of yarn at her feet
        static void KnitStocking(Graphics g, int k)
        {
            Stocking(g, 120, 50, 1.7f);
            using (var yarn = new Pen(Color.FromArgb(220, 50, 55), 2f)) g.DrawBezier(yarn, 124, 86, 126, 100, 134, 94, 136, 102);
            var ball = new RectangleF(126, 98, 22, 20);
            using (var wool = new SolidBrush(Color.FromArgb(225, 60, 65))) g.FillEllipse(wool, ball);
            using (var line = new Pen(Color.FromArgb(150, 25, 35), 1.2f)) { g.DrawArc(line, ball.X + 3, ball.Y + 3, 16, 14, 200, 140); g.DrawArc(line, ball.X + 4, ball.Y + 6, 13, 12, 20, 140); }
            float o = k == 0 ? 0 : 3;
            using (var needle = new Pen(Color.FromArgb(240, 200, 110), 3.2f))
            {
                needle.StartCap = needle.EndCap = LineCap.Round;
                g.DrawLine(needle, 104 + o, 54, 140 - o, 80);
                g.DrawLine(needle, 142 - o, 54, 106 + o, 80);
            }
            NearFlipper(g, k == 0 ? 52 : 46);
        }

        // Pearl's string of pearls, from a to b
        static void PearlLoop(Graphics g, PointF a, PointF c1, PointF c2, PointF b)
        {
            var r = new[] { a, c1, c2, b };
            using (var sh = new SolidBrush(Color.FromArgb(120, 120, 150)))
            using (var pearl = new SolidBrush(Color.FromArgb(250, 238, 215)))
            using (var hi = new SolidBrush(Color.White))
                for (int i = 0; i <= 22; i++)
                {
                    var p = Bez(r, i / 22f);
                    g.FillEllipse(sh, p.X - 3.4f, p.Y - 3.2f, 6.8f, 6.8f);
                    g.FillEllipse(pearl, p.X - 2.7f, p.Y - 3, 5.2f, 5.2f);
                    g.FillEllipse(hi, p.X - 1.6f, p.Y - 2.2f, 1.6f, 1.4f);
                }
            Sparkle(g, (a.X + b.X) / 2, 74, 5);
        }

        // Pebble's ornament: a sleepy crescent moon in a little nightcap
        static void MoonOrnament(Graphics g, float x, float y, float k)
        {
            var st = g.Save(); g.TranslateTransform(x, y); g.ScaleTransform(k, k);
            using (var th = new Pen(Color.FromArgb(200, 200, 210), 0.5f)) g.DrawLine(th, 0, -4, 0, -1);
            using (var moon = new GraphicsPath())
            using (var bite = new GraphicsPath())
            {
                moon.AddEllipse(-3.5f, -1, 7, 7); bite.AddEllipse(-1, -2, 6, 6);
                using (var rg = new Region(moon)) { rg.Exclude(bite); using (var m = new SolidBrush(Color.FromArgb(250, 220, 100))) g.FillRegion(m, rg); }
            }
            using (var cap = new SolidBrush(Color.FromArgb(70, 100, 200))) g.FillPolygon(cap, new[] { new PointF(-3, 1.5f), new PointF(0, -0.5f), new PointF(-4.5f, -2) });
            g.Restore(st);
        }

        // Doodle's palette, held low in the far flipper
        static void Palette(Graphics g, PointF p)
        {
            var r = new RectangleF(p.X - 16, p.Y - 8, 30, 17);
            using (var wood = new SolidBrush(Color.FromArgb(225, 190, 135))) g.FillEllipse(wood, r);
            using (var e = new Pen(Color.FromArgb(150, 110, 60), 1.2f)) g.DrawEllipse(e, r);
            Color[] cs = { Color.FromArgb(240, 110, 180), Color.FromArgb(80, 140, 230), Color.FromArgb(250, 210, 60), Color.FromArgb(90, 200, 120) };
            for (int i = 0; i < 4; i++) using (var b = new SolidBrush(cs[i])) g.FillEllipse(b, r.X + 4 + i * 6, r.Y + 3 + (i % 2) * 5, 5, 4.5f);
        }

        // ...and her long brush, out from the near flipper, pink on the tip (flick: a few spatters flying)
        static void LongBrush(Graphics g, PointF h, float a, bool flick)
        {
            double r = a * Math.PI / 180 + 0.35;
            float ex = h.X + 40 * (float)Math.Sin(r), ey = h.Y + 40 * (float)Math.Cos(r);
            using (var stick = new Pen(Color.FromArgb(150, 100, 55), 3.2f)) { stick.StartCap = stick.EndCap = LineCap.Round; g.DrawLine(stick, h.X - 6 * (float)Math.Sin(r), h.Y - 6 * (float)Math.Cos(r), ex, ey); }
            using (var dab = new SolidBrush(Color.FromArgb(240, 110, 180))) g.FillEllipse(dab, ex - 4, ey - 4, 8, 8);
            if (flick)
            {
                Color[] cs = { Color.FromArgb(240, 110, 180), Color.FromArgb(80, 140, 230), Color.FromArgb(250, 210, 60) };
                for (int i = 0; i < 3; i++) using (var b = new SolidBrush(cs[i])) g.FillEllipse(b, ex + 6 + i * 4, ey - 8 + i * 6, 3.4f, 3.4f);
            }
        }

        public static Color Tint(Color c, int d) { return Color.FromArgb(c.A, Math.Max(0, Math.Min(255, c.R + d)), Math.Max(0, Math.Min(255, c.G + d)), Math.Max(0, Math.Min(255, c.B + d))); }

        // A glass bauble centred on (x, y), radius 6.5, with a gold cap
        public static void Bauble(Graphics g, float x, float y, Color c)
        {
            using (var b = new LinearGradientBrush(new RectangleF(x - 7, y - 7, 14, 14), Tint(c, 70), Tint(c, -50), 60f)) g.FillEllipse(b, x - 6.5f, y - 6.5f, 13, 13);
            using (var e = new Pen(Tint(c, -90), 1.2f)) g.DrawEllipse(e, x - 6.5f, y - 6.5f, 13, 13);
            using (var cap = new SolidBrush(Color.FromArgb(235, 195, 70))) g.FillRectangle(cap, x - 2.5f, y - 9, 5, 3.5f);
            using (var sh = new SolidBrush(Color.FromArgb(210, 255, 255, 255))) g.FillEllipse(sh, x - 3.8f, y - 4.2f, 3.6f, 2.6f);
        }

        // The big gold star for the top of the tree
        public static void BigStar(Graphics g, float cx, float cy, float r, bool glow)
        {
            var pts = new PointF[10];
            for (int i = 0; i < 10; i++)
            {
                double a = -Math.PI / 2 + i * Math.PI / 5; float rr = i % 2 == 0 ? r : r * 0.46f;
                pts[i] = new PointF(cx + rr * (float)Math.Cos(a), cy + rr * (float)Math.Sin(a));
            }
            if (glow)
            {
                using (var gl = new SolidBrush(Color.FromArgb(55, 255, 235, 140))) g.FillEllipse(gl, cx - r * 1.6f, cy - r * 1.6f, r * 3.2f, r * 3.2f);
                using (var gl = new SolidBrush(Color.FromArgb(70, 255, 245, 170))) g.FillEllipse(gl, cx - r * 1.15f, cy - r * 1.15f, r * 2.3f, r * 2.3f);
            }
            using (var b = new LinearGradientBrush(new RectangleF(cx - r, cy - r, 2 * r, 2 * r), Color.FromArgb(255, 248, 170), Color.FromArgb(240, 165, 20), 90f)) g.FillPolygon(b, pts);
            using (var e = new Pen(Color.FromArgb(175, 110, 10), Math.Max(0.5f, r * 0.08f))) { e.LineJoin = LineJoin.Round; g.DrawPolygon(e, pts); }
            using (var sh = new SolidBrush(Color.FromArgb(230, 255, 255, 240))) g.FillEllipse(sh, cx - r * 0.34f, cy - r * 0.5f, r * 0.32f, r * 0.24f);
        }

        // A four-pointed twinkle
        public static void Sparkle(Graphics g, float x, float y, float s)
        {
            float k = s * 0.22f;
            using (var b = new SolidBrush(Color.FromArgb(235, 255, 250, 205)))
                g.FillPolygon(b, new[] { new PointF(x, y - s), new PointF(x + k, y - k), new PointF(x + s, y), new PointF(x + k, y + k),
                                         new PointF(x, y + s), new PointF(x - k, y + k), new PointF(x - s, y), new PointF(x - k, y - k) });
        }

        public static readonly Color[] BulbCols = { Color.FromArgb(255, 70, 70), Color.FromArgb(255, 205, 50), Color.FromArgb(70, 215, 105), Color.FromArgb(75, 155, 255), Color.FromArgb(255, 115, 205) };

        // A fairy-light bulb hanging at (x, y); lit: glowing
        public static void Bulb(Graphics g, float x, float y, float s, Color c, bool lit)
        {
            if (lit)
            {
                using (var gl = new SolidBrush(Color.FromArgb(60, c))) g.FillEllipse(gl, x - s * 1.7f, y - s * 1.1f, s * 3.4f, s * 3.4f);
                using (var gl = new SolidBrush(Color.FromArgb(90, c))) g.FillEllipse(gl, x - s * 1.1f, y - s * 0.5f, s * 2.2f, s * 2.2f);
            }
            var cc = lit ? Tint(c, 40) : Color.FromArgb(c.R / 2 + 50, c.G / 2 + 50, c.B / 2 + 50);
            using (var b = new SolidBrush(cc)) g.FillEllipse(b, x - s * 0.55f, y - s * 0.1f, s * 1.1f, s * 1.5f);
            using (var sock = new SolidBrush(Color.FromArgb(35, 75, 45))) g.FillRectangle(sock, x - s * 0.35f, y - s * 0.5f, s * 0.7f, s * 0.5f);
            if (lit) using (var h = new SolidBrush(Color.FromArgb(235, 255, 255, 255))) g.FillEllipse(h, x - s * 0.22f, y + s * 0.2f, s * 0.36f, s * 0.5f);
        }

        public static PointF Bez(PointF[] r, float t)
        {
            float u = 1 - t;
            return new PointF(u * u * u * r[0].X + 3 * u * u * t * r[1].X + 3 * u * t * t * r[2].X + t * t * t * r[3].X,
                              u * u * u * r[0].Y + 3 * u * u * t * r[1].Y + 3 * u * t * t * r[2].Y + t * t * t * r[3].Y);
        }

        // Wobble, wrapped round and round in fairy lights
        static void WoundLights(Graphics g, bool lit, bool flat)
        {
            PointF[][] runs = flat
                ? new[] { new[] { new PointF(20, 98), new PointF(54, 82), new PointF(86, 112), new PointF(126, 94) },
                          new[] { new PointF(28, 114), new PointF(62, 100), new PointF(94, 124), new PointF(134, 110) } }
                : new[] { new[] { new PointF(38, 44), new PointF(68, 76), new PointF(98, 48), new PointF(114, 62) },
                          new[] { new PointF(36, 72), new PointF(66, 102), new PointF(96, 74), new PointF(114, 90) },
                          new[] { new PointF(42, 98), new PointF(70, 120), new PointF(96, 98), new PointF(110, 110) } };
            using (var wire = new Pen(Color.FromArgb(40, 95, 55), 2.4f))
            {
                foreach (var r in runs) g.DrawBezier(wire, r[0], r[1], r[2], r[3]);
                if (!flat) g.DrawBezier(wire, 114, 90, 130, 96, 122, 110, 136, 122);              // a loose end trailing
                else g.DrawBezier(wire, 134, 110, 146, 104, 150, 116, 160, 112);
            }
            int k = 0;
            foreach (var r in runs)
                for (int i = 1; i < 6; i++) { var p = Bez(r, i / 6f); Bulb(g, p.X, p.Y + 2, 6f, BulbCols[(k++) % 5], lit); }
            if (!flat) Bulb(g, 134, 122, 6f, BulbCols[k % 5], lit);
            if (lit) { Sparkle(g, 50, 70, 7); Sparkle(g, 140, 84, 6); }
        }

        // Scraps of wrapping paper flying off
        static void PaperBits(Graphics g, bool a)
        {
            var bits = a ? new[] { new PointF(134, 42), new PointF(148, 62), new PointF(122, 22) }
                         : new[] { new PointF(142, 30), new PointF(114, 10), new PointF(152, 50), new PointF(130, 2) };
            Color[] cs = { Color.FromArgb(220, 50, 60), Color.FromArgb(60, 170, 90), Color.FromArgb(245, 200, 60), Color.FromArgb(70, 160, 220) };
            for (int i = 0; i < bits.Length; i++)
            {
                var st = g.Save(); g.TranslateTransform(bits[i].X, bits[i].Y); g.RotateTransform(i * 47 + (a ? 10 : 35));
                using (var b = new SolidBrush(cs[i % 4])) g.FillRectangle(b, -5, -3.5f, 10, 7);
                using (var e = new Pen(Color.FromArgb(150, 80, 50, 50), 0.9f)) g.DrawRectangle(e, -5, -3.5f, 10, 7);
                using (var rib = new Pen(Color.FromArgb(250, 240, 200), 1.2f)) g.DrawLine(rib, -5, 0, 5, 0);
                g.Restore(st);
            }
        }

        // An open red songbook, a few notes in it
        public static void Songbook(Graphics g, float x, float y)
        {
            var st = g.Save(); g.TranslateTransform(x, y); g.RotateTransform(-16);
            using (var cov = new SolidBrush(Color.FromArgb(185, 35, 45))) g.FillRectangle(cov, -17, -12, 34, 22);
            using (var pg = new SolidBrush(Color.FromArgb(252, 248, 236))) { g.FillRectangle(pg, -15.5f, -10.5f, 14.5f, 18.5f); g.FillRectangle(pg, 1, -10.5f, 14.5f, 18.5f); }
            using (var ln = new Pen(Color.FromArgb(140, 130, 120), 0.9f))
                for (int i = 0; i < 3; i++) { g.DrawLine(ln, -13, -5 + i * 5, -3, -5 + i * 5); g.DrawLine(ln, 3, -5 + i * 5, 13, -5 + i * 5); }
            using (var n = new SolidBrush(Color.FromArgb(40, 40, 50))) { g.FillEllipse(n, -11, -6.5f, 3.4f, 2.6f); g.FillEllipse(n, -6, -1.5f, 3.4f, 2.6f); g.FillEllipse(n, 6, -6.5f, 3.4f, 2.6f); }
            using (var gold = new Pen(Color.FromArgb(235, 190, 70), 1.4f)) g.DrawLine(gold, 0, -12, 0, 10);
            g.Restore(st);
        }

        // A gingerbread penguin (bitten: the head's gone)
        public static void Gingerbread(Graphics g, float x, float y, float s, bool bitten)
        {
            var st = g.Save(); g.TranslateTransform(x, y); g.ScaleTransform(s, s);
            using (var b = new SolidBrush(Color.FromArgb(198, 128, 62)))
            using (var e = new Pen(Color.FromArgb(125, 72, 28), 0.9f))
            {
                g.FillEllipse(b, -9.5f, -4, 6, 4); g.FillEllipse(b, 3.5f, -4, 6, 4);       // flippers
                g.FillEllipse(b, -5, 4, 4.5f, 4); g.FillEllipse(b, 0.5f, 4, 4.5f, 4);       // feet
                g.FillEllipse(b, -5, -5, 10, 11); g.DrawEllipse(e, -5, -5, 10, 11);         // tummy
                if (!bitten) { g.FillEllipse(b, -4.5f, -12, 9, 9); g.DrawEllipse(e, -4.5f, -12, 9, 9); }
            }
            using (var ic = new Pen(Color.White, 0.9f))
            {
                if (!bitten) { g.DrawEllipse(ic, -2.4f, -9.2f, 1, 1); g.DrawEllipse(ic, 1.4f, -9.2f, 1, 1); }
                g.DrawArc(ic, -3, -3, 6, 6, 20, 140);
            }
            using (var dot = new SolidBrush(Color.FromArgb(220, 50, 60))) { g.FillEllipse(dot, -1, -1, 2, 2); g.FillEllipse(dot, -1, 2.2f, 2, 2); }
            if (bitten) using (var bite = new SolidBrush(Color.FromArgb(150, 92, 45))) for (int i = 0; i < 3; i++) g.FillEllipse(bite, -4.5f + i * 3, -6.5f, 3, 3);
            g.Restore(st);
        }

        static void Crumbs(Graphics g)
        {
            using (var b = new SolidBrush(Color.FromArgb(198, 128, 62)))
            { g.FillEllipse(b, 112, 58, 3, 3); g.FillEllipse(b, 120, 76, 2.5f, 2.5f); g.FillEllipse(b, 108, 90, 3, 3); g.FillEllipse(b, 126, 98, 2.5f, 2.5f); }
        }

        // A Santa hat, flopping over to the back, with a fluffy band and bobble
        static void SantaHat(Graphics g, float cx, float fd)
        {
            using (var crown = new GraphicsPath())
            using (var flop = new GraphicsPath())
            {
                crown.AddBezier(cx - 26, 13, cx - 27, -8, cx - 8, -22, cx + 8, -17);
                crown.AddBezier(cx + 8, -17, cx + 20, -12, cx + 26, -1, cx + 25, 12);
                crown.CloseFigure();
                flop.AddBezier(cx - 4, -21, cx - 22, -25, cx - 38, -17, cx - 45, -1);
                flop.AddBezier(cx - 45, -1, cx - 36, -9, cx - 24, -12, cx - 14, -6);
                flop.CloseFigure();
                using (var b = new LinearGradientBrush(new RectangleF(cx - 46, -27, 74, 42), Color.FromArgb(242, 72, 70), Color.FromArgb(160, 18, 30), 90f))
                { g.FillPath(b, flop); g.FillPath(b, crown); }
                using (var e = new Pen(Color.FromArgb(110, 12, 20), 1.6f)) { g.DrawPath(e, flop); g.DrawPath(e, crown); }
            }
            using (var fur = new SolidBrush(Color.FromArgb(250, 250, 252)))
            using (var shade = new Pen(Color.FromArgb(200, 205, 215), 1.1f))
            {
                g.FillEllipse(fur, cx - 29, 4, 58, 14);
                for (int i = 0; i < 6; i++) g.FillEllipse(fur, cx - 28 + i * 9.4f, 2.5f + (i % 2) * 1.5f, 10, 10);
                g.DrawArc(shade, cx - 29, 4, 58, 14, 20, 140);
                g.FillEllipse(fur, cx - 51, -8, 13, 13);                                     // bobble
                g.DrawArc(shade, cx - 51, -8, 13, 13, 0, 180);
            }
        }

        // A copper kettle, its body centred on (x, y), tipped forward by `tilt`; pouring: a stream from the spout
        static void Kettle(Graphics g, float x, float y, float tilt, bool pouring)
        {
            var st = g.Save();
            g.TranslateTransform(x, y); g.RotateTransform(tilt); g.ScaleTransform(1.55f, 1.55f);
            using (var cu = new LinearGradientBrush(new RectangleF(-11, -9, 22, 18), Color.FromArgb(235, 150, 90), Color.FromArgb(150, 70, 35), 90f))
            {
                g.FillEllipse(cu, -11, -8, 22, 17);
                g.FillPolygon(cu, new[] { new PointF(8, -1), new PointF(19, -7), new PointF(20, -5), new PointF(10, 4) });   // spout
            }
            using (var rim = new Pen(Color.FromArgb(110, 50, 25), 1.6f))
            {
                g.DrawEllipse(rim, -11, -8, 22, 17);
                g.DrawArc(rim, -8, -15, 16, 14, 180, 180);                                                         // handle
            }
            using (var knob = new SolidBrush(Color.FromArgb(60, 40, 30))) g.FillEllipse(knob, -2.5f, -11, 5, 4);
            g.Restore(st);
            if (pouring)
                using (var cocoa = new Pen(Color.FromArgb(200, 120, 70, 40), 2.4f))
                {
                    double a = tilt * Math.PI / 180;
                    float sx = x + 1.55f * (float)(19.5 * Math.Cos(a) + 6 * Math.Sin(a)), sy = y + 1.55f * (float)(19.5 * Math.Sin(a) - 6 * Math.Cos(a));
                    g.DrawBezier(cocoa, sx, sy, sx + 4, sy + 6, sx + 5, sy + 30, sx + 4, 124);
                }
        }

        // A teal mug of cocoa with a marshmallow, its top-left at (x, y); steam: a wisp or two above
        static void Mug(Graphics g, float x0, float y0, bool steam)
        {
            var st = g.Save();
            g.TranslateTransform(x0, y0); g.ScaleTransform(1.5f, 1.5f);
            float x = 0, y = 0;
            using (var body = new LinearGradientBrush(new RectangleF(x, y, 16, 16), Color.FromArgb(95, 200, 195), Color.FromArgb(40, 130, 132), 0f))
                g.FillRectangle(body, x, y, 14, 15);
            using (var rim = new Pen(Color.FromArgb(30, 95, 98), 1.6f))
            {
                g.DrawRectangle(rim, x, y, 14, 15);
                g.DrawArc(rim, x + 11, y + 3, 8, 8, -90, 180);                                                 // the handle
            }
            using (var cocoa = new SolidBrush(Color.FromArgb(120, 70, 40))) g.FillRectangle(cocoa, x + 1, y + 1, 12.5f, 3);
            using (var mm = new SolidBrush(Color.FromArgb(255, 246, 240))) g.FillRectangle(mm, x + 4, y - 0.5f, 5, 3.5f);
            if (steam)
                using (var w = new Pen(Color.FromArgb(150, 255, 255, 255), 1.6f))
                {
                    w.StartCap = w.EndCap = LineCap.Round;
                    g.DrawBezier(w, x + 4, y - 3, x + 1, y - 7, x + 7, y - 9, x + 4, y - 14);
                    g.DrawBezier(w, x + 10, y - 3, x + 7, y - 8, x + 13, y - 10, x + 10, y - 15);
                }
            g.Restore(st);
        }

        // Bubbles' brass spyglass, the eyepiece at (x, y), tilted by `angle` (negative = up)
        static void Spyglass(Graphics g, float x, float y, float angle)
        {
            var st = g.Save();
            g.TranslateTransform(x, y); g.RotateTransform(angle);
            var tube = new[] { new PointF(0, -3.5f), new PointF(46, -6.5f), new PointF(46, 6.5f), new PointF(0, 3.5f) };
            using (var b = new LinearGradientBrush(new RectangleF(0, -7, 46, 14), Color.FromArgb(250, 215, 120), Color.FromArgb(160, 110, 35), 90f))
                g.FillPolygon(b, tube);
            using (var rim = new Pen(Color.FromArgb(110, 70, 20), 1.8f))
            {
                g.DrawPolygon(rim, tube);
                g.DrawLine(rim, 15, -4.6f, 15, 4.6f); g.DrawLine(rim, 30, -5.6f, 30, 5.6f);
            }
            using (var lens = new SolidBrush(Color.FromArgb(150, 200, 235))) g.FillEllipse(lens, 43.5f, -6, 5, 12);
            g.Restore(st);
        }

        // The Floppers' map: a coastline, a dotted way, a red X... and a compass that shows which way up it is.
        static void Chart(Graphics g, float x, float y, bool upsideDown)
        {
            var st = g.Save();
            g.TranslateTransform(x + 24, y + 20); g.RotateTransform(upsideDown ? 186 : -6); g.TranslateTransform(-24, -20);
            using (var paper = new SolidBrush(Color.FromArgb(240, 226, 188))) g.FillRectangle(paper, 0, 0, 48, 40);
            using (var ed = new Pen(Color.FromArgb(160, 130, 80), 1.8f)) g.DrawRectangle(ed, 0, 0, 48, 40);
            using (var sea = new Pen(Color.FromArgb(90, 150, 200), 1.8f))
                g.DrawBezier(sea, 4, 30, 14, 22, 22, 36, 44, 26);
            using (var way = new Pen(Color.FromArgb(120, 90, 50), 1.6f) { DashStyle = DashStyle.Dot })
                g.DrawBezier(way, 16, 18, 22, 10, 28, 22, 36, 12);
            using (var red = new Pen(Color.FromArgb(220, 40, 40), 2.4f))
            { g.DrawLine(red, 33, 9, 39, 15); g.DrawLine(red, 39, 9, 33, 15); }
            using (var n = new SolidBrush(Color.FromArgb(220, 40, 40))) g.FillPolygon(n, new[] { new PointF(9, 2), new PointF(13.5f, 12), new PointF(4.5f, 12) });   // north, up
            using (var s2 = new SolidBrush(Color.FromArgb(120, 90, 50))) g.FillPolygon(s2, new[] { new PointF(4.5f, 12), new PointF(13.5f, 12), new PointF(9, 21) });
            g.Restore(st);
        }

        // At the easel: front flipper out toward the canvas, a brush in it (b: the stroke up / down)
        static void PaintDraw(Graphics g, int b)
        {
            float a = b == 0 ? 74 : 92;
            PenguinF(g, 12, a, 0, 0, 0, 0, 0);
            double r = a * Math.PI / 180;
            float tx = 100 + 38 * (float)Math.Sin(r), ty = 54 + 38 * (float)Math.Cos(r);
            float ex = tx + 22 * (float)Math.Sin(r + 0.5), ey = ty + 22 * (float)Math.Cos(r + 0.5) - 6;
            using (var stick = new Pen(Color.FromArgb(150, 100, 55), 3.2f)) { stick.StartCap = stick.EndCap = LineCap.Round; g.DrawLine(stick, tx - 4, ty + 2, ex, ey); }
            using (var dab = new SolidBrush(Color.FromArgb(70, 130, 215))) g.FillEllipse(dab, ex - 3.5f, ey - 3.5f, 7, 7);
        }
        public const float HoleX = 160;               // where the fishing line meets the ice (penguin-box units)

        // Accessories (one sprite set each): 0 = none.
        public const int NoOutfit = 0, Nightcap = 1, Scarf = 2, HardHat = 3, Goggles = 4, Headphones = 5, Propeller = 6,
                         PropB = 7, PropC = 8,          // Pip's propeller mid-spin (edge-on blur / blades swapped)
                         GogglesDown = 9,               // Puddle, goggles over the eyes for a slide
                         HatTilt = 10,                  // Wobble, hard hat knocked askew
                         PipScarf = 11, PipScarfB = 12, PipScarfC = 13,   // Pip in Waddles' scarf (each propeller phase)
                         // the Floppers, the rival family next door (all wear the family's snowflake pin)
                         SailorCap = 14, Shawl = 15, Sweatband = 16, Beret = 17, Bow = 18, EggShell = 19,
                         FamBare = 20,                  // one of the Waddlers with nothing on (Waddles, scarf lent to Pip): still wears the fish pin
                         BubScarf = 21,                 // Bubbles in his sailor cap and the teal scarf Juniper knitted him
                         Festive = 22,                  // ...+22: the same in a Santa hat (Flipmas)
                         Outfits = 44, BaseOutfits = 7; // the variants are drawn on first use
        public const float SmallScale = 0.8f;         // Pip, the little brother, is drawn at this size
        static int outfit;     // the accessory being drawn by the current Render call
        static bool scarf;     // ...and whether a scarf goes with it
        static bool tealScarf; // ...Juniper's knitting (teal) rather than Waddles' (red)
        static bool sitting;   // sat down on the ground: body lowered, feet poking out in front
        static bool santa;     // Flipmas: a Santa hat instead of the usual
        static bool pin;       // a Flopper: the family's snowflake pin on the chest
        static bool fishPin;   // one of the Waddlers: their red fish pin
        static bool HasHat() { return santa || (outfit != NoOutfit && outfit != Scarf && outfit != Shawl && outfit != FamBare); }
        static bool SmallOutfit(int o) { return o == Propeller || o == PropB || o == PropC || o == EggShell; }

        // Sleep frames contain "z" letters, which shouldn't be mirrored.
        public static bool Mirrorable(int f) { return f != SleepA && f != SleepB; }

        // Rendered facing right; mirror for left.
        public static Bitmap Render(int frame, int accessory = NoOutfit, int faceMood = 0)
        {
            mood = faceMood; MoodUsed = false;
            bool festive = accessory >= Festive;
            if (festive) accessory -= Festive;
            bool pipScarf = accessory >= PipScarf && accessory <= PipScarfC;
            tealScarf = accessory == BubScarf;
            scarf = accessory == Scarf || pipScarf || tealScarf;
            outfit = pipScarf ? Propeller + (accessory - PipScarf) : tealScarf ? SailorCap : accessory;
            pin = (accessory >= SailorCap && accessory <= EggShell) || tealScarf;
            fishPin = (accessory >= Nightcap && accessory <= PipScarfC) || accessory == FamBare;
            santa = festive && outfit != Propeller && outfit != PropB && outfit != PropC;    // (Pip keeps his propeller: he needs it)
            sitting = false;
            using (var big = new Bitmap(Zoom.Px(W) * SS, Zoom.Px(H) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * K * Zoom.Z, SS * K * Zoom.Z);
                    if (SmallOutfit(outfit))
                    {   // the little ones (Pip, Pearl): same drawing, shrunk about the feet
                        g.TranslateTransform(DW / 2, DH - 2);
                        g.ScaleTransform(SmallScale, SmallScale);
                        g.TranslateTransform(-DW / 2, -(DH - 2));
                    }
                    if (frame >= StyleWalk && frame < StyleWalk + Styles * 2) { At(g); StyleWalkDraw(g, (frame - StyleWalk) / 2, (frame - StyleWalk) % 2); }
                    else if (frame == PaintA || frame == PaintB) { At(g); PaintDraw(g, frame - PaintA); }
                    else if (frame >= LungeA && frame <= BrushB) OwnPose(g, frame);
                    else switch (frame)
                    {
                        case WalkA:   At(g); Penguin(g, 8, 20, -4, -5, 3, 0, false); break;
                        case WalkB:   At(g); Penguin(g, 20, 8, 3, 0, -4, -5, false); break;
                        case Stand:   At(g); Penguin(g, 12, 12, 0, 0, 0, 0, false); break;
                        case FlagA:   At(g); Penguin(g, 8, 176, -4, -5, 3, 0, false); break;
                        case FlagB:   At(g); Penguin(g, 20, 176, 3, 0, -4, -5, false); break;
                        case FlagStand: At(g); Penguin(g, 12, 176, 0, 0, 0, 0, false); break;
                        case ArmsUp:  At(g); Penguin(g, 150, 150, -4, -3, 4, -3, false); break;
                        case FlyA:    At(g); Penguin(g, 100, 100, -2, -2, 2, -2, false); break;
                        case FlyB:    At(g); Penguin(g, 65, 65, -2, -2, 2, -2, false); break;
                        case WaveA:   At(g); Penguin(g, 12, 155, 0, 0, 0, 0, false); break;
                        case WaveB:   At(g); Penguin(g, 12, 115, 0, 0, 0, 0, false); break;
                        case SleepA:  At(g); Penguin(g, 6, 6, 0, 0, 0, 0, true); Zs(g, false); break;
                        case SleepB:  At(g); Penguin(g, 6, 6, 0, 0, 0, 0, true); Zs(g, true); break;
                        // belly slide: flat on the tummy, chin up, flippers swept back
                        case Slide:   At(g); ProneF(g, 118, 88, -6, 96, 108, 0, 0); break;
                        case SlideB:  At(g); ProneF(g, 118, 87, -6, 91, 113, 4, 0); break;
                        // leapfrog: leaning into the jump, flippers out, feet kicked back
                        case Leap:    AtFeet(g, 24); PenguinF(g, 128, 128, -12, -6, -6, -10, 0); break;
                        // posing for a screenshot: facing the camera, waving / "ta-da!"
                        case PoseA:   At(g); PenguinF(g, 14, 152, 0, 0, 0, 0, 0, 0f, true); break;
                        case PoseB:   At(g); PenguinF(g, 140, 140, -3, -2, 3, -2, 3, 0f, true); break;
                        // Pebble sleepwalking: eyes shut, flippers out in front, slow shuffling steps
                        case SleepWalkA: At(g); PenguinF(g, -55, 86, -4, -5, 3, 0, 1); break;
                        case SleepWalkB: At(g); PenguinF(g, -55, 78, 3, 0, -4, -5, 1); break;
                        // a flipper up to the head: goggles down / hat back on
                        case Adjust:  At(g); PenguinF(g, 12, 172, 0, 0, 0, 0, 0); break;
                        // crouched, ready to launch into a slide
                        case Crouch:  AtFeet(g, 20); PenguinF(g, 48, -10, -3, 0, 4, 0, 0); break;
                        // Ziggy's guitar solo: leaning back, eyes shut, strumming
                        case GuitarA: AtFeet(g, -7);  PenguinF(g, 115, 0, -2, 0, 3, 0, 3); Guitar(g, 12); break;
                        case GuitarB: AtFeet(g, -12); PenguinF(g, 120, 0, -2, 0, 3, -4, 3); Guitar(g, 34); break;
                        // nodding along (to the music in Ziggy's headphones)
                        case Nod:     AtFeet(g, 7); PenguinF(g, 14, 14, 0, 0, 0, 0, 3); break;
                        // Pebble nodding off on his feet
                        case Doze:    AtFeet(g, 10); PenguinF(g, 4, 4, 0, 0, 0, 0, 1); break;
                        // Waddles humming to herself, swaying gently
                        case HumA:    AtFeet(g, -4); PenguinF(g, 26, 18, 0, 0, 0, 0, 3); break;
                        case HumB:    AtFeet(g, 4);  PenguinF(g, 18, 26, 0, 0, 0, 0, 3); break;
                        // Wobble trying to keep his balance on one foot
                        case BalanceA: AtFeet(g, -11); PenguinF(g, 100, 62, 0, -4, 0, 0, 0); break;
                        case BalanceB: AtFeet(g, 11);  PenguinF(g, 62, 100, 0, 0, 0, -4, 0); break;
                        // Puddle's big stretch
                        case Stretch: AtFeet(g, -6); PenguinF(g, 172, 172, -2, 0, 2, 0, 3); break;
                        // Ziggy tapping his foot
                        case TapA:    At(g); PenguinF(g, 14, 14, 0, 0, 6, -8, 0); break;
                        // Pebble fluffing his pillow... and fast asleep on it
                        case FluffA:  AtFeet(g, 5); PenguinF(g, 20, 0, 0, 0, 0, 0, 3); Pillow(g, 117, 72, 42, 26, -8); NearFlipper(g, 72); break;
                        case FluffB:  AtFeet(g, 9); PenguinF(g, 20, 0, 0, 0, 0, 0, 3); Pillow(g, 120, 70, 46, 21, 6); NearFlipper(g, 96); break;
                        case PillowA: At(g); Pillow(g, 138, 110, 48, 22, 0); ProneF(g, 116, 89, 14, 100, 112, 0, 1); break;
                        case PillowB: At(g); Pillow(g, 138, 110, 48, 22, 0); ProneF(g, 116, 90, 16, 97, 115, 1, 1); break;
                        // Pebble, not a morning penguin: heavy lids, a frown, a slouch
                        case Grump:   At(g); PenguinF(g, 4, 4, 0, 0, 0, 0, 5); break;
                        case GrumpA:  AtFeet(g, 5); PenguinF(g, 6, 16, -4, -5, 3, 0, 5); break;
                        case GrumpB:  AtFeet(g, 5); PenguinF(g, 16, 6, 3, 0, -4, -5, 5); break;
                        // Wobble and his wrench: up... clank!
                        case RepairA: AtFeet(g, 12); PenguinF(g, 22, 0, -2, 0, 4, 0, 0); Tool(g, 150, 230, false); break;
                        case RepairB: AtFeet(g, 18); PenguinF(g, 22, 0, -2, 0, 4, 0, 0); Tool(g, 62, 10, true); break;
                        // seen from behind (turning round, twirling)
                        case Back:    At(g); BackF(g); break;
                        // standing to attention / saluting, facing front
                        case Attention: At(g); PenguinF(g, 3, 3, 1, 0, -1, 0, 0, 0f, true); break;
                        case Salute:  At(g); PenguinF(g, 3, 0, 1, 0, -1, 0, 0, 0f, true); NearFlipper(g, 205); break;
                        // Ziggy patting Pip on the head
                        case PatA:    At(g); PenguinF(g, 12, 122, 0, 0, 0, 0, 3); break;
                        case PatB:    At(g); PenguinF(g, 12, 136, 0, 0, 0, 0, 3); break;
                        // tiptoeing: up on the toes, flippers raised, very quiet
                        case TiptoeA: At(g); g.TranslateTransform(0, -5); PenguinF(g, 112, 128, -3, 5, 2, 2, 0); break;
                        case TiptoeB: At(g); g.TranslateTransform(0, -5); PenguinF(g, 112, 128, 2, 2, -3, 5, 0); break;
                        // Wobble fumbling the fish he was thrown: whoa... whoa...
                        case JuggleA: At(g); PenguinF(g, 150, 125, -4, -3, 4, -3, 0); Fish(g, 96, -12, -60, 40); break;
                        // sitting down: watching a video, at the dinner table, listening to music
                        case Sit:       SitAt(g, 0); PenguinF(g, 10, 10, 0, 0, 0, 0, 0); break;
                        case SitBlink:  SitAt(g, 0); PenguinF(g, 10, 10, 0, 0, 0, 0, 1); break;
                        case SitEatA:   SitAt(g, 0); PenguinF(g, 14, 95, 0, 0, 0, 0, 0); Fish(g, 104, 50, -145, 44); break;
                        case SitEatB:   SitAt(g, -8); PenguinF(g, 26, 40, 0, 0, 0, 0, 3); Fish(g, 86, 30, 105, 34); break;
                        case SitSleepA: SitAt(g, 7); PenguinF(g, 6, 6, 0, 0, 0, 0, 1); break;
                        case SitSleepB: SitAt(g, 9); PenguinF(g, 6, 6, 0, 0, 0, 0, 1); break;
                        case SitNod:    SitAt(g, 7); PenguinF(g, 14, 14, 0, 0, 0, 0, 3); break;
                        // ice fishing: sat by the hole, rod out... a bite! ...got one!
                        case FishA:     SitAt(g, 0); PenguinF(g, 10, 0, 0, 0, 0, 0, 0); Rod(g, 112, 161, 12, 0); break;
                        case FishB:     SitAt(g, 0); PenguinF(g, 10, 0, 0, 0, 0, 0, 0); Rod(g, 108, 161, 17, 4); break;
                        case FishTug:   SitAt(g, -6); PenguinF(g, 30, 0, 0, 0, 0, 0, 0); Rod(g, 128, 150, 30, 16); break;
                        case FishSleep: SitAt(g, 6); PenguinF(g, 6, 0, 0, 0, 0, 0, 1); Rod(g, 96, 160, 44, 3); break;
                        case FishCatch: At(g); PenguinF(g, 140, 0, -4, -3, 4, -3, 3); Fish(g, 116, -10, -95, 50); NearFlipper(g, 162); break;
                        // group hug: running in with flippers wide open... cuddled in, swaying... squeeeeze!
                        case HugRunA:    AtFeet(g, 9);  PenguinF(g, 118, 128, -4, -5, 3, 0, 0); break;
                        case HugRunB:    AtFeet(g, 9);  PenguinF(g, 108, 120, 3, 0, -4, -5, 0); break;
                        case HugA:       AtFeet(g, 7);  PenguinF(g, 20, 0, 0, 0, 0, 0, 3); NearFlipper(g, 82); break;
                        case HugB:       AtFeet(g, 11); PenguinF(g, 20, 0, 0, 0, 0, 0, 3); NearFlipper(g, 90); break;
                        case HugSqueeze: AtFeet(g, 16); PenguinF(g, 24, 0, 0, 0, 0, 0, 3); NearFlipper(g, 72); BubbleArt.HeartAt(g, 96, -8, 2.4f, Color.FromArgb(240, 70, 100)); break;
                        case HugSleep:   AtFeet(g, 9);  PenguinF(g, 20, 0, 0, 0, 0, 0, 1); NearFlipper(g, 80); break;
                        // family huddle: brrr, hugging myself on the cold outside... snug in the middle, swaying together
                        case ShiverA:    At(g); g.TranslateTransform(-1.8f, 0); Shiver(g); break;
                        case ShiverB:    At(g); g.TranslateTransform(1.8f, 0);  Shiver(g); break;
                        case SnugA:      AtFeet(g, -4); PenguinF(g, 8, 4, 0, 0, 0, 0, 3); break;
                        case SnugM:      AtFeet(g, 2);  PenguinF(g, 6, 4, 0, 0, 0, 0, 3); break;
                        case SnugB:      AtFeet(g, 8);  PenguinF(g, 4, 6, 0, 0, 0, 0, 3); break;
                        // Juniper knitting: click, click...
                        case KnitA:      At(g); PenguinF(g, 12, 44, 0, 0, 0, 0, 3); Knitting(g, 0); break;
                        case KnitB:      At(g); PenguinF(g, 12, 50, 0, 0, 0, 0, 3); Knitting(g, 1); break;
                        // Doodle sketching on her pad (secretly, mostly)
                        case DrawA:      At(g); PenguinF(g, 12, 40, 0, 0, 0, 0, 0); Sketchpad(g, 0); break;
                        case DrawB:      At(g); PenguinF(g, 12, 40, 0, 0, 0, 0, 0); Sketchpad(g, 1); break;
                        case JuggleB: At(g); PenguinF(g, 125, 155, -3, 0, 3, -4, 0); Fish(g, 58, -22, 170, 40); break;
                        case Umbrella:
                            At(g); UmbrellaShape(g, 104);
                            Penguin(g, 22, 176, -3, -2, 3, -2, false); break;
                        case Spin90:  Rotated(g, DW / 2, PY + 62.5f, 90);  Penguin(g, 150, 150, -4, -3, 4, -3, false); break;
                        case Spin180: Rotated(g, DW / 2, PY + 62.5f, 180); Penguin(g, 150, 150, -4, -3, 4, -3, false); break;
                        case Spin270: Rotated(g, DW / 2, PY + 62.5f, 270); Penguin(g, 150, 150, -4, -3, 4, -3, false); break;
                        case ClimbA:  At(g); Penguin(g, 40, 168, 3, 0, -2, -8, false); break;
                        case ClimbB:  At(g); Penguin(g, 168, 40, 3, -8, -2, 0, false); break;
                        case BuildA:  AtFeet(g, 9);   PenguinF(g, 30, 55, -2, 0, 4, 0, 0); break;    // patting snow
                        case BuildB:  AtFeet(g, 9);   PenguinF(g, 45, 88, -2, 0, 4, 0, 0); break;
                        case PullA:   AtFeet(g, -16); PenguinF(g, 70, 82, 6, 0, -2, 0, 0); break;    // leaning back on a rope
                        case PullB:   AtFeet(g, -22); PenguinF(g, 76, 88, 8, 0, -4, 0, 0); break;
                        case YawnA:   At(g); PenguinF(g, 22, 22, 0, 0, 0, 0, 2); break;
                        case YawnB:   At(g); PenguinF(g, 165, 165, -3, -2, 3, -2, 2); break;        // big stretch
                        case SwayL:   AtFeet(g, -14); PenguinF(g, 150, 150, -4, -3, 4, -3, 0); break;
                        case TypeA:   AtFeet(g, 6); PenguinF(g, 30, 80, 0, 0, 0, 0, 0); break;      // tapping along
                        case TypeB:   AtFeet(g, 6); PenguinF(g, 62, 48, 0, 0, 0, 0, 0); break;
                        case ShakeL:  At(g); PenguinF(g, 14, 14, 0, 0, 0, 0, 0, -1f); break;          // head shake "no"
                        case ShakeR:  At(g); PenguinF(g, 14, 14, 0, 0, 0, 0, 0, 1f); break;
                        // nose-dive: head first, flippers flapping
                        case DiveA:   At(g); Tilt(g, 75, 42, 62, 68, 92); ProneF(g, 118, 86, -10, 150, 60, 7, 0); break;
                        case DiveB:   At(g); Tilt(g, 75, 42, 62, 68, 92); ProneF(g, 118, 86, -10, 112, 98, -7, 0); break;
                        // faceplant: a belly-flop, face in the ground, feet wiggling
                        case PlantA:  At(g); ProneF(g, 120, 101, 38, 150, 200, 16, 1); break;   // splat: flat on the tummy, face in the snow
                        case PlantB:  At(g); ProneF(g, 120, 101, 38, 118, 218, 2, 1); break;    // ...feet and flippers flailing
                        // dazed: wobbling, with stars circling the head
                        case DazedA:  AtFeet(g, -5); PenguinF(g, 18, 10, 0, 0, 0, 0, 0); Stars(g, 0); break;
                        case DazedB:  AtFeet(g, 5);  PenguinF(g, 10, 18, 0, 0, 0, 0, 0); Stars(g, 60); break;
                        // being petted: eyes shut, nuzzling forward into the cursor
                        case PetA:    AtFeet(g, 7);  PenguinF(g, 28, 40, 0, 0, 0, 0, 3); break;
                        case PetB:    AtFeet(g, 12); PenguinF(g, 34, 52, 0, 0, 0, 0, 3); break;
                        // lost the staring contest: blinked
                        case Blink:   At(g); PenguinF(g, 12, 12, 0, 0, 0, 0, 1); break;
                        // teasing a sibling: squinty eyes, tongue out
                        case Tease:   AtFeet(g, 4); PenguinF(g, 24, 24, 0, 0, 0, 0, 4); break;
                        // dinner: holding a fish up to the beak... then gulping it down, tail first
                        case EatA:    At(g); PenguinF(g, 14, 95, 0, 0, 0, 0, 0); Fish(g, 104, 50, -145, 44); break;
                        case EatB:    AtFeet(g, -10); PenguinF(g, 26, 40, 0, 0, 0, 0, 3); Fish(g, 86, 30, 105, 34); break;
                        default:      AtFeet(g, 14);  PenguinF(g, 150, 150, -4, -3, 4, -3, 0); break; // SwayR
                    }
                }
                var small = new Bitmap(Zoom.Px(W), Zoom.Px(H), PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(small))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    g.DrawImage(big, new Rectangle(0, 0, Zoom.Px(W), Zoom.Px(H)));
                }
                return small;
            }
        }

        static void At(Graphics g) { g.TranslateTransform(PX, PY); }

        // Sitting: the whole penguin lowered onto its bottom (leaning by `angle`); PenguinF puts the feet out front.
        static void SitAt(Graphics g, float angle)
        {
            AtFeet(g, angle);
            g.TranslateTransform(0, 13);
            sitting = true;
        }

        // Rotate by `angle` about (cx, cy), and move that point to (tx, ty).
        static void Tilt(Graphics g, float tx, float ty, float angle, float cx, float cy)
        {
            g.TranslateTransform(tx, ty);
            g.RotateTransform(angle);
            g.TranslateTransform(-cx, -cy);
        }

        // A red acoustic guitar held across the tummy, neck up and back, with the strumming flipper on top.
        static void Guitar(Graphics g, float strum)
        {
            var st = g.Save();
            g.TranslateTransform(84, 94);
            g.RotateTransform(28);
            using (var neck = new SolidBrush(Color.FromArgb(125, 80, 40))) g.FillRectangle(neck, -64, -3, 44, 6);
            using (var head = new SolidBrush(Color.FromArgb(55, 38, 26))) g.FillRectangle(head, -76, -5, 13, 10);
            using (var peg = new SolidBrush(Color.FromArgb(230, 220, 190)))
                for (int i = 0; i < 3; i++) { g.FillEllipse(peg, -74 + i * 4, -8, 3, 3); g.FillEllipse(peg, -74 + i * 4, 5, 3, 3); }
            using (var b = new LinearGradientBrush(new RectangleF(-30, -16, 50, 32), Color.FromArgb(240, 70, 60), Color.FromArgb(150, 20, 30), 90f))
            {
                g.FillEllipse(b, -14, -15, 33, 30);
                g.FillEllipse(b, -29, -11, 22, 22);
            }
            using (var edge = new Pen(Color.FromArgb(90, 15, 20), 1.6f))
            {
                g.DrawArc(edge, -14, -15, 33, 30, -70, 140);
                g.DrawArc(edge, -29, -11, 22, 22, 110, 140);
            }
            using (var hole = new SolidBrush(Color.FromArgb(45, 22, 15))) g.FillEllipse(hole, -13, -5, 10, 10);
            using (var bridge = new SolidBrush(Color.FromArgb(60, 35, 20))) g.FillRectangle(bridge, 7, -5, 3, 10);
            using (var str = new Pen(Color.FromArgb(235, 235, 215), 0.9f))
            {
                g.DrawLine(str, -64, -1.6f, 8, -1.6f);
                g.DrawLine(str, -64, 1.6f, 8, 1.6f);
            }
            g.Restore(st);
            using (var rim = new Pen(Color.FromArgb(95, 95, 108), 3f))
            using (var black = new SolidBrush(Color.FromArgb(18, 18, 22)))
                Flipper(g, 99, 56, strum, black, rim);
        }

        // A flipper drawn on top of everything else (holding something, saluting).
        // Two needles clicking away over a bit of teal knitting, the ball of yarn at her feet.
        static void Knitting(Graphics g, int k)
        {
            var piece = new RectangleF(108, 66, 28, 20);
            using (var wool = new SolidBrush(Color.FromArgb(70, 170, 165)))
            using (var row = new Pen(Color.FromArgb(150, 230, 225), 1.2f))
            {
                g.FillRectangle(wool, piece);
                for (int i = 0; i < 4; i++) g.DrawLine(row, piece.X + 1, piece.Y + 3 + i * 5, piece.Right - 1, piece.Y + 3 + i * 5);
            }
            using (var yarn = new Pen(Color.FromArgb(70, 170, 165), 2f))
                g.DrawBezier(yarn, 124, 86, 126, 100, 134, 94, 136, 102);
            var ball = new RectangleF(126, 98, 22, 20);
            using (var wool = new SolidBrush(Color.FromArgb(80, 185, 180))) g.FillEllipse(wool, ball);
            using (var line = new Pen(Color.FromArgb(40, 120, 118), 1.2f))
            {
                g.DrawArc(line, ball.X + 3, ball.Y + 3, 16, 14, 200, 140);
                g.DrawArc(line, ball.X + 4, ball.Y + 6, 13, 12, 20, 140);
            }
            float o = k == 0 ? 0 : 3;
            using (var needle = new Pen(Color.FromArgb(240, 200, 110), 3.2f))
            {
                needle.StartCap = needle.EndCap = LineCap.Round;
                g.DrawLine(needle, 104 + o, 54, 140 - o, 80);
                g.DrawLine(needle, 142 - o, 54, 106 + o, 80);
            }
            NearFlipper(g, k == 0 ? 52 : 46);
        }

        // A sketchpad held up in front, pencil scribbling away.
        static void Sketchpad(Graphics g, int k)
        {
            var st = g.Save();
            g.TranslateTransform(122, 66);
            g.RotateTransform(-8);
            var pad = new RectangleF(-15, -18, 30, 36);
            using (var cover = new SolidBrush(Color.FromArgb(150, 85, 200))) g.FillRectangle(cover, pad.X - 2, pad.Y - 2, pad.Width + 4, pad.Height + 4);
            using (var paper = new SolidBrush(Color.FromArgb(252, 250, 240))) g.FillRectangle(paper, pad);
            using (var ink = new Pen(Color.FromArgb(70, 70, 90), 1.6f))
            {   // a little doodle of a snowman
                g.DrawEllipse(ink, -5, -12, 10, 10);
                g.DrawEllipse(ink, -8, -3, 16, 15);
                if (k == 1) g.DrawLine(ink, -11, 2, 11, -1);
            }
            g.Restore(st);
            using (var pencil = new Pen(Color.FromArgb(245, 195, 50), 3f))
            {
                pencil.StartCap = pencil.EndCap = LineCap.Round;
                float o = k == 0 ? 0 : 4;
                g.DrawLine(pencil, 112 + o, 76 - o, 124 + o, 62 - o);
            }
            NearFlipper(g, 48);
        }

        // The Floppers' family pin: a little snowflake badge.
        static void Pin(Graphics g, float x, float y)
        {
            using (var disc = new SolidBrush(Color.FromArgb(45, 125, 215)))
            using (var rim = new Pen(Color.FromArgb(25, 70, 140), 1.6f))
            {
                g.FillEllipse(disc, x - 8, y - 8, 16, 16);
                g.DrawEllipse(rim, x - 8, y - 8, 16, 16);
            }
            using (var arm = new Pen(Color.White, 2f))
            {
                arm.StartCap = arm.EndCap = LineCap.Round;
                for (int k = 0; k < 3; k++)
                {
                    double a = k * Math.PI / 3 + Math.PI / 2;
                    float dx = (float)Math.Cos(a) * 5.2f, dy = (float)Math.Sin(a) * 5.2f;
                    g.DrawLine(arm, x - dx, y - dy, x + dx, y + dy);
                }
            }
        }

        // The Waddlers' badge: a little red fish with a gold rim, swimming forward.
        static void FishPin(Graphics g, float x, float y)
        {   // (big and simple: at sprite size the details vanish, so it's all shape)
            x += 2;
            var tail = new[] { new PointF(x - 6, y), new PointF(x - 16, y - 8.5f), new PointF(x - 13, y), new PointF(x - 16, y + 8.5f) };
            var body = new RectangleF(x - 9, y - 7.5f, 21, 15);
            using (var red = new SolidBrush(Color.FromArgb(230, 50, 45)))
            using (var rim = new Pen(Color.FromArgb(120, 15, 20), 2.2f))
            {
                rim.LineJoin = LineJoin.Round;
                g.FillPolygon(red, tail); g.DrawPolygon(rim, tail);
                g.FillEllipse(red, body); g.DrawEllipse(rim, body);
                g.FillPolygon(red, tail);                                       // (tail over the body's outline: one fish)
            }
            using (var shine = new SolidBrush(Color.FromArgb(255, 140, 120))) g.FillEllipse(shine, x - 4, y - 5, 9, 4);
            using (var eye = new SolidBrush(Color.White)) g.FillEllipse(eye, x + 4, y - 4, 5.5f, 5.5f);
            using (var dot = new SolidBrush(Color.FromArgb(20, 20, 25))) g.FillEllipse(dot, x + 6, y - 2.6f, 3, 3);
        }

        // Juniper's knitted shawl over the shoulders, with a little fringe.
        static void ShawlWear(Graphics g, float cx, float fd)
        {
            var drape = new[] { new PointF(cx - 33, 47), new PointF(cx + 33, 47), new PointF(cx + 31, 60),
                                new PointF(cx + 4 + fd, 82), new PointF(cx - 31, 60) };
            using (var b = new LinearGradientBrush(new RectangleF(cx - 34, 44, 68, 40), Color.FromArgb(90, 190, 185), Color.FromArgb(40, 125, 125), 90f))
                g.FillPolygon(b, drape);
            using (var knit = new Pen(Color.FromArgb(170, 235, 230), 1.3f))
            {
                g.DrawLine(knit, cx - 26, 54, cx + 26, 54);
                g.DrawLine(knit, cx - 18, 62, cx + 20, 62);
                g.DrawLine(knit, cx - 8, 70, cx + 12, 70);
            }
            using (var edge = new Pen(Color.FromArgb(30, 95, 95), 1.4f)) g.DrawPolygon(edge, drape);
            using (var fringe = new Pen(Color.FromArgb(60, 150, 148), 1.5f))
                for (int i = 0; i < 4; i++)
                    g.DrawLine(fringe, cx - 2 + fd + i * 3, 80 - i * 2, cx - 2 + fd + i * 3, 86 - i * 2);
            using (var pinB = new SolidBrush(Color.FromArgb(240, 200, 90))) g.FillEllipse(pinB, cx + 8 + fd, 47, 6, 6);   // a little brooch
        }

        static void Neck(Graphics g, float cx, float fd)
        {
            if (scarf) NeckWear(g, cx, fd);
            if (outfit == Shawl) ShawlWear(g, cx, fd);
        }

        // The Floppers' headgear. Returns false for anything else.
        static bool FrostWear(Graphics g, float cx, float fd)
        {
            switch (outfit)
            {
                case SailorCap:
                {   // Captain Bubbles: white cap, navy band, black peak, gold anchor badge
                    var crown = new RectangleF(cx - 25, -7, 52, 18);
                    using (var w = new LinearGradientBrush(crown, Color.White, Color.FromArgb(210, 215, 225), 90f)) g.FillEllipse(w, crown);
                    using (var edge = new Pen(Color.FromArgb(120, 125, 140), 1.4f)) g.DrawEllipse(edge, crown);
                    using (var navy = new SolidBrush(Color.FromArgb(35, 45, 95))) g.FillRectangle(navy, cx - 22, 3, 44, 9);
                    using (var peak = new SolidBrush(Color.FromArgb(25, 25, 30))) g.FillEllipse(peak, cx + 2 + fd, 8, 28, 8);
                    using (var gold = new SolidBrush(Color.FromArgb(245, 200, 60))) g.FillEllipse(gold, cx - 3 + fd * 0.5f, -3, 8, 8);
                    using (var anchor = new Pen(Color.FromArgb(35, 45, 95), 1.2f))
                    {
                        float ax = cx + 1 + fd * 0.5f;
                        g.DrawLine(anchor, ax, -2, ax, 4);
                        g.DrawArc(anchor, ax - 2.5f, 0, 5, 4, 0, 180);
                    }
                    return true;
                }
                case Sweatband:
                {   // Bolt: red sweatband with a white stripe, ends flicking out behind
                    using (var red = new SolidBrush(Color.FromArgb(225, 45, 50)))
                    {
                        g.FillPolygon(red, new[] { new PointF(cx - 24, 14), new PointF(cx - 38, 8), new PointF(cx - 36, 16) });
                        g.FillPolygon(red, new[] { new PointF(cx - 24, 18), new PointF(cx - 36, 22), new PointF(cx - 33, 27) });
                        g.FillRectangle(red, cx - 25, 11, 50, 10);
                    }
                    using (var white = new SolidBrush(Color.FromArgb(250, 250, 250))) g.FillRectangle(white, cx - 25, 14.5f, 50, 3);
                    using (var edge = new Pen(Color.FromArgb(140, 20, 25), 1.2f)) g.DrawRectangle(edge, cx - 25, 11, 50, 10);
                    return true;
                }
                case Beret:
                {   // Doodle: a purple beret worn at an arty angle, with its little stalk
                    var st = g.Save();
                    g.TranslateTransform(cx - 4, 4);
                    g.RotateTransform(-12);
                    var cap = new RectangleF(-27, -12, 52, 20);
                    using (var b = new LinearGradientBrush(cap, Color.FromArgb(160, 85, 200), Color.FromArgb(95, 40, 135), 90f)) g.FillEllipse(b, cap);
                    using (var edge = new Pen(Color.FromArgb(60, 25, 90), 1.4f)) g.DrawEllipse(edge, cap);
                    using (var stalk = new Pen(Color.FromArgb(70, 30, 100), 2.4f)) g.DrawLine(stalk, -2, -12, 0, -18);
                    g.Restore(st);
                    return true;
                }
                case Bow:
                {   // Mochi: a big pink bow on the side of her head
                    float bx = cx - 6, by = 6;
                    using (var pink = new SolidBrush(Color.FromArgb(255, 125, 170)))
                    using (var edge = new Pen(Color.FromArgb(190, 60, 110), 1.3f))
                    {
                        var l = new[] { new PointF(bx, by), new PointF(bx - 15, by - 9), new PointF(bx - 14, by + 9) };
                        var r = new[] { new PointF(bx, by), new PointF(bx + 15, by - 9), new PointF(bx + 14, by + 9) };
                        g.FillPolygon(pink, l); g.DrawPolygon(edge, l);
                        g.FillPolygon(pink, r); g.DrawPolygon(edge, r);
                        g.FillEllipse(pink, bx - 4, by - 4, 8, 8); g.DrawEllipse(edge, bx - 4, by - 4, 8, 8);
                    }
                    return true;
                }
                case EggShell:
                {   // Pearl: the patchwork bonnet Juniper knitted her (like the quilt), tied under her chin, and her string of pearls
                    float bx = cx - 2 + fd * 0.3f;
                    var dome = new RectangleF(bx - 28, -5, 56, 38);                  // the top half: down to y 14, just above her eyes
                    using (var path = new GraphicsPath())
                    {
                        path.AddArc(dome, 180, 180);
                        path.AddLines(new[] { new PointF(bx + 28, 14), new PointF(bx + 27, 27), new PointF(bx + 20, 30), new PointF(bx + 19, 15),
                                              new PointF(bx - 19, 15), new PointF(bx - 20, 30), new PointF(bx - 27, 27), new PointF(bx - 28, 14) });
                        path.CloseFigure();
                        using (var pink = new SolidBrush(Color.FromArgb(245, 150, 180))) g.FillPath(pink, path);
                        var st = g.Save();
                        g.SetClip(path);
                        Color[] patch = { Color.FromArgb(150, 215, 195), Color.FromArgb(190, 170, 235), Color.FromArgb(250, 220, 120) };
                        for (int row = 0; row < 3; row++)
                            for (int col = 0; col < 4; col++)
                                if ((row + col) % 2 == 0)
                                    using (var pb = new SolidBrush(patch[(row + col / 2) % 3])) g.FillRectangle(pb, bx - 28 + col * 14, -5 + row * 13, 14, 13);
                        using (var stitch = new Pen(Color.FromArgb(150, 175, 80, 120), 0.9f))
                        {
                            for (int col = 1; col < 4; col++) g.DrawLine(stitch, bx - 28 + col * 14, -5, bx - 28 + col * 14, 32);
                            for (int row = 1; row < 3; row++) g.DrawLine(stitch, bx - 28, -5 + row * 13, bx + 28, -5 + row * 13);
                        }
                        g.Restore(st);
                        using (var edge = new Pen(Color.FromArgb(175, 80, 120), 1.4f)) g.DrawPath(edge, path);
                    }
                    using (var band = new Pen(Color.FromArgb(252, 242, 228), 3.2f)) { band.StartCap = band.EndCap = LineCap.Round; g.DrawLine(band, bx - 26, 14, bx + 26, 14); }
                    using (var pom = new SolidBrush(Color.FromArgb(252, 242, 228))) g.FillEllipse(pom, bx - 5, -10, 10, 9);
                    using (var tie = new Pen(Color.FromArgb(225, 85, 130), 2.2f))
                    {   // the ties, down from the ear flaps to a bow under the beak
                        tie.StartCap = tie.EndCap = LineCap.Round;
                        float kx = cx + 7 + fd * 1.4f;
                        g.DrawBezier(tie, bx - 24, 29, bx - 22, 44, kx - 14, 51, kx, 52);
                        g.DrawBezier(tie, bx + 24, 29, bx + 24, 42, kx + 10, 50, kx, 52);
                        using (var bowB = new SolidBrush(Color.FromArgb(225, 85, 130)))
                        {
                            g.FillPolygon(bowB, new[] { new PointF(kx, 52), new PointF(kx - 6, 48.5f), new PointF(kx - 6, 55.5f) });
                            g.FillPolygon(bowB, new[] { new PointF(kx, 52), new PointF(kx + 6, 48.5f), new PointF(kx + 6, 55.5f) });
                        }
                    }
                    using (var pearl = new SolidBrush(Color.FromArgb(238, 228, 248)))
                    using (var rim = new Pen(Color.FromArgb(110, 90, 125), 1.2f))
                    using (var shine = new SolidBrush(Color.White))
                        for (int i = 0; i < 7; i++)
                        {   // the necklace: a curve of pearls round the top of her chest
                            double a = (20 + i * 23.3) * Math.PI / 180;
                            float px = cx + fd * 0.6f - 25 * (float)Math.Cos(a), py = 55 + 8 * (float)Math.Sin(a);
                            g.FillEllipse(pearl, px - 4f, py - 4f, 8f, 8f);
                            g.DrawEllipse(rim, px - 4f, py - 4f, 8f, 8f);
                            g.FillEllipse(shine, px - 2.4f, py - 2.6f, 2.4f, 2.4f);
                        }
                    return true;
                }
            }
            return false;
        }

        // Facing us, flippers wrapped round the belly, with little shiver marks either side.
        static void Shiver(Graphics g)
        {
            PenguinF(g, -30, -30, 0, 0, 0, 0, 0, 0f, true);
            using (var rim = new Pen(Color.FromArgb(95, 95, 108), 3f))
            using (var black = new SolidBrush(Color.FromArgb(18, 18, 22)))
            {
                Flipper(g, 53, 60, -60, black, rim);
                Flipper(g, 97, 60, 60, black, rim);
            }
            using (var brr = new Pen(Color.FromArgb(200, 120, 175, 230), 2.4f))
            {
                brr.StartCap = brr.EndCap = LineCap.Round;
                for (int k = 0; k < 2; k++)
                {
                    float o = k * 7;
                    g.DrawArc(brr, 24 - o, 48 - o, 12 + o, 26 + o * 2, 110, 140);    // ( (
                    g.DrawArc(brr, 114, 48 - o, 12 + o, 26 + o * 2, -70, 140);       //   ) )
                }
            }
        }

        static void NearFlipper(Graphics g, float armR)
        {
            using (var rim = new Pen(Color.FromArgb(95, 95, 108), 3f))
            using (var black = new SolidBrush(Color.FromArgb(18, 18, 22)))
                Flipper(g, 100, 54, -armR, black, rim);
        }

        static GraphicsPath Rounded(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // Pebble's puffy pale-blue pillow, centred on (x, y).
        static void Pillow(Graphics g, float x, float y, float w, float h, float angle)
        {
            var st = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(angle);
            var r = new RectangleF(-w / 2, -h / 2, w, h);
            using (var path = Rounded(r, Math.Min(w, h) * 0.45f))
            {
                using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), Color.FromArgb(246, 248, 255), Color.FromArgb(170, 186, 236), 90f))
                    g.FillPath(b, path);
                var cs = g.Save();
                g.SetClip(path, CombineMode.Intersect);
                using (var stripe = new Pen(Color.FromArgb(120, 255, 255, 255), 3f))
                    for (float sx = r.X + 8; sx < r.Right; sx += 11) g.DrawLine(stripe, sx, r.Y, sx - 4, r.Bottom);
                g.Restore(cs);
                using (var edge = new Pen(Color.FromArgb(105, 118, 180), 2f)) g.DrawPath(edge, path);
            }
            using (var dent = new SolidBrush(Color.FromArgb(120, 136, 205))) g.FillEllipse(dent, -2.2f, -2.2f, 4.4f, 4.4f);
            g.Restore(st);
        }

        // A fishing rod in the near flipper (at armR), its tip at (tipX, tipY), the line dropping into the
        // hole at HoleX on the ground. Drawn while sitting, so the ground is at y = 110. `bend` bows the rod.
        static void Rod(Graphics g, float armR, float tipX, float tipY, float bend)
        {
            double a = armR * Math.PI / 180;
            float hx = 100 + 33 * (float)Math.Sin(a), hy = 54 + 33 * (float)Math.Cos(a);   // where the flipper holds it
            float dx = tipX - hx, dy = tipY - hy, len = (float)Math.Sqrt(dx * dx + dy * dy);
            float ux = dx / len, uy = dy / len;
            float bx = hx - ux * 12, by = hy - uy * 12;                                     // the butt, behind the grip
            float mx = hx + dx * 0.55f - uy * -bend, my = hy + dy * 0.55f + ux * -bend;    // bowed toward the line
            using (var line = new Pen(Color.FromArgb(225, 236, 240, 248), 2.2f))
                g.DrawLine(line, tipX, tipY, HoleX, 110);
            using (var rod = new Pen(Color.FromArgb(125, 80, 40), 3.6f))
            {
                rod.StartCap = rod.EndCap = LineCap.Round;
                g.DrawBezier(rod, bx, by, hx, hy, mx, my, tipX, tipY);
            }
            using (var reel = new SolidBrush(Color.FromArgb(170, 175, 188)))
            using (var edge = new Pen(Color.FromArgb(70, 72, 85), 1.4f))
            {
                g.FillEllipse(reel, bx + ux * 6 - 5, by + uy * 6 + 1, 10, 10);
                g.DrawEllipse(edge, bx + ux * 6 - 5, by + uy * 6 + 1, 10, 10);
            }
            NearFlipper(g, armR);
        }

        // Wobble's wrench gripped at the near flipper's tip, pointing along `dir` (0 down, 90 forward, 180 up).
        static void Tool(Graphics g, float armR, float dir, bool spark)
        {
            double a = armR * Math.PI / 180;
            float tx = 100 + 36 * (float)Math.Sin(a), ty = 54 + 36 * (float)Math.Cos(a);
            var st = g.Save();
            g.TranslateTransform(tx, ty);
            g.RotateTransform(-dir);                  // local +y now points along dir
            var shape = new[] {
                new PointF(-3.5f, -6), new PointF(3.5f, -6), new PointF(3.5f, 28), new PointF(10, 28), new PointF(10, 43),
                new PointF(4, 43), new PointF(4, 34), new PointF(-4, 34), new PointF(-4, 43), new PointF(-10, 43), new PointF(-10, 28), new PointF(-3.5f, 28) };
            using (var b = new LinearGradientBrush(new RectangleF(-11, -8, 22, 54), Color.FromArgb(232, 236, 244), Color.FromArgb(120, 128, 146), 0f))
                g.FillPolygon(b, shape);
            using (var edge = new Pen(Color.FromArgb(60, 65, 80), 1.8f)) g.DrawPolygon(edge, shape);
            g.Restore(st);
            if (spark)
            {   // clank!
                double d = dir * Math.PI / 180;
                float sx = tx + 46 * (float)Math.Sin(d), sy = ty + 46 * (float)Math.Cos(d);
                using (var p = new Pen(Color.FromArgb(255, 205, 30), 2.8f))
                {
                    p.StartCap = p.EndCap = LineCap.Round;
                    for (int i = 0; i < 5; i++)
                    {
                        double sa = (200 + i * 35) * Math.PI / 180;
                        g.DrawLine(p, sx + 6 * (float)Math.Cos(sa), sy + 6 * (float)Math.Sin(sa), sx + 14 * (float)Math.Cos(sa), sy + 14 * (float)Math.Sin(sa));
                    }
                }
            }
            NearFlipper(g, armR);
        }

        // The penguin seen from behind: all black, a little tail, no face.
        static void BackF(Graphics g)
        {
            const float cx = 75f;
            using (var rim = new Pen(Color.FromArgb(95, 95, 108), 3f))
            using (var black = new SolidBrush(Color.FromArgb(18, 18, 22)))
            {
                Foot(g, cx - 27, 109);
                Foot(g, cx + 1, 109);
                Flipper(g, cx - 27, 54, 16, black, rim);
                Flipper(g, cx + 27, 54, -16, black, rim);
                var head = new RectangleF(cx - 25, 5, 50, 50);
                var body = new RectangleF(cx - 34, 33, 68, 83);
                g.DrawEllipse(rim, head);
                g.DrawEllipse(rim, body);
                g.FillEllipse(black, head);
                g.FillEllipse(black, body);
                using (var tail = new SolidBrush(Color.FromArgb(48, 48, 58)))
                    g.FillPolygon(tail, new[] { new PointF(cx - 9, 105), new PointF(cx + 9, 105), new PointF(cx, 121) });
                using (var sheen = new Pen(Color.FromArgb(80, 255, 255, 255), 2.6f))
                {
                    sheen.StartCap = sheen.EndCap = LineCap.Round;
                    g.DrawArc(sheen, cx - 19, 10, 38, 38, 205, 60);
                    g.DrawArc(sheen, cx - 28, 40, 56, 70, 200, 45);
                }
                Neck(g, cx, 0);
                if (outfit == Goggles || outfit == GogglesDown)
                    using (var strap = new Pen(Color.FromArgb(40, 150, 160), 3.6f)) g.DrawLine(strap, cx - 25, 13, cx + 25, 13);
                else if (HasHat()) HeadWear(g, cx, -3);
            }
        }

        // Little puffs of snow: x, y, radius triples.
        static void Puffs(Graphics g, params float[] xyr)
        {
            using (var snow = new SolidBrush(Color.FromArgb(240, 248, 255)))
            using (var edge = new Pen(Color.FromArgb(165, 190, 220), 1.4f))
                for (int i = 0; i + 2 < xyr.Length; i += 3)
                {
                    var r = new RectangleF(xyr[i] - xyr[i + 2], xyr[i + 1] - xyr[i + 2], xyr[i + 2] * 2, xyr[i + 2] * 2);
                    g.FillEllipse(snow, r);
                    g.DrawEllipse(edge, r);
                }
        }

        // Lying on its tummy, facing right, side view, in the 150x125 box (ground at y = 123).
        // hx, hy: head centre; ha: head tilt (positive = chin down); flipNear / flipFar: flipper
        // angles (90 = swept straight back, 180 = straight up); kick: feet up / down.
        static void ProneF(Graphics g, float hx, float hy, float ha, float flipNear, float flipFar, float kick, int face)
        {
            using (var rim = new Pen(Color.FromArgb(95, 95, 108), 3f))
            using (var black = new SolidBrush(Color.FromArgb(18, 18, 22)))
            {
                Foot(g, -6, 97 - kick);                         // feet trailing behind
                Foot(g, -1, 106 + kick * 0.5f);
                Flipper(g, 90, 88, flipFar, black, rim);        // far flipper, behind the body
                var body = new RectangleF(14, 80, 100, 42);
                var head = new RectangleF(hx - 25, hy - 25, 50, 50);
                g.DrawEllipse(rim, body);
                g.DrawEllipse(rim, head);
                g.FillEllipse(black, body);
                g.FillEllipse(black, head);
                using (var path = new GraphicsPath())
                {   // the white tummy, underneath
                    path.AddEllipse(body);
                    var st = g.Save();
                    g.SetClip(path, CombineMode.Intersect);
                    var belly = new RectangleF(20, 102, 96, 28);
                    using (var b = new LinearGradientBrush(belly, Color.White, Color.FromArgb(214, 214, 222), 90f))
                        g.FillEllipse(b, belly);
                    g.Restore(st);
                }
                Flipper(g, 84, 98, flipNear, black, rim);       // near flipper, along the side
                if (scarf || outfit == Shawl)
                {   // scarf round the neck, tail streaming out behind
                    var st = g.Save();
                    g.TranslateTransform(hx - 21, hy + 8);
                    g.RotateTransform(90 + ha * 0.5f);
                    g.TranslateTransform(-75, -52.5f);
                    Neck(g, 75, 0);
                    g.Restore(st);
                }
                var hs = g.Save();
                g.TranslateTransform(hx, hy);
                g.RotateTransform(ha);
                g.TranslateTransform(-75, -30);
                Face(g, 75, 10, 6.5f, face, false, black);
                if (HasHat()) HeadWear(g, 75, 10);
                g.Restore(hs);
            }
        }

        static void Rotated(Graphics g, float px, float py, float angle)
        {
            g.TranslateTransform(px, py);
            g.RotateTransform(angle);
            g.TranslateTransform(-75f, -62.5f);
        }

        // Rotate the whole penguin about its feet (positive = lean forward/right).
        static void AtFeet(Graphics g, float angle)
        {
            g.TranslateTransform(DW / 2, DH - 2);
            g.RotateTransform(angle);
            g.TranslateTransform(-75f, -123f);
        }

        static void Penguin(Graphics g, float armL, float armR, float flx, float fly, float frx, float fry, bool asleep)
        {
            PenguinF(g, armL, armR, flx, fly, frx, fry, asleep ? 1 : 0);
        }

        // Cartoon penguin in a 150x125 box, facing right.
        // armL/armR: flipper angle outward from hanging down, in degrees.  fl*/fr*: foot offsets.
        // face: 0 eyes open, 1 asleep, 2 yawning (eyes shut, beak wide open), 3 content (happy shut eyes, blush), 4 teasing (tongue out)
        // headTurn: 0 = normal 3/4 view; otherwise the body faces front and only the face
        //           turns (-1 left .. 1 right) with a frown, for shaking the head "no".
        static void PenguinF(Graphics g, float armL, float armR, float flx, float fly, float frx, float fry, int face,
                             float headTurn = 0f, bool front = false)
        {
            bool asleep = face != 0;
            bool shaking = headTurn != 0;
            const float cx = 75f;
            bool frontal = shaking || front;                  // body squarely facing us
            float d = frontal ? 0f : 4f;                      // body / belly offset
            float fd = shaking ? headTurn * 10f : front ? 0f : 4f;          // face offset
            float look = shaking ? 3.75f + headTurn * 3f : front ? 3.75f : 6.5f;   // pupil position inside the eye
            using (var rim = new Pen(Color.FromArgb(95, 95, 108), 3f))
            using (var black = new SolidBrush(Color.FromArgb(18, 18, 22)))
            {
                if (!sitting)
                {
                    Foot(g, cx - 29 + flx + d * 0.5f, 108 + fly);
                    Foot(g, cx + 3 + frx + d * 0.5f, 108 + fry);
                }

                Flipper(g, cx - 25, 54, armL, black, rim);
                Flipper(g, cx + 25, 54, -armR, black, rim);

                var head = new RectangleF(cx - 25, 5, 50, 50);
                var body = new RectangleF(cx - 34, 33, 68, 83);
                g.DrawEllipse(rim, head);
                g.DrawEllipse(rim, body);
                g.FillEllipse(black, head);
                g.FillEllipse(black, body);

                var belly = new RectangleF(cx - 25 + d, 53, 50, 60);
                using (var b = new LinearGradientBrush(belly, Color.White, Color.FromArgb(214, 214, 222), 90f))
                    g.FillEllipse(b, belly);
                if (sitting)
                {   // feet sticking out in front, toes up
                    Foot(g, cx - 19 + d, 93, true);         // the far one, a shade darker
                    Foot(g, cx + 10 + d, 96);
                }

                GraphicsState faceState = null;
                if (shaking)
                {   // tilt the face a little toward the way it's turning
                    faceState = g.Save();
                    g.TranslateTransform(cx, 30);
                    g.RotateTransform(headTurn * 12f);
                    g.TranslateTransform(-cx, -30);
                }

                Neck(g, cx, fd);
                if (pin) Pin(g, cx - 9 + d, outfit == Shawl ? 64 : 66);
                else if (fishPin) FishPin(g, cx - 9 + d, 66);

                Face(g, cx, fd, look, face, shaking, black);
                if (faceState != null) g.Restore(faceState);
                if (HasHat()) HeadWear(g, cx, fd);
            }
        }

        // Eyes, brows and beak for a head centred on (cx, 30); fd shifts the face toward the front.
        static void Face(Graphics g, float cx, float fd, float look, int face, bool shaking, Brush black)
        {
            bool asleep = face != 0;
            int mm = face == 0 && !shaking ? mood : 0;
            if (mm != 0) { MoodUsed = true; MoodEyes(g, cx, fd, look, mm, black); }
            else if (face == 3 || face == 4)
            {   // content (3) / teasing (4): upturned "^ ^" eyes and rosy cheeks
                using (var lid = new Pen(Color.FromArgb(235, 235, 240), 2.6f))
                {
                    lid.StartCap = lid.EndCap = LineCap.Round;
                    g.DrawArc(lid, cx - 15 + fd, 21, 13, 10, 200, 140);
                    g.DrawArc(lid, cx + 2 + fd, 21, 13, 10, 200, 140);
                }
                if (face == 3)
                using (var blush = new SolidBrush(Color.FromArgb(150, 255, 120, 150)))
                {
                    g.FillEllipse(blush, cx - 21 + fd, 31, 9, 5);
                    g.FillEllipse(blush, cx + 14 + fd, 31, 9, 5);
                }
            }
            else if (face == 5)
            {   // grumpy: lids heavy and half shut, slanting down to the middle
                using (var white = new SolidBrush(Color.White))
                {
                    g.FillEllipse(white, cx - 15 + fd, 16, 13, 18);
                    g.FillEllipse(white, cx + 2 + fd, 16, 13, 18);
                }
                g.FillEllipse(black, cx - 15 + fd + look, 25, 5.5f, 8);
                g.FillEllipse(black, cx + 2 + fd + look, 25, 5.5f, 8);
                g.FillPolygon(black, new[] { new PointF(cx - 17 + fd, 13), new PointF(cx + 17 + fd, 13), new PointF(cx + 17 + fd, 22),
                    new PointF(cx + 3 + fd, 25.5f), new PointF(cx - 3 + fd, 25.5f), new PointF(cx - 17 + fd, 22) });
                using (var lid = new Pen(Color.FromArgb(205, 205, 215), 2.4f))
                {
                    lid.StartCap = lid.EndCap = LineCap.Round;
                    g.DrawLine(lid, cx - 15 + fd, 22, cx - 3 + fd, 25.5f);
                    g.DrawLine(lid, cx + 15 + fd, 22, cx + 3 + fd, 25.5f);
                }
            }
            else if (asleep)
            {
                using (var lid = new Pen(Color.FromArgb(235, 235, 240), 2.6f))
                {
                    g.DrawArc(lid, cx - 15 + fd, 20, 13, 10, 15, 150);
                    g.DrawArc(lid, cx + 2 + fd, 20, 13, 10, 15, 150);
                }
            }
            else
            {
                using (var white = new SolidBrush(Color.White))
                {
                    g.FillEllipse(white, cx - 15 + fd, 16, 13, 18);
                    g.FillEllipse(white, cx + 2 + fd, 16, 13, 18);
                }
                g.FillEllipse(black, cx - 15 + fd + look, 22, 5.5f, 9);
                g.FillEllipse(black, cx + 2 + fd + look, 22, 5.5f, 9);
            }

            if (shaking)
            {   // frowning brows: a "V" over the eyes
                using (var brow = new Pen(Color.FromArgb(205, 205, 215), 2.8f))
                {
                    brow.StartCap = brow.EndCap = LineCap.Round;
                    g.DrawLine(brow, cx - 16 + fd, 11, cx - 4 + fd, 15.5f);
                    g.DrawLine(brow, cx + 16 + fd, 11, cx + 4 + fd, 15.5f);
                }
            }

            if (face == 2)
            {   // yawn: upper and lower beak apart, dark mouth between
                float bx = cx + fd * 1.4f;
                using (var m = new SolidBrush(Color.FromArgb(120, 30, 45)))
                    g.FillEllipse(m, bx - 11, 37, 22, 17);
                var up = new RectangleF(bx - 16, 31, 32, 12);
                var lo = new RectangleF(bx - 13, 49, 26, 9);
                using (var b = new LinearGradientBrush(up, Color.FromArgb(255, 214, 70), Color.FromArgb(232, 145, 0), 90f))
                    g.FillEllipse(b, up);
                using (var b = new LinearGradientBrush(lo, Color.FromArgb(250, 190, 40), Color.FromArgb(220, 130, 0), 90f))
                    g.FillEllipse(b, lo);
            }
            else
            {
                if (face == 4)   // tongue poking out under the beak
                    using (var tongue = new SolidBrush(Color.FromArgb(240, 90, 120))) g.FillEllipse(tongue, cx - 5 + fd * 1.4f, 42, 14, 19);
                var beak = new RectangleF(cx - 16 + fd * 1.4f, 34, 32, 15);
                using (var b = new LinearGradientBrush(beak, Color.FromArgb(255, 214, 70), Color.FromArgb(232, 145, 0), 90f))
                    g.FillEllipse(b, beak);
                using (var p = new Pen(Color.FromArgb(180, 110, 0), 1.6f))
                {
                    if (mm != 0) MoodMouth(g, p, cx + fd * 1.4f, mm);
                    else if (shaking || face == 5) g.DrawArc(p, cx - 10 + fd * 1.4f, 41, 20, 8, 200, 140);   // turned-down mouth
                    else g.DrawArc(p, cx - 12 + fd * 1.4f, 37, 24, 8, 20, 140);
                }
            }
        }

        // Eyes, lids and brows for a mood (the head's eye whites are 13 x 18, from y 16).
        static void MoodEyes(Graphics g, float cx, float fd, float look, int m, Brush black)
        {
            float lx = cx - 15 + fd, rx = cx + 2 + fd;
            using (var white = new SolidBrush(Color.White))
            using (var lidPen = new Pen(Color.FromArgb(205, 205, 215), 2.4f))
            using (var brow = new Pen(Color.FromArgb(205, 205, 215), 2.6f))
            {
                lidPen.StartCap = lidPen.EndCap = brow.StartCap = brow.EndCap = LineCap.Round;
                if (m == Happy)
                {   // "^ ^"
                    using (var lid = new Pen(Color.FromArgb(235, 235, 240), 2.6f))
                    {
                        lid.StartCap = lid.EndCap = LineCap.Round;
                        g.DrawArc(lid, lx, 21, 13, 10, 200, 140);
                        g.DrawArc(lid, rx, 21, 13, 10, 200, 140);
                    }
                    return;
                }
                if (m == Surprised)
                {   // wide eyes, little pupils, brows up high
                    g.FillEllipse(white, lx - 1.5f, 13.5f, 15, 21);
                    g.FillEllipse(white, rx, 13.5f, 15, 21);
                    g.FillEllipse(black, lx + look * 0.9f, 21, 4.5f, 6);
                    g.FillEllipse(black, rx + 1.5f + look * 0.9f, 21, 4.5f, 6);
                    g.DrawArc(brow, lx - 2, 5.5f, 15, 8, 200, 140);
                    g.DrawArc(brow, rx + 1, 5.5f, 15, 8, 200, 140);
                    return;
                }
                g.FillEllipse(white, lx, 16, 13, 18);
                g.FillEllipse(white, rx, 16, 13, 18);
                float py = m == Sad || m == Sleepy || m == Grumpy ? 25 : m == Smug || m == Soft ? 23.5f : 22;
                float pl = m == Smug ? look + 1.5f : m == Sad || m == Worried ? look - 1.2f : look;
                if (m == Bright)
                {   // big shiny pupils
                    g.FillEllipse(black, lx + look - 1, 21, 7.5f, 10.5f);
                    g.FillEllipse(black, rx + look - 1, 21, 7.5f, 10.5f);
                    g.FillEllipse(white, lx + look + 0.2f, 22.4f, 2.8f, 2.8f);
                    g.FillEllipse(white, rx + look + 0.2f, 22.4f, 2.8f, 2.8f);
                }
                else
                {
                    g.FillEllipse(black, lx + pl, py, 5.5f, 9);
                    g.FillEllipse(black, rx + pl, py, 5.5f, 9);
                    if (m == Soft) { g.FillEllipse(white, lx + pl + 0.6f, py + 1, 1.8f, 1.8f); g.FillEllipse(white, rx + pl + 0.6f, py + 1, 1.8f, 1.8f); }
                }
                switch (m)
                {
                    case Grumpy:      // heavy lids slanting down to the middle
                        g.FillPolygon(black, new[] { new PointF(lx - 2, 13), new PointF(rx + 15, 13), new PointF(rx + 15, 22),
                            new PointF(rx + 1, 25.5f), new PointF(lx + 12, 25.5f), new PointF(lx - 2, 22) });
                        g.DrawLine(lidPen, lx, 22, lx + 12, 25.5f);
                        g.DrawLine(lidPen, rx + 13, 22, rx + 1, 25.5f);
                        break;
                    case Determined:  // narrowed, brows down in a "V"
                        g.FillPolygon(black, new[] { new PointF(lx - 2, 12), new PointF(rx + 15, 12), new PointF(rx + 15, 17.5f),
                            new PointF(rx + 1, 20), new PointF(lx + 12, 20), new PointF(lx - 2, 17.5f) });
                        g.DrawLine(brow, lx - 1, 12.5f, lx + 11.5f, 17.5f);
                        g.DrawLine(brow, rx + 14, 12.5f, rx + 1.5f, 17.5f);
                        break;
                    case Sleepy:      // lids half down
                        g.FillRectangle(black, lx - 2, 12, rx - lx + 17, 12.5f);
                        g.DrawLine(lidPen, lx + 0.5f, 24.5f, lx + 12.5f, 24.5f);
                        g.DrawLine(lidPen, rx + 0.5f, 24.5f, rx + 12.5f, 24.5f);
                        break;
                    case Smug:        // lids a third down, eyes to the side, one brow up
                        g.FillRectangle(black, lx - 2, 12, rx - lx + 17, 10);
                        g.DrawLine(lidPen, lx + 0.5f, 22, lx + 12.5f, 22);
                        g.DrawLine(lidPen, rx + 0.5f, 22, rx + 12.5f, 22);
                        g.DrawArc(brow, rx + 1, 10.5f, 13, 6, 200, 140);
                        break;
                    case Soft:        // gentle, a little sleepy-content
                        g.FillRectangle(black, lx - 2, 12, rx - lx + 17, 7.5f);
                        g.DrawArc(lidPen, lx + 0.5f, 18.5f, 12, 4, 180, 180);
                        g.DrawArc(lidPen, rx + 0.5f, 18.5f, 12, 4, 180, 180);
                        break;
                    case Sad:
                    case Worried:     // brows up in the middle
                        g.DrawLine(brow, lx - 1, 14.5f, lx + 11, 10);
                        g.DrawLine(brow, rx + 14, 14.5f, rx + 2, 10);
                        break;
                    case Blush:
                        using (var blush = new SolidBrush(Color.FromArgb(205, 255, 105, 145)))
                        {
                            g.FillEllipse(blush, cx - 22 + fd, 30, 10, 6);
                            g.FillEllipse(blush, cx + 13 + fd, 30, 10, 6);
                        }
                        break;
                }
            }
        }

        // The beak line for a mood (bx: the beak's centre).
        static void MoodMouth(Graphics g, Pen p, float bx, int m)
        {
            switch (m)
            {
                case Grumpy: case Sad: g.DrawArc(p, bx - 10, 41, 20, 8, 200, 140); return;
                case Worried: g.DrawBezier(p, bx - 9, 42, bx - 4, 39.5f, bx + 1, 44, bx + 8, 41); return;
                case Determined: g.DrawLine(p, bx - 9, 42, bx + 9, 42); return;
                case Smug: g.DrawBezier(p, bx - 9, 41.5f, bx - 3, 42.8f, bx + 4, 42.5f, bx + 10, 38); return;
                case Sleepy: g.DrawArc(p, bx - 7, 39, 14, 5, 20, 140); return;
                case Happy: case Bright: g.DrawArc(p, bx - 13, 35, 26, 10, 20, 140); return;
                case Surprised:
                    using (var o = new SolidBrush(Color.FromArgb(120, 30, 45))) g.FillEllipse(o, bx - 4.5f, 39, 9, 7);
                    return;
                case Grin:
                    using (var o = new SolidBrush(Color.FromArgb(120, 30, 45))) g.FillPie(o, bx - 11, 33, 22, 14, 15, 150);
                    g.DrawArc(p, bx - 12, 35, 24, 10, 15, 150);
                    return;
            }
            g.DrawArc(p, bx - 12, 37, 24, 8, 20, 140);
        }

        // Red knitted scarf with a tail hanging down the back, drawn under the beak.
        static void NeckWear(Graphics g, float cx, float fd)
        {
            var wrap = new RectangleF(cx - 27, 47, 54, 11);
            Color c1 = tealScarf ? Color.FromArgb(95, 200, 195) : Color.FromArgb(232, 60, 60), c2 = tealScarf ? Color.FromArgb(35, 125, 128) : Color.FromArgb(170, 25, 35);
            using (var b = new LinearGradientBrush(wrap, c1, c2, 90f))
            {
                var tail = new[] { new PointF(cx - 22, 52), new PointF(cx - 12, 52), new PointF(cx - 15, 80), new PointF(cx - 27, 78) };
                g.FillPolygon(b, tail);
                g.FillEllipse(b, wrap);
            }
            using (var stripe = new Pen(Color.FromArgb(250, 235, 225), 2.2f))
            {
                g.DrawLine(stripe, cx - 25, 71, cx - 14, 72);
                g.DrawLine(stripe, cx - 24, 65, cx - 13, 66);
            }
            using (var edge = new Pen(tealScarf ? Color.FromArgb(20, 85, 90) : Color.FromArgb(120, 15, 25), 1.4f)) g.DrawEllipse(edge, wrap);
        }

        // Nightcap, hard hat, swim goggles or headphones, drawn over the head.
        static void HeadWear(Graphics g, float cx, float fd)
        {
            if (santa) { SantaHat(g, cx, fd); if (outfit != GogglesDown) return; }   // (Puddle trying her new goggles on)
            if (FrostWear(g, cx, fd)) return;
            if (outfit == HatTilt)
            {   // the hard hat knocked askew, down over the eyes
                var st = g.Save();
                g.TranslateTransform(cx + 7, 15);
                g.RotateTransform(26);
                g.TranslateTransform(-cx, -8);
                outfit = HardHat;
                HeadWear(g, cx, fd);
                outfit = HatTilt;
                g.Restore(st);
                return;
            }
            if (outfit == GogglesDown)
            {   // swim goggles pulled down over the eyes: ready to slide
                using (var strap = new Pen(Color.FromArgb(40, 150, 160), 3.6f)) g.DrawLine(strap, cx - 25, 24, cx + 24, 22);
                using (var lens = new SolidBrush(Color.FromArgb(150, 120, 215, 250)))
                using (var rim = new Pen(Color.FromArgb(20, 120, 140), 2.8f))
                {
                    g.FillEllipse(lens, cx - 17 + fd, 15, 16, 19); g.DrawEllipse(rim, cx - 17 + fd, 15, 16, 19);
                    g.FillEllipse(lens, cx + 1 + fd, 15, 16, 19);  g.DrawEllipse(rim, cx + 1 + fd, 15, 16, 19);
                    g.DrawLine(rim, cx - 1 + fd, 23, cx + 1 + fd, 23);
                }
                using (var shine = new SolidBrush(Color.FromArgb(220, 255, 255, 255)))
                {
                    g.FillEllipse(shine, cx - 13 + fd, 18, 5, 4);
                    g.FillEllipse(shine, cx + 5 + fd, 18, 5, 4);
                }
                return;
            }
            if (outfit == Propeller || outfit == PropB || outfit == PropC)
            {   // rainbow propeller beanie
                var dome = new RectangleF(cx - 26, -6, 52, 40);
                Color[] seg = { Color.FromArgb(235, 60, 60), Color.FromArgb(255, 205, 40), Color.FromArgb(60, 170, 90), Color.FromArgb(60, 130, 235) };
                for (int i = 0; i < 4; i++)
                    using (var b = new SolidBrush(seg[i])) g.FillPie(b, dome.X, dome.Y, dome.Width, dome.Height, 180 + i * 45, 45);
                using (var edge = new Pen(Color.FromArgb(40, 40, 60), 1.6f)) g.DrawArc(edge, dome, 180, 180);
                using (var band = new SolidBrush(Color.FromArgb(40, 50, 110))) g.FillRectangle(band, cx - 26, 11, 52, 4);
                using (var stem = new Pen(Color.FromArgb(60, 60, 70), 2.4f)) g.DrawLine(stem, cx, -6, cx, -15);
                using (var red = new SolidBrush(Color.FromArgb(235, 60, 60)))
                using (var blue = new SolidBrush(Color.FromArgb(60, 130, 235)))
                using (var edge = new Pen(Color.FromArgb(40, 40, 60), 1.2f))
                using (var blur = new SolidBrush(Color.FromArgb(95, 205, 215, 235)))
                {
                    if (outfit == PropB)
                    {   // spinning: a blur, with the blades edge-on
                        g.FillEllipse(blur, cx - 22, -20, 44, 7);
                        g.FillEllipse(red, cx - 10, -19, 9, 5);
                        g.FillEllipse(blue, cx + 1, -19, 9, 5);
                    }
                    else
                    {
                        if (outfit == PropC) g.FillEllipse(blur, cx - 22, -20, 44, 7);
                        var left = outfit == PropC ? blue : red;
                        var right = outfit == PropC ? red : blue;
                        g.FillEllipse(left, cx - 19, -20, 17, 7); g.DrawEllipse(edge, cx - 19, -20, 17, 7);
                        g.FillEllipse(right, cx + 2, -20, 17, 7); g.DrawEllipse(edge, cx + 2, -20, 17, 7);
                    }
                }
                using (var hub = new SolidBrush(Color.FromArgb(255, 205, 40))) g.FillEllipse(hub, cx - 3.5f, -20, 7, 7);
            }
            else if (outfit == HardHat)
            {   // bright yellow safety helmet with a ridge and a brim: for the clumsy one
                var dome = new RectangleF(cx - 27, -10, 54, 44);
                using (var b = new LinearGradientBrush(dome, Color.FromArgb(255, 236, 90), Color.FromArgb(235, 170, 0), 90f))
                    g.FillPie(b, dome.X, dome.Y, dome.Width, dome.Height, 180, 180);
                using (var edge = new Pen(Color.FromArgb(150, 95, 0), 2f))
                {
                    g.DrawArc(edge, dome, 180, 180);
                    using (var ridge = new SolidBrush(Color.FromArgb(255, 250, 190)))
                        g.FillRectangle(ridge, cx - 3 + fd * 0.5f, -9, 6, 20);
                    var brim = new RectangleF(cx - 33 + fd * 0.6f, 9, 66, 9);
                    using (var bb = new SolidBrush(Color.FromArgb(245, 190, 20))) g.FillEllipse(bb, brim);
                    g.DrawEllipse(edge, brim);
                }
            }
            else if (outfit == Nightcap)
            {   // floppy blue nightcap drooping backwards, with a pom-pom
                var cone = new[] { new PointF(cx - 24, 13), new PointF(cx + 23, 11), new PointF(cx + 4, -14), new PointF(cx - 22, -22), new PointF(cx - 40, -6) };
                using (var b = new LinearGradientBrush(new RectangleF(cx - 42, -24, 66, 38), Color.FromArgb(110, 150, 240), Color.FromArgb(45, 70, 170), 90f))
                    g.FillPolygon(b, cone);
                using (var edge = new Pen(Color.FromArgb(30, 45, 110), 1.6f)) g.DrawPolygon(edge, cone);
                using (var band = new SolidBrush(Color.FromArgb(245, 245, 250)))
                {
                    g.FillEllipse(band, cx - 27, 6, 54, 12);
                    g.FillEllipse(band, cx - 48, -12, 13, 13);     // pom-pom
                }
            }
            else if (outfit == Goggles)
            {   // swim goggles pushed up on the forehead
                using (var strap = new Pen(Color.FromArgb(40, 150, 160), 3.2f)) g.DrawLine(strap, cx - 25, 11, cx + 24, 8);
                using (var lens = new SolidBrush(Color.FromArgb(200, 140, 225, 255)))
                using (var rim = new Pen(Color.FromArgb(20, 120, 140), 2.4f))
                {
                    g.FillEllipse(lens, cx - 14 + fd, 3, 13, 10); g.DrawEllipse(rim, cx - 14 + fd, 3, 13, 10);
                    g.FillEllipse(lens, cx + 2 + fd, 2, 13, 10);  g.DrawEllipse(rim, cx + 2 + fd, 2, 13, 10);
                }
                using (var shine = new SolidBrush(Color.FromArgb(230, 255, 255, 255)))
                {
                    g.FillEllipse(shine, cx - 11 + fd, 5, 4, 3);
                    g.FillEllipse(shine, cx + 5 + fd, 4, 4, 3);
                }
            }
            else
            {   // headphones: band over the top, ear cup on the back of the head
                using (var band = new Pen(Color.FromArgb(60, 60, 70), 4f))
                    g.DrawArc(band, cx - 27, 1, 52, 44, 190, 160);
                var cup = new RectangleF(cx - 31, 18, 15, 21);
                using (var b = new LinearGradientBrush(cup, Color.FromArgb(255, 110, 180), Color.FromArgb(200, 40, 120), 0f))
                    g.FillEllipse(b, cup);
                using (var edge = new Pen(Color.FromArgb(60, 60, 70), 2f)) g.DrawEllipse(edge, cup);
            }
        }

        // A blue-grey fish centred on (x, y), head pointing along `angle`.
        public static void Fish(Graphics g, float x, float y, float angle, float len)
        {
            var st = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(angle);
            float h = len * 0.42f;
            var body = new RectangleF(-len * 0.32f, -h / 2, len * 0.82f, h);
            using (var b = new LinearGradientBrush(new RectangleF(-len / 2, -h / 2 - 1, len, h + 2), Color.FromArgb(160, 200, 230), Color.FromArgb(70, 110, 165), 90f))
            {
                g.FillPolygon(b, new[] { new PointF(-len * 0.24f, 0), new PointF(-len * 0.5f, -h * 0.6f), new PointF(-len * 0.5f, h * 0.6f) });
                g.FillEllipse(b, body);
            }
            using (var edge = new Pen(Color.FromArgb(45, 75, 120), Math.Max(0.6f, len * 0.035f))) g.DrawEllipse(edge, body);
            using (var belly = new SolidBrush(Color.FromArgb(200, 235, 245, 252))) g.FillEllipse(belly, -len * 0.12f, h * 0.02f, len * 0.5f, h * 0.32f);
            using (var eye = new SolidBrush(Color.FromArgb(20, 20, 30))) g.FillEllipse(eye, len * 0.3f, -h * 0.24f, len * 0.08f, len * 0.08f);
            g.Restore(st);
        }

        static void Foot(Graphics g, float x, float y, bool far = false)
        {
            var r = new RectangleF(x, y, 26, 15);
            using (var b = far ? new LinearGradientBrush(r, Color.FromArgb(226, 160, 30), Color.FromArgb(190, 100, 0), 90f)
                               : new LinearGradientBrush(r, Color.FromArgb(255, 196, 50), Color.FromArgb(222, 125, 0), 90f))
                g.FillEllipse(b, r);
            using (var p = new Pen(Color.FromArgb(160, 90, 0), 1.5f))
                g.DrawEllipse(p, r);
        }

        static void Flipper(Graphics g, float px, float py, float angle, Brush fill, Pen rim)
        {
            var st = g.Save();
            g.TranslateTransform(px, py);
            g.RotateTransform(angle);
            var r = new RectangleF(-8, -5, 16, 46);
            g.DrawEllipse(rim, r);
            g.FillEllipse(fill, r);
            g.Restore(st);
        }

        // A little striped umbrella held up by the right flipper; sx = stick x in penguin-box units.
        static void UmbrellaShape(Graphics g, float sx)
        {
            using (var stick = new Pen(Color.FromArgb(70, 60, 55), 3.2f))
                g.DrawLine(stick, sx, -48, sx, 18);
            var canopy = new RectangleF(sx - 54, -80, 108, 60);
            Color[] panels = {
                Color.FromArgb(235, 70, 80), Color.FromArgb(250, 245, 235), Color.FromArgb(70, 150, 230),
                Color.FromArgb(250, 245, 235), Color.FromArgb(235, 70, 80), Color.FromArgb(250, 245, 235) };
            for (int i = 0; i < panels.Length; i++)
                using (var b = new SolidBrush(panels[i]))
                    g.FillPie(b, canopy.X, canopy.Y, canopy.Width, canopy.Height, 180 + i * 30, 30);
            using (var edge = new Pen(Color.FromArgb(90, 40, 50), 2.2f))
            {
                g.DrawArc(edge, canopy, 180, 180);
                g.DrawLine(edge, canopy.Left, canopy.Top + canopy.Height / 2, canopy.Right, canopy.Top + canopy.Height / 2);
            }
            using (var knob = new SolidBrush(Color.FromArgb(70, 60, 55)))
                g.FillEllipse(knob, sx - 4, -86, 8, 8);
        }

        // Three little stars on a ring above the head; `start` rotates the ring.
        static void Stars(Graphics g, float start)
        {
            for (int i = 0; i < 3; i++)
            {
                double a = (start + i * 120) * Math.PI / 180;
                float x = 79 + (float)Math.Cos(a) * 24, y = -12 + (float)Math.Sin(a) * 6;
                var pts = new PointF[10];
                for (int k = 0; k < 10; k++)
                {
                    double t = -Math.PI / 2 + k * Math.PI / 5;
                    float r = k % 2 == 0 ? 9.5f : 4f;
                    pts[k] = new PointF(x + (float)Math.Cos(t) * r, y + (float)Math.Sin(t) * r);
                }
                using (var b = new SolidBrush(Color.FromArgb(255, 222, 60))) g.FillPolygon(b, pts);
                using (var p = new Pen(Color.FromArgb(185, 130, 0), 1.6f)) g.DrawPolygon(p, pts);
            }
        }

        static void Zs(Graphics g, bool two)
        {
            Z(g, 108, -4, 12);
            if (two) Z(g, 122, -34, 17);
        }

        static void Z(Graphics g, float x, float y, float s)
        {
            var pts = new[] { new PointF(x, y), new PointF(x + s, y), new PointF(x, y + s), new PointF(x + s, y + s) };
            using (var dark = new Pen(Color.FromArgb(35, 55, 90), 6.5f))
            using (var light = new Pen(Color.FromArgb(200, 230, 255), 3f))
            {
                dark.LineJoin = light.LineJoin = LineJoin.Round;
                dark.StartCap = dark.EndCap = light.StartCap = light.EndCap = LineCap.Round;
                g.DrawLines(dark, pts);
                g.DrawLines(light, pts);
            }
        }

        // Premultiplied 32-bit DIB for UpdateLayeredWindow.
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

        // [0] facing right, [1] facing left
        public static Bitmap[,] RenderAll(int accessory = NoOutfit)
        {
            var all = new Bitmap[2, Frames];
            for (int f = 0; f < Frames; f++)
            {
                all[0, f] = Render(f, accessory);
                all[1, f] = (Bitmap)all[0, f].Clone();
                if (Mirrorable(f)) all[1, f].RotateFlip(RotateFlipType.RotateNoneFlipX);
            }
            return all;
        }
    }

    // Snowman (stages 0-4 = being built, 5-7 = melting) and the tug-of-war rope.
    static class SnowArt
    {
        public const int W = 48, H = 60, Stages = 8;   // 40x50 drawing, scaled up with the penguins
        const int SS = 4;

        public static Bitmap Render(int stage)
        {
            using (var big = new Bitmap(Zoom.Px(W) * SS, Zoom.Px(H) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * Art.Scale * Zoom.Z, SS * Art.Scale * Zoom.Z);
                    switch (stage)
                    {
                        case 0: Ball(g, 20, 44, 6); break;
                        case 1: Ball(g, 20, 39, 11); break;
                        case 2: Ball(g, 20, 39, 11); Ball(g, 20, 23, 8); break;
                        case 3: Ball(g, 20, 39, 11); Ball(g, 20, 23, 8); Ball(g, 20, 10, 6); break;
                        case 4: Full(g); break;
                        case 5:   // sagging
                            g.TranslateTransform(20, 50); g.RotateTransform(7); g.ScaleTransform(1.08f, 0.7f); g.TranslateTransform(-20, -50);
                            Full(g); break;
                        case 6:   // a lump in a puddle
                            Puddle(g, 34, 8);
                            Ball(g, 20, 42, 7);
                            Nose(g, 22, 42, 0.8f); Coal(g, 17, 40); Coal(g, 21, 38);
                            Scarf(g, 9, 44, false); break;
                        default:  // just a puddle with the leftovers
                            Puddle(g, 38, 6);
                            Nose(g, 21, 46, 0.8f); Coal(g, 13, 47); Coal(g, 16, 46); Coal(g, 27, 47);
                            Scarf(g, 6, 45, false); break;
                    }
                }
                return Downsample(big, W, H);
            }
        }

        public const int FishW = 22, FishH = 12, BucketW = 34, BucketH = 30, HoleW = 26, HoleH = 11;

        // A small heart with a soft white outline (floating up from a group hug).
        public static Bitmap RenderHeart(int w, int h, Color c)
        {
            using (var big = new Bitmap(Zoom.Px(w) * SS, Zoom.Px(h) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * Zoom.Z, SS * Zoom.Z);
                    BubbleArt.HeartAt(g, w / 2f, h / 2f, 1.32f, Color.FromArgb(235, 255, 255, 255));
                    BubbleArt.HeartAt(g, w / 2f, h / 2f + 0.2f, 1.05f, c);
                    using (var shine = new SolidBrush(Color.FromArgb(170, 255, 255, 255))) g.FillEllipse(shine, w / 2f - 3.6f, h / 2f - 3.6f, 2.2f, 1.6f);
                }
                return Downsample(big, w, h);
            }
        }

        // A tiny snowflake drifting down onto the huddle.
        public static Bitmap RenderFlake(int w, int h)
        {
            using (var big = new Bitmap(Zoom.Px(w) * SS, Zoom.Px(h) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * Zoom.Z, SS * Zoom.Z);
                    float cx = w / 2f, cy = h / 2f, r = 4.6f;
                    using (var edge = new Pen(Color.FromArgb(150, 110, 150, 200), 2.4f))
                    using (var arm = new Pen(Color.White, 1.3f))
                    {
                        edge.StartCap = edge.EndCap = arm.StartCap = arm.EndCap = LineCap.Round;
                        foreach (var pen in new[] { edge, arm })
                            for (int k = 0; k < 3; k++)
                            {
                                double a = k * Math.PI / 3 + Math.PI / 2;
                                float dx = (float)Math.Cos(a) * r, dy = (float)Math.Sin(a) * r;
                                g.DrawLine(pen, cx - dx, cy - dy, cx + dx, cy + dy);
                            }
                    }
                }
                return Downsample(big, w, h);
            }
        }

        // A music note floating up from a sing-along or a concert.
        public static Bitmap RenderNote(int w, int h)
        {
            using (var big = new Bitmap(Zoom.Px(w) * SS, Zoom.Px(h) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * Zoom.Z, SS * Zoom.Z);
                    foreach (var pass in new[] { 0, 1 })
                    {
                        var col = pass == 0 ? Color.FromArgb(230, 255, 255, 255) : Color.FromArgb(60, 70, 140);
                        float grow = pass == 0 ? 1.1f : 0;
                        using (var b = new SolidBrush(col))
                        using (var pen = new Pen(col, (pass == 0 ? 3.2f : 1.2f)))
                        {
                            pen.StartCap = pen.EndCap = LineCap.Round;
                            g.FillEllipse(b, 2.2f - grow, 8.4f - grow, 4.6f + 2 * grow, 3.6f + 2 * grow);
                            g.FillEllipse(b, 7.6f - grow, 7.2f - grow, 4.6f + 2 * grow, 3.6f + 2 * grow);
                            g.DrawLine(pen, 6.3f, 9.6f, 6.3f, 2.2f);
                            g.DrawLine(pen, 11.7f, 8.4f, 11.7f, 1.2f);
                            using (var beam = new Pen(col, pass == 0 ? 4.2f : 2.1f)) g.DrawLine(beam, 6.3f, 2.4f, 11.7f, 1.4f);
                        }
                    }
                }
                return Downsample(big, w, h);
            }
        }

        // Wobble's snow fort: a row of snow blocks at a time, then the battlements and a little flag... then a heap.
        public const int FortW = 84, FortH = 46, FortStages = 5;
        public static Bitmap RenderFort(int stage)
        {
            using (var big = new Bitmap(Zoom.Px(FortW) * SS, Zoom.Px(FortH) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * Zoom.Z, SS * Zoom.Z);
                    const float bw = 13, bh = 8, left = 9, floor = FortH - 1;
                    if (stage < 4)
                    {
                        int rows = Math.Min(3, stage + 1);
                        for (int r = 0; r < rows; r++)
                        {
                            float y = floor - bh * (r + 1);
                            float off = r % 2 == 0 ? 0 : bw / 2;
                            for (float x = left - off; x < FortW - left - 1; x += bw)
                            {
                                float x0 = Math.Max(left, x), x1 = Math.Min(FortW - left, x + bw);
                                if (x1 - x0 > 2) Block(g, x0, y, x1 - x0, bh, 0);
                            }
                        }
                        if (stage == 3)
                        {   // battlements and a little flag
                            float y = floor - bh * 4;
                            for (int k = 0; k < 4; k++) Block(g, left + k * 19, y + 1, 9, bh - 1, 0);
                            using (var pole = new Pen(Color.FromArgb(105, 70, 40), 1.1f)) g.DrawLine(pole, FortW - left - 4, y + 1, FortW - left - 4, y - 12);
                            using (var flag = new SolidBrush(Color.FromArgb(240, 180, 40)))
                                g.FillPolygon(flag, new[] { new PointF(FortW - left - 4, y - 12), new PointF(FortW - left + 5, y - 9), new PointF(FortW - left - 4, y - 6) });
                        }
                    }
                    else
                    {   // collapsed: a heap with blocks tumbled all round it
                        var mound = new RectangleF(10, floor - 15, FortW - 20, 22);
                        using (var b = new LinearGradientBrush(mound, Color.White, Color.FromArgb(200, 218, 238), 80f))
                            g.FillPie(b, mound.X, mound.Y, mound.Width, mound.Height * 1.4f, 180, 180);
                        float[][] lie = { new float[] { 6, -5, -20 }, new float[] { 18, -12, 15 }, new float[] { 34, -16, -8 }, new float[] { 50, -13, 25 },
                                          new float[] { 63, -6, -12 }, new float[] { 26, -6, 40 }, new float[] { 44, -6, -30 } };
                        foreach (var l in lie) Block(g, l[0], floor - 8 + l[1] + 8, bw, bh, l[2]);
                        using (var pole = new Pen(Color.FromArgb(105, 70, 40), 1.1f)) g.DrawLine(pole, 64, floor - 3, 76, floor - 10);
                        using (var flag = new SolidBrush(Color.FromArgb(240, 180, 40)))
                            g.FillPolygon(flag, new[] { new PointF(76, floor - 10), new PointF(80, floor - 3), new PointF(73, floor - 6) });
                    }
                }
                return Downsample(big, FortW, FortH);
            }
        }

        // Doodle's easel, with the family portrait on it: blank, pencil, blocked in, finished (in a gold frame).
        public const int EaselW = 58, EaselH = 60;
        public static Bitmap RenderEasel(int stage, Color[] hats, bool[] small)
        {
            using (var big = new Bitmap(Zoom.Px(EaselW) * SS, Zoom.Px(EaselH) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * Zoom.Z, SS * Zoom.Z);
                    using (var back = new Pen(Color.FromArgb(95, 62, 35), 2f)) g.DrawLine(back, 29, 30, 29, EaselH - 2);
                    using (var wood = new Pen(Color.FromArgb(150, 100, 55), 2.2f))
                    {
                        wood.StartCap = wood.EndCap = LineCap.Round;
                        g.DrawLine(wood, 14, 20, 6, EaselH - 1);
                        g.DrawLine(wood, 44, 20, 52, EaselH - 1);
                        g.DrawLine(wood, 7, 38, 51, 38);                       // the ledge
                    }
                    var cv = new RectangleF(3, 3, 52, 33);
                    using (var paper = new SolidBrush(Color.FromArgb(252, 248, 236))) g.FillRectangle(paper, cv);
                    int n = hats.Length;
                    float sp = 46f / Math.Max(1, n);
                    if (stage >= 2)
                    {
                        using (var sky = new LinearGradientBrush(new RectangleF(3, 3, 52, 22), Color.FromArgb(150, 200, 245), Color.FromArgb(215, 235, 252), 90f))
                            g.FillRectangle(sky, 3, 3, 52, 22);
                        using (var snow = new SolidBrush(Color.FromArgb(240, 246, 255))) g.FillRectangle(snow, 3, 25, 52, 11);
                    }
                    if (stage == 3) using (var sun = new SolidBrush(Color.FromArgb(255, 210, 80))) g.FillEllipse(sun, 44, 6, 7, 7);
                    using (var pencil = new Pen(Color.FromArgb(150, 120, 120, 130), 0.6f))
                    {
                        if (stage == 1) g.DrawLine(pencil, 4, 26, 54, 25);
                        for (int i = 0; i < n; i++)
                        {
                            float k = small[i] ? 0.72f : 1f;
                            float cx = 6 + sp * (i + 0.5f), w = Math.Min(sp - 1.5f, 9.5f) * k, h = 15 * k, bot = 33;
                            var body = new RectangleF(cx - w / 2, bot - h, w, h);
                            if (stage == 1) { g.DrawEllipse(pencil, body); g.DrawEllipse(pencil, cx - w * 0.3f, bot - h * 0.6f, w * 0.6f, h * 0.5f); continue; }
                            if (stage < 2) continue;
                            using (var blk = new SolidBrush(Color.FromArgb(35, 38, 48))) g.FillEllipse(blk, body);
                            if (stage < 3) continue;
                            using (var wht = new SolidBrush(Color.White)) g.FillEllipse(wht, cx - w * 0.3f, bot - h * 0.62f, w * 0.6f, h * 0.55f);
                            using (var org = new SolidBrush(Color.FromArgb(245, 150, 30)))
                            {
                                g.FillPolygon(org, new[] { new PointF(cx - 1.1f, bot - h * 0.72f), new PointF(cx + 1.1f, bot - h * 0.72f), new PointF(cx, bot - h * 0.6f) });
                                g.FillEllipse(org, cx - w * 0.42f, bot - 1.2f, w * 0.35f, 1.6f);
                                g.FillEllipse(org, cx + w * 0.07f, bot - 1.2f, w * 0.35f, 1.6f);
                            }
                            using (var eye = new SolidBrush(Color.White)) { g.FillEllipse(eye, cx - 2.2f * k, bot - h * 0.84f, 1.5f, 1.5f); g.FillEllipse(eye, cx + 0.7f * k, bot - h * 0.84f, 1.5f, 1.5f); }
                            if (hats[i].A > 0) using (var hat = new SolidBrush(hats[i])) g.FillPie(hat, cx - w * 0.42f, bot - h - 1.6f, w * 0.84f, 5f * k, 180, 180);
                        }
                    }
                    if (stage == 3)
                    {
                        using (var sig = new Pen(Color.FromArgb(160, 40, 60), 0.6f)) g.DrawBezier(sig, 44, 33.5f, 46, 31.5f, 48, 35, 51, 32.5f);   // signed
                        using (var frame = new Pen(Color.FromArgb(205, 160, 50), 2f)) g.DrawRectangle(frame, cv.X, cv.Y, cv.Width, cv.Height);
                    }
                    else using (var edge = new Pen(Color.FromArgb(160, 140, 110), 0.9f)) g.DrawRectangle(edge, cv.X, cv.Y, cv.Width, cv.Height);
                }
                return Downsample(big, EaselW, EaselH);
            }
        }

        // Wobble's little projects: a birdhouse, a sled, a bench. Stages 0-3 go together a piece at a time; 4 is in bits on the ground.
        public const int BuildW = 40, BuildH = 38, Builds = 3, BuildStages = 5;
        public static Bitmap RenderBuild(int kind, int stage)
        {
            using (var big = new Bitmap(Zoom.Px(BuildW) * SS, Zoom.Px(BuildH) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * Zoom.Z, SS * Zoom.Z);
                    float fl = BuildH - 1, cx = BuildW / 2f;
                    var wood = Color.FromArgb(176, 122, 70); var dark = Color.FromArgb(120, 78, 42);
                    var red = Color.FromArgb(205, 55, 50); var blue = Color.FromArgb(70, 120, 200);
                    if (kind == 0)
                    {   // birdhouse on a post
                        if (stage == 4)
                        {
                            Plank(g, cx - 14, fl - 2, 22, 3, wood, dark, -4);
                            Plank(g, cx + 2, fl - 7, 11, 9, Color.FromArgb(214, 170, 110), dark, 18);
                            Roof(g, cx - 15, fl - 4, 13, 5, red, 160);
                        }
                        else
                        {
                            Plank(g, cx - 1.6f, fl - 20, 3.2f, 20, wood, dark, 0);
                            if (stage >= 1) Plank(g, cx - 7, fl - 32, 14, 12, Color.FromArgb(214, 170, 110), dark, 0);
                            if (stage >= 2) Roof(g, cx - 10, fl - 32, 20, 8, red, 0);
                            if (stage >= 3)
                            {
                                using (var hole = new SolidBrush(Color.FromArgb(60, 40, 25))) g.FillEllipse(hole, cx - 2.4f, fl - 29, 4.8f, 4.8f);
                                using (var perch = new Pen(dark, 1.1f)) g.DrawLine(perch, cx, fl - 23, cx + 4, fl - 23);
                                using (var snow = new SolidBrush(Color.White)) g.FillEllipse(snow, cx - 7, fl - 41, 13, 3.4f);
                            }
                        }
                    }
                    else if (kind == 1)
                    {   // a little sled
                        if (stage == 4)
                        {
                            Runner(g, cx - 16, fl - 1, 0.8f, 12);
                            Plank(g, cx - 2, fl - 3, 9, 2.4f, wood, dark, 25);
                            Plank(g, cx + 8, fl - 2.5f, 9, 2.4f, wood, dark, -10);
                            Runner(g, cx + 2, fl - 1, 0.8f, -6);
                        }
                        else
                        {
                            Runner(g, cx - 15, fl - 1, 1f, 0);
                            if (stage >= 1) for (int k = 0; k < 4; k++) Plank(g, cx - 12 + k * 6.2f, fl - 9, 5.4f, 3, stage >= 3 && k % 2 == 1 ? red : wood, dark, 0);
                            if (stage >= 2)
                            {
                                using (var rope = new Pen(Color.FromArgb(225, 200, 140), 0.9f)) g.DrawBezier(rope, cx + 13, fl - 8, cx + 17, fl - 18, cx + 9, fl - 20, cx + 5, fl - 10);
                            }
                            if (stage >= 3) using (var snow = new SolidBrush(Color.White)) g.FillEllipse(snow, cx - 10, fl - 11.5f, 9, 2.6f);
                        }
                    }
                    else
                    {   // a bench
                        if (stage == 4)
                        {
                            Plank(g, cx - 16, fl - 3, 20, 3, wood, dark, -6);
                            Plank(g, cx + 2, fl - 3, 14, 3, wood, dark, 8);
                            Plank(g, cx - 4, fl - 7, 3, 9, dark, dark, 70);
                        }
                        else
                        {
                            var top = stage >= 3 ? blue : wood;
                            Plank(g, cx - 13, fl - 11, 3, 11, dark, dark, 0);
                            Plank(g, cx + 10, fl - 11, 3, 11, dark, dark, 0);
                            if (stage >= 1) Plank(g, cx - 16, fl - 14, 32, 3.4f, top, dark, 0);
                            if (stage >= 2)
                            {
                                Plank(g, cx - 15.5f, fl - 27, 2.6f, 27, dark, dark, 0);      // the back posts, right down to the ground
                                Plank(g, cx + 12.9f, fl - 27, 2.6f, 27, dark, dark, 0);
                                Plank(g, cx - 15, fl - 27, 30, 3.2f, top, dark, 0);
                                Plank(g, cx - 15, fl - 21, 30, 3.2f, top, dark, 0);
                            }
                            if (stage >= 3) using (var snow = new SolidBrush(Color.White)) { g.FillEllipse(snow, cx - 15, fl - 29.5f, 12, 3f); g.FillEllipse(snow, cx + 2, fl - 16, 10, 2.6f); }
                        }
                    }
                }
                return Downsample(big, BuildW, BuildH);
            }
        }

        static void Plank(Graphics g, float x, float y, float w, float h, Color c, Color edge, float angle)
        {
            var st = g.Save();
            if (angle != 0) { g.TranslateTransform(x + w / 2, y + h / 2); g.RotateTransform(angle); g.TranslateTransform(-(x + w / 2), -(y + h / 2)); }
            using (var b = new SolidBrush(c)) g.FillRectangle(b, x, y, w, h);
            using (var p = new Pen(edge, 0.7f)) g.DrawRectangle(p, x, y, w, h);
            g.Restore(st);
        }

        static void Roof(Graphics g, float x, float y, float w, float h, Color c, float angle)
        {
            var st = g.Save();
            if (angle != 0) { g.TranslateTransform(x + w / 2, y); g.RotateTransform(angle); g.TranslateTransform(-(x + w / 2), -y); }
            var pts = new[] { new PointF(x, y), new PointF(x + w, y), new PointF(x + w / 2, y - h) };
            using (var b = new SolidBrush(c)) g.FillPolygon(b, pts);
            using (var p = new Pen(Color.FromArgb(130, 35, 30), 0.8f)) g.DrawPolygon(p, pts);
            g.Restore(st);
        }

        static void Runner(Graphics g, float x, float y, float scale, float angle)
        {
            var st = g.Save();
            g.TranslateTransform(x, y);
            if (angle != 0) g.RotateTransform(angle);
            g.ScaleTransform(scale, scale);
            using (var p = new Pen(Color.FromArgb(150, 160, 175), 1.6f))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                g.DrawLine(p, 0, 0, 26, 0);
                g.DrawArc(p, 22, -8, 8, 8, 90, -180);
                g.DrawLine(p, 6, 0, 6, -5); g.DrawLine(p, 20, 0, 20, -5);
            }
            g.Restore(st);
        }

        // A snow pile to hide in: a little heap, a bigger heap, a proper mound.
        public const int PileW = 44, PileH = 30, PileStages = 3;
        public static Bitmap RenderPile(int stage)
        {
            using (var big = new Bitmap(Zoom.Px(PileW) * SS, Zoom.Px(PileH) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * Zoom.Z, SS * Zoom.Z);
                    float w = stage == 0 ? 20 : stage == 1 ? 32 : 42, h = stage == 0 ? 9 : stage == 1 ? 18 : 27;
                    float cx = PileW / 2f, bot = PileH - 0.5f;
                    var lumps = stage == 0 ? new[] { new[] { 0f, 1f, 1f } }
                              : stage == 1 ? new[] { new[] { -0.25f, 0.8f, 0.62f }, new[] { 0.22f, 1f, 0.66f } }
                              : new[] { new[] { -0.3f, 0.72f, 0.5f }, new[] { 0.28f, 0.8f, 0.52f }, new[] { 0f, 1f, 0.6f } };
                    foreach (var pass in new[] { 0, 1 })
                        foreach (var l in lumps)
                        {
                            float lw = w * l[2], lh = h * l[1], lx = cx + l[0] * w - lw / 2;
                            var r = new RectangleF(lx, bot - lh, lw, lh * 2);
                            if (pass == 0) using (var p = new Pen(Color.FromArgb(140, 162, 190), 1.6f)) g.DrawPie(p, r.X, r.Y, r.Width, r.Height, 180, 180);
                            else using (var b = new LinearGradientBrush(new RectangleF(lx, bot - lh, lw, lh + 0.1f), Color.White, Color.FromArgb(200, 218, 238), 80f))
                                g.FillPie(b, r.X, r.Y, r.Width, r.Height, 180, 180);
                        }
                    using (var sp = new SolidBrush(Color.FromArgb(200, 255, 255, 255)))
                        if (stage == 2) { g.FillEllipse(sp, cx - 10, bot - 21, 4, 2.4f); g.FillEllipse(sp, cx + 6, bot - 17, 3, 2f); }
                }
                return Downsample(big, PileW, PileH);
            }
        }

        // A little camera, held up by whoever's taking the photo.
        public const int CamW = 16, CamH = 12;
        public static Bitmap RenderCamera(bool right)
        {
            using (var big = new Bitmap(Zoom.Px(CamW) * SS, Zoom.Px(CamH) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * Zoom.Z, SS * Zoom.Z);
                    if (!right) { g.TranslateTransform(CamW, 0); g.ScaleTransform(-1, 1); }
                    using (var body = new SolidBrush(Color.FromArgb(60, 64, 76))) g.FillRectangle(body, 1.5f, 3.5f, 12, 7.5f);
                    using (var top = new SolidBrush(Color.FromArgb(60, 64, 76))) g.FillRectangle(top, 3.5f, 2f, 4, 2);
                    using (var lens = new SolidBrush(Color.FromArgb(40, 42, 50))) g.FillEllipse(lens, 10.5f, 4.6f, 5, 5.4f);
                    using (var glass = new SolidBrush(Color.FromArgb(120, 180, 240))) g.FillEllipse(glass, 11.8f, 5.8f, 2.6f, 3f);
                    using (var fl = new SolidBrush(Color.FromArgb(250, 240, 200))) g.FillRectangle(fl, 9.5f, 2.4f, 2.4f, 1.6f);
                    using (var edge = new Pen(Color.FromArgb(230, 255, 255, 255), 0.7f)) g.DrawRectangle(edge, 1.5f, 3.5f, 12, 7.5f);
                }
                return Downsample(big, CamW, CamH);
            }
        }

        static void Block(Graphics g, float x, float y, float w, float h, float angle)
        {
            var st = g.Save();
            if (angle != 0) { g.TranslateTransform(x + w / 2, y + h / 2); g.RotateTransform(angle); g.TranslateTransform(-(x + w / 2), -(y + h / 2)); }
            var rect = new RectangleF(x + 0.3f, y + 0.3f, w - 0.6f, h - 0.6f);
            using (var b = new LinearGradientBrush(rect, Color.White, Color.FromArgb(198, 216, 238), 75f)) g.FillRectangle(b, rect);
            using (var p = new Pen(Color.FromArgb(140, 162, 190), 0.8f)) g.DrawRectangle(p, rect.X, rect.Y, rect.Width, rect.Height);
            g.Restore(st);
        }

        // A soft little cloud of warm breath.
        public static Bitmap RenderPuff(int w, int h)
        {
            using (var big = new Bitmap(Zoom.Px(w) * SS, Zoom.Px(h) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * Zoom.Z, SS * Zoom.Z);
                    using (var b = new SolidBrush(Color.FromArgb(200, 245, 248, 255)))
                    {
                        g.FillEllipse(b, 1.5f, 4.5f, 6.5f, 6f);
                        g.FillEllipse(b, 4.5f, 2f, 7f, 7f);
                        g.FillEllipse(b, 7.5f, 5f, 5.5f, 5.5f);
                    }
                }
                return Downsample(big, w, h);
            }
        }

        // A little ice-fishing hole: 0 = just the hole, 1 = with the bobber, 2 = bobber dipping (ripples).
        public static Bitmap RenderHole(int kind)
        {
            using (var big = new Bitmap(Zoom.Px(HoleW) * SS, Zoom.Px(HoleH) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * Zoom.Z, SS * Zoom.Z);
                    var rim = new RectangleF(0.6f, 1.2f, HoleW - 1.2f, HoleH - 2.4f);
                    using (var b = new LinearGradientBrush(rim, Color.FromArgb(250, 253, 255), Color.FromArgb(190, 215, 240), 90f)) g.FillEllipse(b, rim);
                    using (var edge = new Pen(Color.FromArgb(150, 185, 220), 0.7f)) g.DrawEllipse(edge, rim);
                    var water = new RectangleF(5, 3.4f, HoleW - 10, HoleH - 6.4f);
                    using (var b = new LinearGradientBrush(water, Color.FromArgb(18, 45, 95), Color.FromArgb(45, 100, 165), 90f)) g.FillEllipse(b, water);
                    using (var shine = new Pen(Color.FromArgb(150, 160, 210, 255), 0.6f)) g.DrawArc(shine, water.X + 2, water.Y + 0.8f, water.Width - 4, water.Height - 1.4f, 20, 140);
                    float cx = HoleW / 2f, cy = HoleH / 2f;
                    if (kind == 2)
                        using (var ring = new Pen(Color.FromArgb(200, 210, 235, 255), 0.6f))
                        {
                            g.DrawEllipse(ring, cx - 3.5f, cy - 1.3f, 7, 2.6f);
                            g.DrawEllipse(ring, cx - 6, cy - 2, 12, 4);
                        }
                    if (kind >= 1)
                    {   // red-and-white bobber (just its top showing when a fish nibbles)
                        float top = kind == 2 ? cy - 0.6f : cy - 2.6f, h = kind == 2 ? 1.6f : 3.4f;
                        using (var red = new SolidBrush(Color.FromArgb(230, 50, 50))) g.FillEllipse(red, cx - 1.7f, top, 3.4f, h + 0.6f);
                        if (kind == 1) using (var white = new SolidBrush(Color.White)) g.FillPie(white, cx - 1.7f, top, 3.4f, h + 0.6f, 0, 180);
                    }
                }
                return Downsample(big, HoleW, HoleH);
            }
        }

        public const int BlanketW = 180, BlanketH = 14;

        // The truce picnic: a red-and-white checked blanket with a few fish laid out on it.
        public static Bitmap RenderBlanket(int w = BlanketW)
        {
            int h = BlanketH;
            using (var big = new Bitmap(Zoom.Px(w) * SS, Zoom.Px(h) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * Zoom.Z, SS * Zoom.Z);
                    var cloth = new[] { new PointF(10, 2), new PointF(w - 10, 2), new PointF(w - 1, h - 2), new PointF(1, h - 2) };
                    using (var white = new SolidBrush(Color.FromArgb(250, 246, 240))) g.FillPolygon(white, cloth);
                    var st = g.Save();
                    using (var clip = new GraphicsPath()) { clip.AddPolygon(cloth); g.SetClip(clip); }
                    using (var red = new SolidBrush(Color.FromArgb(150, 220, 50, 60)))
                    {
                        for (float x = 0; x < w; x += 12) g.FillRectangle(red, x, 0, 6, h);
                        for (float y = 2; y < h; y += 6) g.FillRectangle(red, 0, y, w, 3);
                    }
                    g.Restore(st);
                    using (var edge = new Pen(Color.FromArgb(170, 40, 45), 1.2f)) g.DrawPolygon(edge, cloth);
                    // a fish laid out every so often along it, a mug of cocoa in the middle
                    int n = Math.Max(1, (int)((w - 40) / 62f));
                    for (int i = 0; i < n; i++)
                    {
                        float fx = w / 2f + (i - (n - 1) / 2f) * 62f;
                        if (Math.Abs(fx - w / 2f) < 20) fx += fx >= w / 2f ? 22 : -22;
                        Art.Fish(g, fx, h / 2f, i % 2 == 0 ? 10 : 170, 18);
                    }
                    using (var mug = new SolidBrush(Color.FromArgb(245, 200, 90))) g.FillEllipse(mug, w / 2f - 4, 3, 8, 7);
                }
                return Downsample(big, w, h);
            }
        }

        // A fish flying through the air (thrown to someone at dinner).
        public static Bitmap RenderFish(bool right)
        {
            using (var big = new Bitmap(Zoom.Px(FishW) * SS, Zoom.Px(FishH) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * Zoom.Z, SS * Zoom.Z);
                    if (!right) { g.TranslateTransform(FishW, 0); g.ScaleTransform(-1, 1); }
                    Art.Fish(g, FishW / 2f, FishH / 2f, 0, 20);
                }
                return Downsample(big, FishW, FishH);
            }
        }

        // Waddles' bucket, full of fish.
        public static Bitmap RenderBucket()
        {
            using (var big = new Bitmap(Zoom.Px(BucketW) * SS, Zoom.Px(BucketH) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * Zoom.Z, SS * Zoom.Z);
                    Art.Fish(g, 11, 9, -115, 16);
                    Art.Fish(g, 23, 8, -65, 16);
                    Art.Fish(g, 17, 6, -92, 15);
                    var body = new[] { new PointF(4, 12), new PointF(30, 12), new PointF(27, 29), new PointF(7, 29) };
                    using (var b = new LinearGradientBrush(new RectangleF(4, 12, 26, 17), Color.FromArgb(130, 180, 228), Color.FromArgb(55, 95, 155), 0f))
                        g.FillPolygon(b, body);
                    using (var edge = new Pen(Color.FromArgb(35, 60, 100), 1.2f)) g.DrawPolygon(edge, body);
                    using (var hoop = new Pen(Color.FromArgb(225, 225, 235), 1.4f)) g.DrawLine(hoop, 5.6f, 21, 28.4f, 21);
                    using (var rim = new SolidBrush(Color.FromArgb(175, 210, 242))) g.FillRectangle(rim, 3, 11, 28, 3);
                    using (var edge = new Pen(Color.FromArgb(35, 60, 100), 0.9f)) g.DrawRectangle(edge, 3, 11, 28, 3);
                }
                return Downsample(big, BucketW, BucketH);
            }
        }

        public const int BallSize = 12;

        // A snowball for the snowball fight.
        public static Bitmap RenderBall()
        {
            using (var big = new Bitmap(Zoom.Px(BallSize) * SS, Zoom.Px(BallSize) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * Zoom.Z, SS * Zoom.Z);
                    var r = new RectangleF(1, 1, BallSize - 2, BallSize - 2);
                    using (var b = new LinearGradientBrush(r, Color.White, Color.FromArgb(185, 205, 230), 60f)) g.FillEllipse(b, r);
                    using (var edge = new Pen(Color.FromArgb(120, 140, 170), 0.8f)) g.DrawEllipse(edge, r);
                }
                return Downsample(big, BallSize, BallSize);
            }
        }

        public static Bitmap RenderRope(int w)
        {
            const int h = 12;
            using (var big = new Bitmap(Zoom.Px(w) * SS, Zoom.Px(h) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * Zoom.Z, SS * Zoom.Z);
                    using (var dark = new Pen(Color.FromArgb(110, 75, 40), 3.4f))
                    using (var light = new Pen(Color.FromArgb(200, 155, 95), 2f))
                    using (var twist = new Pen(Color.FromArgb(130, 90, 50), 1f))
                    {
                        g.DrawLine(dark, 0, 6, w, 6);
                        g.DrawLine(light, 0, 6, w, 6);
                        for (float x = 2; x < w; x += 4) g.DrawLine(twist, x, 5, x + 2, 7);
                    }
                    using (var red = new SolidBrush(Color.FromArgb(225, 45, 55)))
                        g.FillPolygon(red, new[] { new PointF(w / 2f - 3, 6), new PointF(w / 2f + 3, 6), new PointF(w / 2f + 1.5f, 11.5f), new PointF(w / 2f - 1.5f, 11.5f) });
                }
                return Downsample(big, w, h);
            }
        }

        static Bitmap Downsample(Bitmap big, int w, int h)
        {
            var small = new Bitmap(Zoom.Px(w), Zoom.Px(h), PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(small))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(big, new Rectangle(0, 0, Zoom.Px(w), Zoom.Px(h)));
            }
            return small;
        }

        static void Ball(Graphics g, float cx, float cy, float r)
        {
            var rect = new RectangleF(cx - r, cy - r, r * 2, r * 2);
            using (var b = new LinearGradientBrush(rect, Color.White, Color.FromArgb(200, 218, 238), 60f))
                g.FillEllipse(b, rect);
            using (var p = new Pen(Color.FromArgb(140, 162, 190), 0.8f))
                g.DrawEllipse(p, rect);
        }

        static void Full(Graphics g)
        {
            using (var twig = new Pen(Color.FromArgb(105, 70, 40), 1.3f))
            {
                twig.StartCap = twig.EndCap = LineCap.Round;
                g.DrawLine(twig, 14, 23, 3, 15); g.DrawLine(twig, 6, 17, 4, 13);
                g.DrawLine(twig, 26, 23, 37, 14); g.DrawLine(twig, 34, 16, 37, 18);
            }
            Ball(g, 20, 39, 11);
            Ball(g, 20, 23, 8);
            Ball(g, 20, 10, 6);
            Coal(g, 20, 21); Coal(g, 20, 26);                 // buttons
            Coal(g, 17.6f, 8.6f); Coal(g, 22.4f, 8.6f);       // eyes
            Nose(g, 20, 11, 1f);
            Scarf(g, 13.5f, 15, true);
            // knit hat with a pompom
            using (var hat = new SolidBrush(Color.FromArgb(60, 120, 210)))
                g.FillPie(hat, 14, 1, 12, 9, 180, 180);
            using (var band = new SolidBrush(Color.FromArgb(40, 90, 175)))
                g.FillRectangle(band, 13.6f, 4.6f, 12.8f, 1.8f);
            using (var pom = new SolidBrush(Color.FromArgb(245, 245, 250)))
                g.FillEllipse(pom, 18.6f, -0.2f, 2.8f, 2.8f);
        }

        static void Coal(Graphics g, float x, float y)
        {
            using (var b = new SolidBrush(Color.FromArgb(30, 30, 35))) g.FillEllipse(b, x - 1, y - 1, 2, 2);
        }

        static void Nose(Graphics g, float x, float y, float s)
        {
            using (var b = new SolidBrush(Color.FromArgb(245, 130, 20)))
                g.FillPolygon(b, new[] { new PointF(x, y - 1.2f * s), new PointF(x + 7 * s, y + 0.3f * s), new PointF(x, y + 1.2f * s) });
        }

        static void Scarf(Graphics g, float x, float y, bool worn)
        {
            using (var red = new SolidBrush(Color.FromArgb(215, 45, 55)))
            using (var stripe = new SolidBrush(Color.FromArgb(250, 235, 235)))
            {
                if (worn)
                {
                    g.FillRectangle(red, x, y, 13, 3);
                    g.FillRectangle(red, x + 9, y + 1, 3, 8);
                    g.FillRectangle(stripe, x + 9, y + 6, 3, 1);
                }
                else
                {   // lying flat in the puddle
                    g.FillRectangle(red, x, y, 12, 2.4f);
                    g.FillRectangle(stripe, x + 8, y, 1, 2.4f);
                }
            }
        }

        static void Puddle(Graphics g, float w, float h)
        {
            using (var b = new SolidBrush(Color.FromArgb(170, 185, 215, 245)))
                g.FillEllipse(b, 20 - w / 2, 50 - h - 0.5f, w, h);
            using (var p = new Pen(Color.FromArgb(150, 140, 175, 220), 0.7f))
                g.DrawEllipse(p, 20 - w / 2, 50 - h - 0.5f, w, h);
        }
    }

    // Props for the scenes: things to stand by and things to hold. Each is drawn at 4x and scaled down.
    static class PropArt
    {
        const int SS = 4;
        public const int BookW = 16, BookH = 11, StandW = 14, StandH = 30, StageW = 84, StageH = 9, AmpW = 22, AmpH = 20,
                         RampW = 50, RampH = 20, BoardW = 26, BoardH = 30, PoleW = 24, PoleH = 60, BasketW = 18, BasketH = 12,
                         YarnW = 9, YarnH = 9, BellW = 14, BellH = 7, Table3W = 36, Table3H = 15, StoolW = 16, StoolH = 10,
                         RibbonW = 16, RibbonH = 36, TeaW = 26, TeaH = 17, CardW = 14, CardH = 17, ToolW = 18, ToolH = 12,
                         PeaceW = 16, PeaceH = 22, FireW = 30, FireH = 24, FlagW = 20, FlagH = 34, DrumW = 18, DrumH = 15,
                         QuiltH = 20, CabinW = 90, CabinH = 70, MailW = 14, MailH = 26, MatW = 22, MatH = 5, FenceW = 40, FenceH = 16,
                         FlowerW = 24, FlowerH = 13, PineW = 22, PineH = 36, LampW = 16, LampH = 32, BankH = 9;

        public static Bitmap Make(int w, int h, Action<Graphics> draw)
        {
            using (var big = new Bitmap(Zoom.Px(w) * SS, Zoom.Px(h) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(SS * Zoom.Z, SS * Zoom.Z);
                    draw(g);
                }
                var small = new Bitmap(Zoom.Px(w), Zoom.Px(h), PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(small))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(big, new Rectangle(0, 0, Zoom.Px(w), Zoom.Px(h)));
                }
                return small;
            }
        }

        static SolidBrush B(int r, int g, int b) { return new SolidBrush(Color.FromArgb(r, g, b)); }
        static SolidBrush B(int a, int r, int g, int b) { return new SolidBrush(Color.FromArgb(a, r, g, b)); }
        static Pen Pn(int r, int g, int b, float w) { var p = new Pen(Color.FromArgb(r, g, b), w); p.StartCap = p.EndCap = LineCap.Round; return p; }
        static readonly Color Wood = Color.FromArgb(176, 122, 70), WoodDark = Color.FromArgb(118, 76, 40);

        static void Fill(Graphics g, Color c, params PointF[] pts) { using (var b = new SolidBrush(c)) g.FillPolygon(b, pts); }
        static PointF P(float x, float y) { return new PointF(x, y); }

        // Pebble's storybook: open in his flippers (0), shut on the ground (1)
        public static void Book(Graphics g, int f)
        {
            if (f == 0)
            {
                Fill(g, Color.FromArgb(150, 50, 45), P(0, 3), P(8, 1.6f), P(16, 3), P(16, 10.4f), P(8, 9.2f), P(0, 10.4f));
                Fill(g, Color.FromArgb(252, 246, 226), P(1, 3.4f), P(7.6f, 2.3f), P(7.6f, 8.7f), P(1, 9.6f));
                Fill(g, Color.FromArgb(246, 238, 214), P(8.4f, 2.3f), P(15, 3.4f), P(15, 9.6f), P(8.4f, 8.7f));
                using (var ln = Pn(170, 160, 150, 0.5f))
                    for (int k = 0; k < 3; k++) { g.DrawLine(ln, 2, 5 + k * 1.6f, 6.6f, 4.3f + k * 1.6f); g.DrawLine(ln, 9.4f, 4.3f + k * 1.6f, 14, 5 + k * 1.6f); }
                using (var st = B(240, 190, 60)) g.FillEllipse(st, 10.4f, 7.2f, 2, 2);    // a picture of a star
            }
            else
            {
                using (var c = B(150, 50, 45)) g.FillRectangle(c, 2, 6.5f, 12, 4);
                using (var pg = B(250, 244, 222)) g.FillRectangle(pg, 3, 7.2f, 10.6f, 1.6f);
                using (var st = B(240, 190, 60)) g.FillEllipse(st, 7, 8.8f, 1.6f, 1.2f);
            }
        }

        // Waddles' music stand
        public static void Stand(Graphics g, int f)
        {
            using (var leg = Pn(70, 72, 80, 1.1f)) { g.DrawLine(leg, 7, 18, 2, 29); g.DrawLine(leg, 7, 18, 12, 29); g.DrawLine(leg, 7, 18, 7, 29); g.DrawLine(leg, 7, 9, 7, 18); }
            Fill(g, Color.FromArgb(60, 62, 70), P(0.5f, 2), P(13.5f, 1), P(13.5f, 10), P(0.5f, 11));
            using (var sh = B(250, 248, 236)) g.FillRectangle(sh, 2, 0.5f, 10, 8.5f);
            using (var ln = Pn(150, 150, 160, 0.4f)) for (int k = 0; k < 4; k++) g.DrawLine(ln, 2.6f, 2 + k * 1.8f, 11.4f, 2 + k * 1.8f);
            using (var n = B(40, 40, 60)) { g.FillEllipse(n, 4, 3, 1.6f, 1.2f); g.FillEllipse(n, 7, 4.8f, 1.6f, 1.2f); g.FillEllipse(n, 9.4f, 2.4f, 1.6f, 1.2f); }
        }

        // Ziggy's stage: a low wooden platform with little lights along the front
        public static void Stage(Graphics g, int f)
        {
            using (var top = B(196, 146, 90)) g.FillRectangle(top, 0, 0, StageW, 3);
            using (var front = B(138, 92, 52)) g.FillRectangle(front, 0, 3, StageW, 6);
            using (var ln = Pn(110, 70, 38, 0.5f)) for (float x = 12; x < StageW; x += 14) g.DrawLine(ln, x, 3, x, 9);
            for (int k = 0; k < 7; k++)
                using (var bulb = B((k + f) % 2 == 0 ? 255 : 200, (k + f) % 2 == 0 ? 225 : 120, (k + f) % 3 == 0 ? 90 : 60)) g.FillEllipse(bulb, 5 + k * 12, 5, 2.4f, 2.4f);
        }

        // ...and his amp: the speaker thumps (1)
        public static void Amp(Graphics g, int f)
        {
            using (var box = B(40, 40, 46)) g.FillRectangle(box, 4, 1, 14, 18);
            using (var trim = Pn(120, 120, 130, 0.7f)) g.DrawRectangle(trim, 4, 1, 14, 18);
            float r = f == 1 ? 5.4f : 4.6f;
            using (var cone = B(25, 25, 30)) g.FillEllipse(cone, 11 - r, 11 - r, r * 2, r * 2);
            using (var ring = Pn(150, 150, 160, 0.6f)) g.DrawEllipse(ring, 11 - r, 11 - r, r * 2, r * 2);
            using (var dot = B(90, 90, 100)) g.FillEllipse(dot, 10, 10, 2, 2);
            using (var knob = B(230, 200, 80)) { g.FillEllipse(knob, 6, 2.6f, 1.6f, 1.6f); g.FillEllipse(knob, 9, 2.6f, 1.6f, 1.6f); }
            if (f == 1)
                using (var w = Pn(255, 255, 255, 0.7f)) { g.DrawArc(w, -1, 6, 6, 10, 120, 120); g.DrawArc(w, 17, 6, 6, 10, -60, 120); }
        }

        // Puddle's ice ramp (rising to the right)
        public static void Ramp(Graphics g, int f)
        {
            float bot = RampH - 0.5f;
            var shape = new[] { P(0, bot), P(RampW - 1, bot), P(RampW - 1, 2), P(RampW - 7, 2.6f) };
            using (var b = new LinearGradientBrush(new RectangleF(0, 2, RampW, RampH - 2), Color.FromArgb(235, 248, 255), Color.FromArgb(160, 205, 240), 90f))
                g.FillPolygon(b, shape);
            using (var bl = Pn(185, 215, 240, 0.6f))
                for (int i = 1; i < 4; i++) { float x = RampW * i / 4f; g.DrawLine(bl, x, bot - 0.5f, x, Math.Max(3, bot - (bot - 2.6f) * x / (RampW - 7)) + 1); }   // packed-snow blocks
            using (var e = Pn(120, 170, 215, 0.7f)) g.DrawPolygon(e, shape);
            using (var hi = Pn(255, 255, 255, 0.8f)) g.DrawLine(hi, 7, bot - 2.5f, RampW - 8, 4f);
        }

        // Juniper's tray: f steaming mugs on it (0-4)
        public const int TrayW = 40, TrayH = 13;
        public static void CocoaTray(Graphics g, int f)
        {
            using (var wood = B(170, 120, 75)) g.FillRectangle(wood, 1, TrayH - 3.5f, TrayW - 2, 3);
            using (var e = Pn(110, 70, 40, 0.8f)) g.DrawRectangle(e, 1, TrayH - 3.5f, TrayW - 2, 3);
            for (int i = 0; i < f; i++)
            {
                float x = 4 + i * 8.5f;
                using (var m = B(70, 170, 168)) g.FillRectangle(m, x, TrayH - 9.5f, 5.5f, 6);
                using (var r = Pn(30, 95, 98, 0.6f)) { g.DrawRectangle(r, x, TrayH - 9.5f, 5.5f, 6); g.DrawArc(r, x + 4.5f, TrayH - 8.5f, 3, 3.2f, -90, 180); }
                using (var c = B(120, 70, 40)) g.FillRectangle(c, x + 0.5f, TrayH - 9.2f, 4.6f, 1.2f);
            }
        }

        // ---- Flipmas: the tree (it can tip over), its decorations (each its own layer, same size, same spot), the star,
        // the presents under it, and the presents themselves (wrapped, then what's inside: one for each of the twelve)
        public const float TreeK = 1.5f;                     // the tree and all that's on it: drawn at the sizes below (x0), shown 1.5x
        const int TreeW0 = 180, TreeH0 = 104, DecoW0 = 72, DecoH0 = 100, TopStarW0 = 26;
        public const int TreeW = 270, TreeH = 156, DecoW = 108, DecoH = 150, TopStarW = 39, TopStarH = 39,
                         PresentsW = 100, PresentsH = 22, GiftW = 22, GiftH = 22, GiftItems = 4;
        public static readonly float[] TreeTilts = { 0, -12, -32, -62, 12, 32, 62, 6 };
        static readonly float[][] Tiers = { new float[] { 86, 34, 54 }, new float[] { 66, 28, 33 }, new float[] { 46, 21, 14 }, new float[] { 27, 13, 0 } };   // base, half-width, top

        public static Action<Graphics, int> Big(Action<Graphics, int> d) { return delegate (Graphics g, int f) { g.ScaleTransform(TreeK, TreeK); d(g, f); }; }
        public static int Tilt(float a) { for (int i = 0; i < TreeTilts.Length; i++) if (TreeTilts[i] == a) return i; return 0; }

        public static void Tree(Graphics g, int f)
        {
            var st = g.Save();
            g.TranslateTransform(TreeW0 / 2f, TreeH0 - 0.5f); g.RotateTransform(TreeTilts[f]); g.TranslateTransform(-DecoW0 / 2f, -(DecoH0 - 0.5f));
            float cx = DecoW0 / 2f;
            // the pot, and a bit of trunk
            using (var tr = B(110, 72, 40)) g.FillRectangle(tr, cx - 3, 82, 6, 8);
            var pot = new[] { P(cx - 11, 88), P(cx + 11, 88), P(cx + 8, DecoH0 - 0.5f), P(cx - 8, DecoH0 - 0.5f) };
            using (var b = new LinearGradientBrush(new RectangleF(cx - 11, 88, 22, 12), Color.FromArgb(225, 60, 55), Color.FromArgb(150, 25, 30), 0f)) g.FillPolygon(b, pot);
            using (var e = Pn(100, 20, 25, 0.7f)) g.DrawPolygon(e, pot);
            using (var gold = B(240, 195, 70)) g.FillRectangle(gold, cx - 10.4f, 90, 20.8f, 1.8f);
            using (var rim = B(240, 80, 75)) g.FillRectangle(rim, cx - 12, 87, 24, 2.2f);
            // four tiers of branches, bottom first, each with snow on its edge
            foreach (var t in Tiers)
            {
                float bs = t[0], hw = t[1], top = t[2];
                var pts = new List<PointF> { P(cx, top) };
                int n = (int)(hw / 3.2f) * 2;
                pts.Add(P(cx + hw, bs - 2));
                for (int k = 1; k < n; k++) pts.Add(P(cx + hw - k * 2 * hw / n, bs - (k % 2 == 0 ? 3.2f : 0)));
                pts.Add(P(cx - hw, bs - 2));
                using (var b = new LinearGradientBrush(new RectangleF(cx - hw - 1, top, hw * 2 + 2, bs - top + 1), Color.FromArgb(78, 170, 98), Color.FromArgb(22, 92, 52), 0f))
                    g.FillPolygon(b, pts.ToArray());
                using (var e = Pn(18, 66, 38, 0.7f)) g.DrawPolygon(e, pts.ToArray());
                using (var nd = Pn(30, 110, 62, 0.6f))
                {
                    g.DrawLine(nd, cx, top + 6, cx - hw * 0.45f, bs - 5); g.DrawLine(nd, cx, top + 6, cx + hw * 0.45f, bs - 5);
                    g.DrawLine(nd, cx, top + 10, cx, bs - 4);
                }
                using (var sn = B(240, 248, 255))
                {
                    for (int k = 0; k < 4; k++) g.FillEllipse(sn, cx - hw * 0.95f + k * hw * 0.34f, bs - 4.4f + (k % 2) * 0.9f, hw * 0.3f, 2.6f);
                    g.FillEllipse(sn, cx - hw * 0.55f, (top + bs) / 2, 3.2f, 1.8f);
                }
            }
            using (var sn = B(245, 250, 255)) g.FillEllipse(sn, cx - 3, 1, 6, 3.5f);
            g.Restore(st);
        }

        static void Swag(Graphics g, int tier, float lift, float dip, out PointF[] r)
        {
            var t = Tiers[tier]; float cx = DecoW0 / 2f, hw = t[1] * 0.86f, y = t[0] - lift;
            r = new[] { P(cx - hw, y - hw * 0.28f), P(cx - hw * 0.3f, y + dip), P(cx + hw * 0.3f, y + dip * 0.6f), P(cx + hw, y - hw * 0.12f) };
        }

        // the fairy lights: 0 off, 1-3 on (twinkling)
        public static void TreeLights(Graphics g, int f)
        {
            int k = 0;
            for (int tier = 0; tier < 4; tier++)
            {
                PointF[] r; Swag(g, tier, 9, 4, out r);
                using (var wire = Pn(30, 80, 45, 0.6f)) g.DrawBezier(wire, r[0], r[1], r[2], r[3]);
                int n = 6 - tier;
                for (int i = 0; i < n; i++)
                {
                    var p = Art.Bez(r, (i + 0.5f) / n);
                    bool bright = f > 0 && (k + f) % 3 == 0;
                    Art.Bulb(g, p.X, p.Y + 0.6f, bright ? 2.6f : 2.1f, Art.BulbCols[k % 5], f > 0);
                    k++;
                }
            }
        }

        // Waddles' garland: red beads, and little fish hanging off it
        public static void FishGarland(Graphics g, int f)
        {
            for (int tier = 0; tier < 3; tier += 2)
            {
                PointF[] r; Swag(g, tier, 17, 5, out r);
                using (var bead = B(215, 40, 50))
                using (var hi = B(255, 160, 160))
                    for (int i = 0; i <= 22; i++)
                    {
                        var p = Art.Bez(r, i / 22f);
                        g.FillEllipse(bead, p.X - 0.9f, p.Y - 0.9f, 1.8f, 1.8f);
                        g.FillEllipse(hi, p.X - 0.5f, p.Y - 0.6f, 0.6f, 0.5f);
                    }
                for (int i = 1; i <= 3; i++)
                {
                    var p = Art.Bez(r, i / 4f);
                    using (var th = Pn(150, 40, 50, 0.3f)) g.DrawLine(th, p.X, p.Y, p.X, p.Y + 2.2f);
                    Art.Fish(g, p.X, p.Y + 3.4f, i % 2 == 0 ? 8 : -8, 6.5f);
                }
            }
        }

        static readonly float[][] BaubleSpots = { new float[] { 16, 80 }, new float[] { 55, 81 }, new float[] { 35, 73 }, new float[] { 26, 60 },
                                                  new float[] { 47, 61 }, new float[] { 29, 40 }, new float[] { 44, 42 }, new float[] { 37, 22 } };
        static readonly Color[] BaubleCols = { Color.FromArgb(225, 45, 55), Color.FromArgb(60, 120, 225), Color.FromArgb(240, 185, 40), Color.FromArgb(160, 80, 210),
                                               Color.FromArgb(220, 225, 235), Color.FromArgb(225, 45, 55), Color.FromArgb(240, 185, 40), Color.FromArgb(255, 120, 190) };
        public static void Ball(Graphics g, float x, float y, Color c, float k = 0.42f)
        {
            var st = g.Save(); g.TranslateTransform(x, y); g.ScaleTransform(k, k); Art.Bauble(g, 0, 0, c); g.Restore(st);
        }

        // Puddle's baubles (f of them; the last is Doodle's, painted pink)
        public static void Baubles(Graphics g, int f)
        {
            for (int i = 0; i < f && i < BaubleSpots.Length; i++) Ball(g, BaubleSpots[i][0], BaubleSpots[i][1], BaubleCols[i]);
        }

        // Juniper's knitted stockings, one for each of them: red for the Waddlers, teal for the Floppers
        public static void Stockings(Graphics g, int f)
        {
            for (int i = 0; i < f; i++)
            {
                float x = 7.5f + i * 5f, y = 84 + (i % 2) * 1.2f;
                bool teal = i % 2 == 1;
                using (var b = teal ? B(60, 175, 170) : B(220, 50, 55))
                {
                    g.FillRectangle(b, x, y, 3, 5);
                    g.FillEllipse(b, x - 0.2f, y + 3.4f, 4.8f, 2.8f);
                }
                using (var st = teal ? Pn(255, 255, 255, 0.4f) : Pn(255, 230, 230, 0.4f)) g.DrawLine(st, x + 0.3f, y + 2.6f, x + 2.7f, y + 2.6f);
                using (var cuff = B(250, 250, 252)) g.FillRectangle(cuff, x - 0.5f, y - 1f, 4, 1.7f);
            }
        }

        static readonly float[][] CookieSpots = { new float[] { 22, 70 }, new float[] { 51, 70 }, new float[] { 26, 50 }, new float[] { 47, 30 } };
        // Mochi's gingerbread penguins (what's left of them)
        public static void Cookies(Graphics g, int f)
        {
            for (int i = 0; i < f && i < CookieSpots.Length; i++)
            {
                using (var th = Pn(200, 60, 60, 0.3f)) g.DrawLine(th, CookieSpots[i][0], CookieSpots[i][1] - 6, CookieSpots[i][0], CookieSpots[i][1] - 4);
                Art.Gingerbread(g, CookieSpots[i][0], CookieSpots[i][1], 0.36f, false);
            }
        }

        // Pearl's string of pearls, looped round the middle
        public static void PearlString(Graphics g, int f)
        {
            for (int tier = 1; tier < 3; tier++)
            {
                PointF[] r; Swag(g, tier, 14, 6, out r);
                using (var pearl = B(250, 248, 240))
                using (var sh = B(200, 205, 225))
                    for (int i = 0; i <= 18; i++)
                    {
                        var p = Art.Bez(r, i / 18f);
                        g.FillEllipse(sh, p.X - 0.95f, p.Y - 0.8f, 1.9f, 1.9f);
                        g.FillEllipse(pearl, p.X - 0.85f, p.Y - 0.95f, 1.6f, 1.6f);
                    }
            }
            Art.Sparkle(g, 22, 50, 2.2f); Art.Sparkle(g, 50, 30, 1.8f);
        }

        // Odds and ends: Pebble's sleepy moon (bit 0); Wobble's wrench, hung crooked (2) or put straight by Doodle (4)
        public static void TreeMisc(Graphics g, int f)
        {
            if ((f & 1) != 0)
            {
                using (var th = Pn(200, 200, 210, 0.3f)) g.DrawLine(th, 53, 63, 53, 66);
                using (var m = B(250, 220, 100)) g.FillEllipse(m, 49.5f, 65.5f, 7, 7);
                using (var cut = B(30, 105, 60)) g.FillEllipse(cut, 52, 64.5f, 6, 6);
                using (var cap = B(70, 100, 200)) g.FillPolygon(cap, new[] { P(50, 67), P(53, 65), P(48.5f, 63.5f) });
            }
            int w = f >> 1;
            if (w > 0)
            {
                var st = g.Save(); g.TranslateTransform(21, 47); g.RotateTransform(w == 1 ? 58 : 0);
                using (var th = Pn(200, 200, 210, 0.3f)) g.DrawLine(th, 0, -3, 0, -1);
                using (var steel = new LinearGradientBrush(new RectangleF(-2, -1, 4, 9), Color.FromArgb(235, 240, 248), Color.FromArgb(140, 150, 165), 0f))
                {
                    g.FillRectangle(steel, -0.8f, 1.5f, 1.6f, 6);
                    g.FillEllipse(steel, -2, -1, 4, 3.4f);
                }
                using (var gap = B(30, 100, 58)) g.FillRectangle(gap, -0.6f, -1.2f, 1.2f, 1.6f);
                g.Restore(st);
                if (w == 2) Art.Sparkle(g, 25, 46, 1.8f);
            }
            if ((f & 8) != 0)
            {   // Doodle's paint: dabs of colour on the branches, and polka dots on the pot
                float[][] dabs = { new float[] { 31, 84 }, new float[] { 43, 67 }, new float[] { 36, 51 }, new float[] { 18, 74 }, new float[] { 57, 73 }, new float[] { 40, 33 }, new float[] { 30, 64 } };
                Color[] cs = { Color.FromArgb(240, 110, 180), Color.FromArgb(80, 140, 230), Color.FromArgb(250, 210, 60), Color.FromArgb(165, 95, 220), Color.FromArgb(255, 150, 60), Color.FromArgb(110, 220, 190) };
                for (int i = 0; i < dabs.Length; i++)
                    using (var b = new SolidBrush(cs[i % cs.Length]))
                    {
                        g.FillEllipse(b, dabs[i][0] - 1.6f, dabs[i][1] - 1.1f, 3.2f, 2.3f);
                        g.FillRectangle(b, dabs[i][0] - 0.3f, dabs[i][1], 0.6f, 1.6f);                   // a drip
                    }
                float cx = DecoW0 / 2f;
                using (var w2 = B(250, 250, 252)) { g.FillEllipse(w2, cx - 7, 93, 2.4f, 2.4f); g.FillEllipse(w2, cx - 1.2f, 95, 2.4f, 2.4f); g.FillEllipse(w2, cx + 4.6f, 93, 2.4f, 2.4f); }
                using (var pk = B(255, 160, 205)) { g.FillEllipse(pk, cx - 4, 96, 1.8f, 1.8f); g.FillEllipse(pk, cx + 2.2f, 96, 1.8f, 1.8f); }
            }
        }

        // The star: 0 just put up, 1-2 twinkling
        public static void TopStar(Graphics g, int f)
        {
            float c = TopStarW0 / 2f;
            Art.BigStar(g, c, c + 1, f == 0 ? 8.5f : 9f, true);
            if (f == 1) { Art.Sparkle(g, 4, 5, 2.6f); Art.Sparkle(g, 22, 19, 2f); }
            if (f == 2) { Art.Sparkle(g, 22, 4, 2.4f); Art.Sparkle(g, 3.5f, 20, 2f); }
        }

        static readonly Color[][] Wraps = {
            new[] { Color.FromArgb(220, 45, 55), Color.FromArgb(245, 205, 80) },      // red, gold ribbon
            new[] { Color.FromArgb(55, 165, 160), Color.FromArgb(250, 250, 250) },    // teal, white
            new[] { Color.FromArgb(50, 150, 80), Color.FromArgb(225, 45, 55) },       // green, red
            new[] { Color.FromArgb(240, 190, 60), Color.FromArgb(200, 40, 60) } };    // gold, red
        static void Box(Graphics g, float cx, float bot, float w, float h, int wrap)
        {
            var c = Wraps[wrap % 4];
            using (var b = new LinearGradientBrush(new RectangleF(cx - w / 2, bot - h, w, h + 0.5f), Art.Tint(c[0], 35), Art.Tint(c[0], -30), 90f)) g.FillRectangle(b, cx - w / 2, bot - h, w, h);
            using (var e = new Pen(Art.Tint(c[0], -80), 0.5f)) g.DrawRectangle(e, cx - w / 2, bot - h, w, h);
            using (var rb = new SolidBrush(c[1]))
            {
                g.FillRectangle(rb, cx - w * 0.09f, bot - h, w * 0.18f, h);
                g.FillRectangle(rb, cx - w / 2, bot - h * 0.6f, w, h * 0.17f);
                g.FillEllipse(rb, cx - w * 0.34f, bot - h - w * 0.2f, w * 0.32f, w * 0.24f);
                g.FillEllipse(rb, cx + w * 0.02f, bot - h - w * 0.2f, w * 0.32f, w * 0.24f);
            }
        }

        static readonly float[][] PileSpots = {
            new float[] { 30, 16, 11, 8 }, new float[] { 70, 16, 12, 9 }, new float[] { 42, 17, 9, 11 }, new float[] { 58, 16, 10, 7 }, new float[] { 18, 17, 9, 7 }, new float[] { 83, 17, 10, 8 },
            new float[] { 24, 21, 12, 8 }, new float[] { 76, 21, 11, 9 }, new float[] { 38, 21, 10, 6 }, new float[] { 62, 21, 13, 7 }, new float[] { 10, 21, 8, 6 }, new float[] { 90, 21, 9, 6 } };
        // The presents under the tree (f of them)
        public static void Presents(Graphics g, int f)
        {
            for (int i = 0; i < f && i < PileSpots.Length; i++) Box(g, PileSpots[i][0], PileSpots[i][1], PileSpots[i][2], PileSpots[i][3], i);
        }

        // A present: 0-3 wrapped, then what was inside (4 + who it's for, in the book's order)
        public static void Gift(Graphics g, int f)
        {
            float c = GiftW / 2f;
            if (f < GiftItems) { Box(g, c, GiftH - 2, 15, 12, f); return; }
            switch (f - GiftItems)
            {
                case 0:   // Pebble: a big soft pillow with stars on
                    using (var b = new LinearGradientBrush(new RectangleF(2, 6, 18, 12), Color.FromArgb(170, 195, 245), Color.FromArgb(95, 125, 210), 90f))
                    using (var path = new GraphicsPath())
                    {
                        path.AddBezier(2, 8, 7, 5.5f, 15, 5.5f, 20, 8); path.AddBezier(20, 8, 21.5f, 12, 21.5f, 14, 20, 18);
                        path.AddBezier(20, 18, 15, 16.5f, 7, 16.5f, 2, 18); path.AddBezier(2, 18, 0.5f, 14, 0.5f, 12, 2, 8);
                        g.FillPath(b, path);
                        using (var e = Pn(60, 85, 160, 0.6f)) g.DrawPath(e, path);
                    }
                    using (var st = B(255, 240, 150)) { Art.Sparkle(g, 7, 11, 1.8f); Art.Sparkle(g, 14, 13.5f, 1.5f); }
                    break;
                case 1:   // Waddles: a new songbook
                {
                    var st = g.Save(); g.TranslateTransform(c, 12); g.ScaleTransform(0.55f, 0.55f); Art.Songbook(g, 0, 0); g.Restore(st);
                    using (var gold = B(240, 195, 70)) { g.FillEllipse(gold, 15, 3, 2.6f, 2); g.FillRectangle(gold, 17, 0, 0.6f, 4); }
                    break;
                }
                case 2:   // Wobble: a shiny new wrench
                {
                    var st = g.Save(); g.TranslateTransform(c, 11.5f); g.RotateTransform(-38);
                    using (var steel = new LinearGradientBrush(new RectangleF(-3, -10, 6, 20), Color.FromArgb(245, 248, 255), Color.FromArgb(130, 140, 160), 0f))
                    {
                        g.FillRectangle(steel, -1.6f, -4, 3.2f, 13);
                        g.FillEllipse(steel, -4, -10, 8, 7);
                    }
                    using (var e = Pn(90, 95, 110, 0.5f)) { g.DrawRectangle(e, -1.6f, -4, 3.2f, 13); g.DrawEllipse(e, -4, -10, 8, 7); }
                    using (var gap = B(255, 255, 255)) g.FillRectangle(gap, -1.2f, -10.5f, 2.4f, 3.6f);
                    using (var grip = B(220, 50, 50)) g.FillRectangle(grip, -1.9f, 4, 3.8f, 5.5f);
                    g.Restore(st);
                    Art.Sparkle(g, 17, 5, 2.4f); Art.Sparkle(g, 5, 17, 1.8f);
                    break;
                }
                case 3:   // Puddle: racing goggles, with a go-faster stripe
                    using (var strap = Pn(40, 150, 160, 1.6f)) g.DrawBezier(strap, 1, 12, 4, 5, 18, 5, 21, 12);
                    using (var lens = B(200, 140, 225, 255))
                    using (var rim = Pn(20, 110, 130, 1f))
                    {
                        g.FillEllipse(lens, 3.5f, 9, 7, 6); g.DrawEllipse(rim, 3.5f, 9, 7, 6);
                        g.FillEllipse(lens, 11.5f, 9, 7, 6); g.DrawEllipse(rim, 11.5f, 9, 7, 6);
                        g.DrawLine(rim, 10.5f, 11.5f, 11.5f, 11.5f);
                    }
                    using (var red = Pn(230, 50, 60, 0.9f)) { g.DrawLine(red, 4, 17, 9, 17); g.DrawLine(red, 12, 17, 17, 17); }
                    using (var sh = B(240, 255, 255)) { g.FillEllipse(sh, 5, 10, 2, 1.5f); g.FillEllipse(sh, 13, 10, 2, 1.5f); }
                    break;
                case 4:   // Ziggy: a record
                    using (var vin = B(25, 25, 30)) g.FillEllipse(vin, 2, 2, 18, 18);
                    using (var gr = Pn(70, 70, 80, 0.35f)) { g.DrawEllipse(gr, 4, 4, 14, 14); g.DrawEllipse(gr, 5.5f, 5.5f, 11, 11); }
                    using (var lab = B(225, 50, 60)) g.FillEllipse(lab, 8, 8, 6, 6);
                    using (var hole = B(250, 250, 250)) g.FillEllipse(hole, 10.5f, 10.5f, 1, 1);
                    using (var sh = Pn(160, 160, 175, 0.6f)) g.DrawArc(sh, 3.5f, 3.5f, 15, 15, 200, 50);
                    break;
                case 5:   // Pip: a kite
                {
                    var tip = new[] { P(11, 1), P(18, 8), P(11, 16), P(4, 8) };
                    using (var r = B(235, 60, 60)) g.FillPolygon(r, new[] { tip[0], tip[1], P(11, 8) });
                    using (var y = B(255, 205, 40)) g.FillPolygon(y, new[] { tip[1], tip[2], P(11, 8) });
                    using (var gn = B(60, 170, 90)) g.FillPolygon(gn, new[] { tip[2], tip[3], P(11, 8) });
                    using (var bl = B(60, 130, 235)) g.FillPolygon(bl, new[] { tip[3], tip[0], P(11, 8) });
                    using (var e = Pn(60, 50, 40, 0.5f)) { g.DrawPolygon(e, tip); g.DrawLine(e, 11, 1, 11, 16); g.DrawLine(e, 4, 8, 18, 8); }
                    using (var tail = Pn(90, 80, 70, 0.5f)) g.DrawBezier(tail, 11, 16, 8, 18, 14, 19, 10, 21.5f);
                    using (var bow = B(235, 60, 60)) { g.FillEllipse(bow, 8.5f, 17.3f, 2.2f, 1.4f); g.FillEllipse(bow, 11.2f, 18.8f, 2.2f, 1.4f); }
                    break;
                }
                case 6:   // Bubbles: a brass compass
                    using (var brass = new LinearGradientBrush(new RectangleF(2, 2, 18, 18), Color.FromArgb(250, 215, 120), Color.FromArgb(160, 110, 35), 45f)) g.FillEllipse(brass, 2.5f, 3, 17, 17);
                    using (var face = B(245, 240, 225)) g.FillEllipse(face, 5, 5.5f, 12, 12);
                    using (var tk = Pn(120, 100, 70, 0.4f)) { g.DrawLine(tk, 11, 6, 11, 7.5f); g.DrawLine(tk, 11, 15.5f, 11, 17); g.DrawLine(tk, 5.5f, 11.5f, 7, 11.5f); g.DrawLine(tk, 15, 11.5f, 16.5f, 11.5f); }
                    using (var n = B(220, 40, 40)) g.FillPolygon(n, new[] { P(11, 6.5f), P(12.4f, 11.5f), P(9.6f, 11.5f) });
                    using (var so = B(70, 70, 90)) g.FillPolygon(so, new[] { P(9.6f, 11.5f), P(12.4f, 11.5f), P(11, 16.5f) });
                    using (var ring = B(250, 215, 120)) g.FillEllipse(ring, 9.5f, 0.5f, 3, 3);
                    using (var gl = B(150, 255, 255, 255)) g.FillEllipse(gl, 6.5f, 6.5f, 4, 2.5f);
                    break;
                case 7:   // Juniper: yarn, and needles
                    using (var t1 = B(70, 175, 170)) g.FillEllipse(t1, 2, 8, 11, 11);
                    using (var p1 = B(240, 130, 170)) g.FillEllipse(p1, 10, 9, 10, 10);
                    using (var w1 = Pn(35, 120, 118, 0.5f)) { g.DrawArc(w1, 3, 9, 9, 9, 200, 120); g.DrawArc(w1, 4, 11, 7, 7, 20, 120); }
                    using (var w2 = Pn(190, 80, 120, 0.5f)) { g.DrawArc(w2, 11, 10, 8, 8, 200, 120); g.DrawArc(w2, 12, 12, 6, 6, 20, 120); }
                    using (var nd = Pn(200, 160, 100, 0.8f)) { g.DrawLine(nd, 6, 2, 16, 14); g.DrawLine(nd, 16, 2, 6, 14); }
                    using (var knob = B(230, 60, 60)) { g.FillEllipse(knob, 5, 1, 2, 2); g.FillEllipse(knob, 15, 1, 2, 2); }
                    break;
                case 8:   // Bolt: a dumbbell
                    using (var bar = B(150, 155, 165)) g.FillRectangle(bar, 4, 10.4f, 14, 1.8f);
                    using (var wt = new LinearGradientBrush(new RectangleF(0, 4, 22, 14), Color.FromArgb(240, 80, 80), Color.FromArgb(150, 25, 30), 90f))
                    { g.FillRectangle(wt, 1.5f, 5.5f, 4, 11.5f); g.FillRectangle(wt, 16.5f, 5.5f, 4, 11.5f); g.FillRectangle(wt, 5.2f, 7.5f, 1.6f, 7.5f); g.FillRectangle(wt, 15.2f, 7.5f, 1.6f, 7.5f); }
                    using (var e = Pn(110, 20, 25, 0.5f)) { g.DrawRectangle(e, 1.5f, 5.5f, 4, 11.5f); g.DrawRectangle(e, 16.5f, 5.5f, 4, 11.5f); }
                    break;
                case 9:   // Doodle: a paint palette and brush
                    using (var wood = new LinearGradientBrush(new RectangleF(1, 4, 20, 15), Color.FromArgb(225, 180, 120), Color.FromArgb(170, 120, 70), 90f))
                    using (var path = new GraphicsPath())
                    {
                        path.AddEllipse(1, 5, 20, 14);
                        g.FillPath(wood, path);
                        using (var e = Pn(120, 80, 40, 0.5f)) g.DrawPath(e, path);
                    }
                    using (var hole = B(255, 255, 255)) g.FillEllipse(hole, 4, 12.5f, 3, 3);
                    Color[] dabs = { Color.FromArgb(225, 45, 55), Color.FromArgb(60, 120, 225), Color.FromArgb(245, 200, 50), Color.FromArgb(60, 170, 90), Color.FromArgb(240, 120, 190) };
                    for (int i = 0; i < 5; i++) using (var d = new SolidBrush(dabs[i])) g.FillEllipse(d, 7 + i * 2.6f, 7 + (i % 2) * 2.5f, 2.6f, 2.2f);
                    using (var brush = Pn(150, 100, 55, 1f)) g.DrawLine(brush, 12, 20, 20, 2.5f);
                    using (var tipb = B(60, 120, 225)) g.FillEllipse(tipb, 19, 1, 2.2f, 2.6f);
                    break;
                case 10:  // Mochi: a fish, with a bow on
                    Art.Fish(g, c, 12, -12, 19);
                    using (var bow = B(225, 45, 60)) { g.FillEllipse(bow, 7.5f, 7.2f, 3, 2); g.FillEllipse(bow, 10.5f, 7.6f, 3, 2); g.FillEllipse(bow, 9.6f, 7.8f, 1.4f, 1.4f); }
                    break;
                default:  // Pearl: a snow globe with a tiny tree in it
                    using (var bs = new LinearGradientBrush(new RectangleF(4, 15, 14, 6), Color.FromArgb(200, 140, 90), Color.FromArgb(130, 80, 45), 90f))
                        g.FillPolygon(bs, new[] { P(5, 16), P(17, 16), P(18.5f, 21), P(3.5f, 21) });
                    using (var glass = B(110, 190, 225, 250)) g.FillEllipse(glass, 3.5f, 1.5f, 15, 15);
                    using (var tr = B(40, 130, 70)) g.FillPolygon(tr, new[] { P(c, 6), P(c + 3.5f, 13.5f), P(c - 3.5f, 13.5f) });
                    using (var st2 = B(245, 200, 60)) g.FillEllipse(st2, c - 0.8f, 5, 1.6f, 1.6f);
                    using (var sn = B(255, 255, 255)) { g.FillEllipse(sn, 6.5f, 6, 1, 1); g.FillEllipse(sn, 14.5f, 8, 1, 1); g.FillEllipse(sn, 8, 11, 0.9f, 0.9f); g.FillEllipse(sn, 13.5f, 12.5f, 0.9f, 0.9f); }
                    using (var e = Pn(140, 170, 200, 0.5f)) g.DrawEllipse(e, 3.5f, 1.5f, 15, 15);
                    using (var sh = B(200, 255, 255, 255)) g.FillEllipse(sh, 6, 3.5f, 4, 2.5f);
                    break;
            }
        }

        // Doodle's sketches, in pencil (with a dab of coloured pencil). f = what she saw.
        public const int PageW = 38, PageH = 31, Sketches = 12;
        public static readonly string[] SketchNames = {
            "Wobble on the ice", "The map, upside down", "The great fish heist", "Two snow angels", "Bolt, flexing",
            "Puddle on her rink", "Pip doing the warm-up", "Mochi, full", "The huddle", "Our snowman", "Cocoa with Juniper", "Flipmas" };
        public static void SketchPage(Graphics g, int f)
        {
            using (var pg = B(253, 251, 243)) g.FillRectangle(pg, 0.5f, 2, PageW - 1, PageH - 2.5f);
            using (var e = Pn(160, 150, 130, 0.7f)) g.DrawRectangle(e, 0.5f, 2, PageW - 1.5f, PageH - 3);
            using (var ring = Pn(120, 120, 130, 0.8f)) for (int i = 0; i < 7; i++) g.DrawEllipse(ring, 3.5f + i * 5, 0.5f, 2.5f, 3);
            var pc = Pn(75, 75, 90, 0.75f);
            float fl = PageH - 5;                                                   // the ground line
            switch (f)
            {
                case 0:   // flat on his face on the ice, seeing stars
                    using (var ice = Pn(110, 170, 220, 0.8f)) g.DrawEllipse(ice, 5, fl - 2, 28, 4);
                    SketchPeng(g, pc, 14, fl - 1, 1f, 2);
                    Star(g, pc, 22, fl - 12); Star(g, pc, 28, fl - 15); Star(g, pc, 33, fl - 11);
                    break;
                case 1:   // the map upside down... ?
                    SketchPeng(g, pc, 15, fl, 1f, 0);
                    g.DrawRectangle(pc, 18, fl - 14, 10, 8);
                    using (var red = Pn(220, 60, 60, 0.8f)) { g.DrawLine(red, 21, fl - 12, 23, fl - 8); g.DrawLine(red, 23, fl - 12, 21, fl - 8); }
                    using (var red = Pn(220, 60, 60, 0.9f)) { g.DrawLine(red, 26, fl - 13, 26, fl - 8); g.DrawLine(red, 24.5f, fl - 9.5f, 26, fl - 8); g.DrawLine(red, 27.5f, fl - 9.5f, 26, fl - 8); }
                    QMark(g, pc, 30, fl - 22);
                    g.DrawLine(pc, 3, fl, 35, fl);
                    break;
                case 2:   // off he slides, fish and all
                    SketchPeng(g, pc, 13, fl - 1, 1f, 2);
                    using (var fish = Pn(240, 140, 60, 0.9f)) { g.DrawEllipse(fish, 30, fl - 9, 6, 3); g.DrawLine(fish, 30, fl - 7.5f, 28, fl - 9); g.DrawLine(fish, 30, fl - 7.5f, 28, fl - 6); }
                    g.DrawLine(pc, 2, fl - 3, 6, fl - 3); g.DrawLine(pc, 1, fl - 6, 5.5f, fl - 6); g.DrawLine(pc, 2.5f, fl - 9, 6, fl - 9);
                    break;
                case 3:   // two snow angels, one neat, one... not
                    using (var bl = Pn(120, 170, 225, 0.8f))
                    {
                        g.DrawEllipse(bl, 3, fl - 12, 7, 5); g.DrawEllipse(bl, 10, fl - 12, 7, 5); g.DrawEllipse(bl, 7.5f, fl - 8, 5, 6); g.DrawEllipse(bl, 8, fl - 15, 4, 3.5f);
                        g.DrawEllipse(bl, 20, fl - 11, 8, 6); g.DrawEllipse(bl, 28, fl - 14, 5, 4); g.DrawEllipse(bl, 24.5f, fl - 8, 6, 6); g.DrawEllipse(bl, 26, fl - 16, 4, 3.5f);
                    }
                    g.DrawLine(pc, 3, fl, 35, fl);
                    break;
                case 4:   // FLEX
                    SketchPeng(g, pc, 19, fl, 1.15f, 1);
                    using (var dr = Pn(110, 170, 220, 0.8f)) { g.DrawEllipse(dr, 9, fl - 20, 1.6f, 2.4f); g.DrawEllipse(dr, 28, fl - 18, 1.6f, 2.4f); }
                    g.DrawLine(pc, 3, fl, 35, fl);
                    break;
                case 5:   // gliding, a swirl behind her
                    SketchPeng(g, pc, 20, fl, 1f, 4);
                    using (var ice = Pn(110, 170, 220, 0.8f)) { g.DrawEllipse(ice, 4, fl - 1.5f, 30, 3.5f); g.DrawBezier(ice, 6, fl - 6, 9, fl - 11, 13, fl - 3, 15, fl - 8); }
                    break;
                case 6:   // the big one and the little one, both arms up
                    SketchPeng(g, pc, 13, fl, 1.05f, 1);
                    SketchPeng(g, pc, 26, fl, 0.7f, 1);
                    g.DrawLine(pc, 3, fl, 35, fl);
                    break;
                case 7:   // sat down, full, zzz; what's left of the fish
                    SketchPeng(g, pc, 15, fl, 1f, 3);
                    g.DrawLine(pc, 23, fl - 1, 33, fl - 1);
                    for (int i = 0; i < 4; i++) g.DrawLine(pc, 25 + i * 2, fl - 3, 25 + i * 2, fl + 1);
                    g.DrawLine(pc, 33, fl - 1, 35, fl - 3); g.DrawLine(pc, 33, fl - 1, 35, fl + 1);
                    Zed(g, pc, 22, fl - 18, 3); Zed(g, pc, 26, fl - 22, 2.2f);
                    break;
                case 8:   // all squashed together, snow falling
                    for (int i = 0; i < 5; i++) SketchPeng(g, pc, 7 + i * 6, fl, i == 2 ? 0.75f : 0.9f, 0);
                    using (var sn = Pn(140, 170, 210, 0.7f)) { Star(g, sn, 6, 7); Star(g, sn, 18, 5); Star(g, sn, 31, 8); }
                    g.DrawLine(pc, 2, fl, 36, fl);
                    break;
                case 9:   // our snowman
                    g.DrawEllipse(pc, 13, fl - 9, 12, 9); g.DrawEllipse(pc, 14.5f, fl - 16, 9, 7.5f); g.DrawEllipse(pc, 16, fl - 22, 6, 6);
                    using (var hat = B(200, 60, 60)) g.FillRectangle(hat, 16.5f, fl - 25.5f, 5, 3.5f);
                    g.DrawLine(pc, 14.5f, fl - 13, 9, fl - 17); g.DrawLine(pc, 23.5f, fl - 13, 29, fl - 16);
                    using (var nose = Pn(240, 140, 60, 0.9f)) g.DrawLine(nose, 19, fl - 19, 22, fl - 18.5f);
                    g.DrawLine(pc, 3, fl, 35, fl);
                    break;
                case 11:  // Flipmas: the tree, the star, two of them cheering
                    using (var gr = Pn(70, 150, 90, 0.8f))
                        g.DrawLines(gr, new[] { P(19, fl - 25), P(12.5f, fl - 14), P(15.5f, fl - 14), P(9, fl - 3.5f), P(29, fl - 3.5f), P(22.5f, fl - 14), P(25.5f, fl - 14), P(19, fl - 25) });
                    g.DrawLine(pc, 17.5f, fl - 3.5f, 17.5f, fl); g.DrawLine(pc, 20.5f, fl - 3.5f, 20.5f, fl);
                    using (var gold = Pn(235, 175, 30, 0.8f)) { Star(g, gold, 19, fl - 27); g.DrawEllipse(gold, 17.2f, fl - 28.8f, 3.6f, 3.6f); }
                    using (var r = B(225, 60, 60)) { g.FillEllipse(r, 14, fl - 7, 1.6f, 1.6f); g.FillEllipse(r, 21, fl - 17, 1.4f, 1.4f); }
                    using (var bl = B(70, 130, 225)) { g.FillEllipse(bl, 23, fl - 8, 1.6f, 1.6f); g.FillEllipse(bl, 16.5f, fl - 15, 1.4f, 1.4f); }
                    using (var y = B(240, 190, 40)) g.FillEllipse(y, 19, fl - 11, 1.5f, 1.5f);
                    SketchPeng(g, pc, 5.5f, fl, 0.72f, 1); SketchPeng(g, pc, 33, fl, 0.72f, 1);
                    g.DrawLine(pc, 2, fl, 36, fl);
                    break;
                default:  // three mugs, steaming
                    for (int i = 0; i < 3; i++)
                    {
                        float x = 7 + i * 9;
                        using (var m = Pn(70, 170, 168, 0.9f)) { g.DrawRectangle(m, x, fl - 8, 6, 7); g.DrawArc(m, x + 5, fl - 6.5f, 3.5f, 3.5f, -90, 180); }
                        g.DrawBezier(pc, x + 3, fl - 10, x + 1.5f, fl - 13, x + 4.5f, fl - 14, x + 3, fl - 17);
                    }
                    g.DrawLine(pc, 3, fl, 35, fl);
                    break;
            }
            using (var sig = Pn(230, 130, 160, 0.5f)) g.DrawBezier(sig, PageW - 9, PageH - 3, PageW - 7.5f, PageH - 4.5f, PageW - 6, PageH - 2, PageW - 3, PageH - 3.5f);   // her little signature
            pc.Dispose();
        }

        // A pencil penguin standing on (x, y). pose: 0 standing, 1 flippers up, 2 flat on its tummy, 3 sitting, 4 skating
        static void SketchPeng(Graphics g, Pen pc, float x, float y, float s, int pose)
        {
            var st = g.Save();
            g.TranslateTransform(x, y); g.ScaleTransform(s, s);
            if (pose == 2) { g.RotateTransform(90); g.TranslateTransform(-4.5f, 0); }
            if (pose == 4) g.RotateTransform(12);
            float lift = pose == 3 ? 2.5f : 0;
            g.DrawEllipse(pc, -4.5f, -13 + lift, 9, 12 - lift);               // body
            g.DrawEllipse(pc, -3.5f, -19 + lift, 7, 7);                       // head
            g.DrawArc(pc, -2.8f, -10 + lift, 6, 8, 200, 140);                 // belly
            g.DrawLine(pc, 3, -16 + lift, 5.5f, -15.5f + lift);               // beak
            switch (pose)
            {
                case 1: g.DrawLine(pc, -4, -10, -7.5f, -16); g.DrawLine(pc, 4, -10, 7.5f, -16); break;
                case 4: g.DrawLine(pc, -4, -9, -9, -9.5f); g.DrawLine(pc, 4, -9, 9, -8.5f); break;
                default: g.DrawLine(pc, -4.4f, -9, -5.5f, -4); g.DrawLine(pc, 4.4f, -9, 5.5f, -4); break;
            }
            if (pose == 3) { g.DrawLine(pc, -2, 0, 1, 0.5f); g.DrawLine(pc, 2, 0, 5, 0.5f); }
            else if (pose == 4) { g.DrawLine(pc, -1, -1, 1, 0); g.DrawLine(pc, -2, -2, -6, -3); }
            else { g.DrawLine(pc, -2.5f, -1, -0.5f, 0); g.DrawLine(pc, 1, -1, 3, 0); }
            g.Restore(st);
        }
        static void Star(Graphics g, Pen pc, float x, float y)
        {
            g.DrawLine(pc, x - 1.6f, y, x + 1.6f, y); g.DrawLine(pc, x, y - 1.6f, x, y + 1.6f);
            g.DrawLine(pc, x - 1.1f, y - 1.1f, x + 1.1f, y + 1.1f); g.DrawLine(pc, x - 1.1f, y + 1.1f, x + 1.1f, y - 1.1f);
        }
        static void QMark(Graphics g, Pen pc, float x, float y)
        {
            g.DrawArc(pc, x - 2, y, 4, 4, 180, 270); g.DrawLine(pc, x, y + 4, x, y + 6); g.DrawEllipse(pc, x - 0.3f, y + 7.2f, 0.6f, 0.6f);
        }
        static void Zed(Graphics g, Pen pc, float x, float y, float k)
        {
            g.DrawLines(pc, new[] { P(x, y), P(x + k, y), P(x, y + k), P(x + k, y + k) });
        }

        // Puddle's ice rink: a small polished patch, faint, with a shine on it
        public const int IceW = 64, IceH = 7;
        public static void IcePatch(Graphics g, int f)
        {
            using (var ice = new SolidBrush(Color.FromArgb(110, 175, 215, 245))) g.FillEllipse(ice, 1, 1, IceW - 2, IceH - 2);
            using (var edge = Pn(150, 195, 235, 0.8f)) g.DrawEllipse(edge, 1, 1, IceW - 2, IceH - 2);
            using (var shine = new Pen(Color.FromArgb(200, 255, 255, 255), 1.2f))
            { g.DrawLine(shine, 14, 3, 26, 2.5f); g.DrawLine(shine, 36, 4.5f, 44, 4); }
        }

        // Pearl's snow angel, printed in the snow (seen a little from above: wings, a skirt, a head)
        public const int AngelW = 34, AngelH = 9;
        public static void SnowAngel(Graphics g, int f)
        {
            if (f == 1) { MessyAngel(g); return; }
            using (var fill = B(228, 240, 253))
            using (var edge = Pn(150, 185, 225, 0.7f))
            {
                var wl = new RectangleF(1, 1, 14, 6); var wr = new RectangleF(19, 1, 14, 6);
                var body = new[] { P(13, 1.5f), P(21, 1.5f), P(24, 8), P(10, 8) };
                g.FillEllipse(fill, wl); g.FillEllipse(fill, wr); g.FillPolygon(fill, body);
                g.DrawArc(edge, wl, 90, 180); g.DrawArc(edge, wr, 270, 180);
                g.DrawLine(edge, 10, 8, 24, 8);
                g.FillEllipse(fill, 14, -0.5f, 6, 4); g.DrawArc(edge, 14, -0.5f, 6, 4, 180, 180);
            }
        }
        // ...and the one somebody else made beside it: wings out of step, a skid, a bit squashed
        public static void MessyAngel(Graphics g)
        {
            using (var fill = B(228, 240, 253))
            using (var edge = Pn(150, 185, 225, 0.7f))
            {
                var wl = new RectangleF(0, 2, 16, 6.5f); var wr = new RectangleF(20, 0, 11, 5);
                var body = new[] { P(12, 2.5f), P(20, 1), P(25, 8.5f), P(9, 7.5f) };
                g.FillEllipse(fill, wl); g.FillEllipse(fill, wr); g.FillPolygon(fill, body);
                g.FillEllipse(fill, 24, 5, 9, 3.5f);                                    // a skid where a foot slipped
                g.DrawArc(edge, wl, 80, 200); g.DrawArc(edge, wr, 270, 160);
                g.DrawLine(edge, 9, 7.5f, 25, 8.5f);
                g.FillEllipse(fill, 12.5f, -0.5f, 7, 4.5f); g.DrawArc(edge, 12.5f, -0.5f, 7, 4.5f, 190, 160);
            }
        }

        // Juniper's finished scarf, held up to show: teal, cream stripes, fringed ends hanging down
        public const int KnitW = 22, KnitH = 14;
        public static void KnitScarf(Graphics g, int f)
        {
            var band = new[] { P(1, 3), P(KnitW - 1, 1.5f), P(KnitW - 1, 6.5f), P(1, 8) };
            using (var b = new LinearGradientBrush(new RectangleF(0, 1, KnitW, 8), Color.FromArgb(95, 200, 195), Color.FromArgb(35, 125, 128), 90f))
                g.FillPolygon(b, band);
            using (var st = Pn(250, 240, 225, 1.1f)) { g.DrawLine(st, 6, 2.6f, 6, 7.4f); g.DrawLine(st, 11, 2.2f, 11, 7f); g.DrawLine(st, 16, 1.8f, 16, 6.6f); }
            using (var fr = Pn(60, 160, 158, 0.7f))
                for (int k = 0; k < 3; k++) { g.DrawLine(fr, 1.5f + k * 1.6f, 7.8f, 1 + k * 1.6f, 12.5f); g.DrawLine(fr, KnitW - 1.5f - k * 1.6f, 6.4f, KnitW - 1 - k * 1.6f, 11); }
            using (var e = Pn(20, 85, 90, 0.6f)) g.DrawPolygon(e, band);
        }

        // Doodle's easel. f = subject * 5 + stage: 0 blank, 1 pencilled, 2 coloured in, 3 finished (framed, signed), 4 scribbled out.
        // Subjects: a fish, the mountains, a snowman, herself, your mouse pointer.
        public const int CanvasW = 22, CanvasH = 30, CanvasSubjects = 5;
        public static void Easel(Graphics g, int f)
        {
            int sub = f / 5, st = f % 5;
            using (var back = Pn(95, 62, 35, 1.1f)) g.DrawLine(back, 11, 14, 13, CanvasH - 0.5f);
            using (var wood = Pn(150, 100, 55, 1.3f))
            {
                g.DrawLine(wood, 7, 10, 3, CanvasH - 0.5f);
                g.DrawLine(wood, 15, 10, 19, CanvasH - 0.5f);
                g.DrawLine(wood, 3, 18.5f, 19, 18.5f);                    // the ledge
            }
            var cv = new RectangleF(1.5f, 2, 19, 15);
            using (var paper = B(252, 248, 236)) g.FillRectangle(paper, cv);
            if (st > 0)
            {
                var clip = g.Save();
                g.SetClip(cv);
                if (st == 1) Subject(g, sub, false); else Subject(g, sub, true);
                g.Restore(clip);
            }
            if (st == 4)
                using (var sc = Pn(60, 60, 70, 0.8f))
                    g.DrawLines(sc, new[] { P(3, 4), P(19, 5.5f), P(3.5f, 8), P(19, 9.5f), P(3, 12), P(19, 13.5f), P(4, 16) });
            if (st == 3)
            {
                using (var sig = Pn(170, 40, 60, 0.45f)) g.DrawBezier(sig, 14.5f, 16, 15.5f, 14.6f, 16.5f, 16.8f, 19, 15);
                using (var fr = Pn(205, 160, 50, 1.3f)) g.DrawRectangle(fr, cv.X, cv.Y, cv.Width, cv.Height);
            }
            else using (var e = Pn(160, 140, 110, 0.6f)) g.DrawRectangle(e, cv.X, cv.Y, cv.Width, cv.Height);
        }

        static void Subject(Graphics g, int sub, bool colour)
        {
            using (var pc = Pn(110, 110, 125, 0.5f))
            using (var ink = Pn(70, 70, 85, 0.5f))
            {
                var line = colour ? ink : pc;
                switch (sub)
                {
                    case 0:   // a fish
                    {
                        var tail = new[] { P(14, 9.5f), P(18.5f, 6.5f), P(18.5f, 12.5f) };
                        if (colour)
                        {
                            using (var w = B(195, 228, 248)) g.FillRectangle(w, 1.5f, 2, 19, 15);
                            using (var t = B(60, 110, 185)) g.FillPolygon(t, tail);
                            using (var b = B(95, 155, 215)) g.FillEllipse(b, 4.5f, 6.5f, 10.5f, 6.5f);
                            using (var e = B(255, 255, 255)) g.FillEllipse(e, 6, 8, 2.2f, 2.2f);
                            using (var e = B(20, 20, 30)) g.FillEllipse(e, 6.6f, 8.6f, 1.1f, 1.1f);
                            using (var bub = Pn(255, 255, 255, 0.4f)) { g.DrawEllipse(bub, 3, 4, 1.6f, 1.6f); g.DrawEllipse(bub, 4.6f, 2.6f, 1.1f, 1.1f); }
                        }
                        g.DrawEllipse(line, 4.5f, 6.5f, 10.5f, 6.5f);
                        g.DrawPolygon(line, tail);
                        break;
                    }
                    case 1:   // the mountains, and the sun
                    {
                        var hills = new[] { P(1.5f, 17), P(7, 7), P(10.5f, 11.5f), P(14, 5.5f), P(20.5f, 17) };
                        if (colour)
                        {
                            using (var sky = new LinearGradientBrush(new RectangleF(1.5f, 2, 19, 15), Color.FromArgb(140, 190, 245), Color.FromArgb(225, 238, 252), 90f))
                                g.FillRectangle(sky, 1.5f, 2, 19, 15);
                            using (var sun = B(255, 205, 70)) g.FillEllipse(sun, 3, 3, 4, 4);
                            using (var m = B(170, 185, 215)) g.FillPolygon(m, hills);
                            using (var cap = B(250, 252, 255))
                            {
                                g.FillPolygon(cap, new[] { P(7, 7), P(8.6f, 9.3f), P(5.4f, 9.3f) });
                                g.FillPolygon(cap, new[] { P(14, 5.5f), P(15.9f, 8.3f), P(12.2f, 8.3f) });
                            }
                        }
                        else g.DrawEllipse(line, 3, 3, 4, 4);
                        g.DrawLines(line, hills);
                        break;
                    }
                    case 2:   // a snowman
                    {
                        if (colour)
                        {
                            using (var sky = B(200, 225, 250)) g.FillRectangle(sky, 1.5f, 2, 19, 15);
                            using (var gr = B(245, 248, 255)) g.FillRectangle(gr, 1.5f, 14.5f, 19, 3);
                            using (var w = B(255, 255, 255)) { g.FillEllipse(w, 7.5f, 9.5f, 7, 6.5f); g.FillEllipse(w, 8.5f, 5.5f, 5, 4.6f); }
                            using (var hat = B(30, 30, 40)) { g.FillRectangle(hat, 9.2f, 2.8f, 3.6f, 3); g.FillRectangle(hat, 8.3f, 5.3f, 5.4f, 0.8f); }
                            using (var n = B(245, 140, 30)) g.FillPolygon(n, new[] { P(11, 7.4f), P(11, 8.4f), P(13.6f, 7.9f) });
                            using (var d = B(30, 30, 40)) { g.FillEllipse(d, 9.7f, 6.7f, 0.8f, 0.8f); g.FillEllipse(d, 10.8f, 11, 0.8f, 0.8f); g.FillEllipse(d, 10.8f, 13, 0.8f, 0.8f); }
                        }
                        g.DrawEllipse(line, 7.5f, 9.5f, 7, 6.5f);
                        g.DrawEllipse(line, 8.5f, 5.5f, 5, 4.6f);
                        break;
                    }
                    case 3:   // herself, beret and all
                    {
                        if (colour)
                        {
                            using (var bg = B(245, 218, 228)) g.FillRectangle(bg, 1.5f, 2, 19, 15);
                            using (var hd = B(30, 30, 40)) { g.FillEllipse(hd, 6, 5.5f, 10, 10); g.FillEllipse(hd, 4.5f, 13.5f, 13, 6); }
                            using (var w = B(255, 255, 255)) { g.FillEllipse(w, 8.6f, 8, 2.6f, 3); g.FillEllipse(w, 11.6f, 8, 2.6f, 3); }
                            using (var d = B(20, 20, 30)) { g.FillEllipse(d, 9.6f, 9, 1.2f, 1.6f); g.FillEllipse(d, 12.6f, 9, 1.2f, 1.6f); }
                            using (var bk = B(250, 175, 40)) g.FillEllipse(bk, 9.4f, 11.3f, 4, 2);
                            using (var bt = B(200, 45, 70)) { g.FillPie(bt, 5, 3, 12, 6, 180, 180); g.FillEllipse(bt, 10.3f, 2.2f, 1.6f, 1.6f); }
                        }
                        else
                        {
                            g.DrawEllipse(line, 6, 5.5f, 10, 10);
                            g.DrawArc(line, 5, 3, 12, 6, 180, 180);
                        }
                        break;
                    }
                    default:  // your mouse pointer
                    {
                        var arrow = new[] { P(8, 3.5f), P(8, 14.5f), P(10.6f, 12.2f), P(12.3f, 16), P(14, 15.2f), P(12.3f, 11.6f), P(15.6f, 11.6f) };
                        if (colour)
                        {
                            using (var bg = B(255, 244, 200)) g.FillRectangle(bg, 1.5f, 2, 19, 15);
                            using (var w = B(255, 255, 255)) g.FillPolygon(w, arrow);
                            using (var mv = Pn(200, 170, 90, 0.45f)) { g.DrawLine(mv, 4, 6, 6.5f, 7); g.DrawLine(mv, 3.5f, 9, 6.5f, 9.4f); g.DrawLine(mv, 4, 12, 6.5f, 11.6f); }
                            using (var k = Pn(20, 20, 30, 0.7f)) g.DrawPolygon(k, arrow);
                        }
                        else g.DrawPolygon(line, arrow);
                        break;
                    }
                }
            }
        }

        // Doodle's sketch of Mochi (f = 1: with a bite out of it)
        public const int SketchW = 14, SketchH = 17;
        public static void Sketch(Graphics g, int f)
        {
            using (var pg = B(252, 250, 240)) g.FillRectangle(pg, 0.5f, 0.5f, SketchW - 1, SketchH - 1);
            using (var e = Pn(150, 140, 120, 0.7f)) g.DrawRectangle(e, 0.5f, 0.5f, SketchW - 1.5f, SketchH - 1.5f);
            using (var pc = Pn(90, 90, 100, 0.8f))
            {   // a round penguin, mid-snack
                g.DrawEllipse(pc, 3.5f, 4.5f, 7, 9);
                g.DrawEllipse(pc, 4.5f, 2.2f, 5, 4.5f);
                g.DrawLine(pc, 9.5f, 4.3f, 11.5f, 4.8f);
                g.DrawArc(pc, 5, 8, 4, 4, 20, 140);
            }
            using (var pk = B(240, 150, 170)) g.FillEllipse(pk, 4.6f, 2.8f, 2.2f, 1.6f);   // her bow, in pink pencil
            if (f == 1)
            {   // chomp
                g.CompositingMode = CompositingMode.SourceCopy;
                using (var clear = new SolidBrush(Color.Transparent)) g.FillEllipse(clear, SketchW - 6, -3, 8, 8);
                g.CompositingMode = CompositingMode.SourceOver;
            }
        }

        // Pip's chalk scoreboard: f = how many got it wrong
        public static void Board(Graphics g, int f)
        {
            using (var leg = Pn(118, 76, 40, 1.4f)) { g.DrawLine(leg, 6, 17, 2, 29); g.DrawLine(leg, 20, 17, 24, 29); }
            using (var fr = B(150, 100, 55)) g.FillRectangle(fr, 1, 1, 24, 18);
            using (var bd = B(45, 80, 60)) g.FillRectangle(bd, 2.4f, 2.4f, 21.2f, 15.2f);
            using (var ch = Pn(240, 240, 235, 0.8f))
            {
                for (int k = 0; k < f; k++)
                {
                    int grp = k / 5, i = k % 5;
                    float x0 = 5 + grp * 9;
                    if (i < 4) g.DrawLine(ch, x0 + i * 1.8f, 7, x0 + i * 1.8f, 14);
                    else g.DrawLine(ch, x0 - 1, 13, x0 + 6.6f, 8);
                }
                g.DrawLine(ch, 4, 4.4f, 9, 4.4f);                                           // a scribbled heading
            }
            using (var chalk = B(250, 250, 245)) g.FillRectangle(chalk, 16, 18.6f, 4, 1.2f);
        }

        // Captain Bubbles' flagpole: f = how far up the flag is (0-4)
        public static void Pole(Graphics g, int f)
        {
            using (var p = Pn(170, 175, 185, 1.4f)) g.DrawLine(p, 4, 3, 4, PoleH - 2);
            using (var ball = B(230, 200, 80)) g.FillEllipse(ball, 2.4f, 0.6f, 3.2f, 3.2f);
            using (var bs = B(110, 115, 125)) g.FillRectangle(bs, 1, PoleH - 3, 6, 3);
            float y = 46 - f * 10;
            using (var fl = B(40, 80, 160)) g.FillRectangle(fl, 5, y, 17, 11);
            using (var sn = Pn(255, 255, 255, 0.8f))
                for (int k = 0; k < 3; k++)
                {
                    double a = k * Math.PI / 3;
                    float dx = (float)Math.Cos(a) * 3.6f, dy = (float)Math.Sin(a) * 3.6f;
                    g.DrawLine(sn, 13.5f - dx, y + 5.5f - dy, 13.5f + dx, y + 5.5f + dy);
                }
        }

        // Juniper's yarn basket
        public static void Basket(Graphics g, int f)
        {
            using (var y1 = B(240, 120, 160)) g.FillEllipse(y1, 3, 1, 6, 6);
            using (var y2 = B(140, 110, 200)) g.FillEllipse(y2, 8, 0, 6, 6);
            using (var y3 = B(90, 190, 200)) g.FillEllipse(y3, 11, 2, 5, 5);
            Fill(g, Color.FromArgb(190, 140, 80), P(1, 4.5f), P(17, 4.5f), P(15, 11.5f), P(3, 11.5f));
            using (var wv = Pn(140, 98, 50, 0.5f)) { for (float x = 3; x < 16; x += 2.4f) g.DrawLine(wv, x, 5, x - 0.4f, 11); g.DrawLine(wv, 2, 8, 16, 8); }
            using (var needle = Pn(200, 200, 210, 0.6f)) g.DrawLine(needle, 9, 2, 15, -1);
        }

        // ...and the ball of yarn that gets away (rolling: f turns it)
        public static void Yarn(Graphics g, int f)
        {
            using (var b = B(240, 120, 160)) g.FillEllipse(b, 0.5f, 0.5f, 8, 8);
            var st = g.Save();
            g.TranslateTransform(4.5f, 4.5f); g.RotateTransform(f * 45);
            using (var ln = Pn(200, 80, 120, 0.6f)) { g.DrawArc(ln, -3, -3, 6, 6, 20, 140); g.DrawArc(ln, -2, -3.6f, 4, 7, 200, 140); g.DrawLine(ln, -3.4f, 0, 3.4f, 0.6f); }
            g.Restore(st);
        }

        // Bolt's dumbbell
        public static void Bell(Graphics g, int f)
        {
            using (var bar = Pn(160, 165, 175, 1.2f)) g.DrawLine(bar, 2.5f, 3.5f, 11.5f, 3.5f);
            using (var pl = B(50, 52, 60)) { g.FillRectangle(pl, 0.5f, 0.5f, 3, 6); g.FillRectangle(pl, 10.5f, 0.5f, 3, 6); }
        }

        // Mochi's tasting table: three bowls, f of them finished
        public static void Table3(Graphics g, int f)
        {
            using (var leg = Pn(118, 76, 40, 1.3f)) { g.DrawLine(leg, 4, 8, 4, 14.5f); g.DrawLine(leg, 32, 8, 32, 14.5f); }
            using (var top = B(176, 122, 70)) g.FillRectangle(top, 1, 6.2f, 34, 2.4f);
            for (int k = 0; k < 3; k++)
            {
                float cx = 8 + k * 10;
                using (var bowl = B(245, 245, 250)) g.FillPie(bowl, cx - 4, 1, 8, 10, 0, 180);
                using (var rim = Pn(120, 140, 190, 0.5f)) g.DrawArc(rim, cx - 4, 1, 8, 10, 0, 180);
                if (k >= f)
                {
                    using (var soup = B(240, 160, 70)) g.FillEllipse(soup, cx - 3.6f, 4.4f, 7.2f, 1.8f);
                    using (var fish = B(150, 170, 190)) g.FillPolygon(fish, new[] { P(cx + 1, 5), P(cx + 3, 3.4f), P(cx + 3, 6) });
                }
                else using (var empty = B(220, 225, 235)) g.FillEllipse(empty, cx - 3.6f, 4.6f, 7.2f, 1.4f);
            }
        }

        // a stool for Pearl to stand on (so she's in the picture)
        public static void Stool(Graphics g, int f)
        {
            using (var leg = Pn(118, 76, 40, 1.3f)) { g.DrawLine(leg, 3.5f, 3.5f, 2.5f, 9.5f); g.DrawLine(leg, 12.5f, 3.5f, 13.5f, 9.5f); g.DrawLine(leg, 3, 7, 13, 7); }
            using (var seat = B(190, 70, 70)) g.FillRectangle(seat, 1, 1, 14, 3);
            using (var hi = Pn(230, 130, 130, 0.5f)) g.DrawLine(hi, 2, 1.6f, 14, 1.6f);
        }

        // the finish line: two posts and a tape (1: snapped)
        public static void Ribbon(Graphics g, int f)
        {
            using (var far = Pn(200, 200, 205, 1.4f)) g.DrawLine(far, 13, 4, 13, 31);
            if (f == 0)
                using (var tape = Pn(225, 50, 50, 1.4f)) g.DrawLine(tape, 3.5f, 17, 13, 15);
            else
                using (var tape = Pn(225, 50, 50, 1.1f)) { g.DrawBezier(tape, 3.5f, 17, 4.5f, 21, 3, 25, 5, 28); g.DrawBezier(tape, 13, 15, 12, 19, 14, 22, 12, 25); }
            using (var near = Pn(240, 240, 245, 1.8f)) g.DrawLine(near, 3.5f, 4, 3.5f, 35);
            using (var stripe = Pn(225, 50, 50, 1.8f)) for (float y = 6; y < 34; y += 6) g.DrawLine(stripe, 3.5f, y, 3.5f, y + 2.4f);
            using (var w = B(255, 255, 255)) using (var k = B(30, 30, 35))
                for (int i = 0; i < 4; i++) for (int j = 0; j < 2; j++) g.FillRectangle((i + j) % 2 == 0 ? w : k, 4.5f + i * 2.4f, 1 + j * 2.4f, 2.4f, 2.4f);   // chequered flag
        }

        // tea for two: a little round table, a cloth, a teapot, two cups
        public static void Tea(Graphics g, int f)
        {
            using (var leg = Pn(118, 76, 40, 1.4f)) { g.DrawLine(leg, 13, 9, 13, 16); g.DrawLine(leg, 9, 16.4f, 17, 16.4f); }
            using (var cloth = B(250, 248, 240)) { g.FillEllipse(cloth, 2, 6, 22, 4); g.FillRectangle(cloth, 3, 8, 20, 3); }
            using (var dots = B(235, 140, 160)) for (int k = 0; k < 5; k++) g.FillEllipse(dots, 4.5f + k * 4, 9.4f, 1.6f, 1.6f);
            using (var pot = B(140, 190, 210)) { g.FillEllipse(pot, 10, 1.6f, 6, 5.4f); g.FillRectangle(pot, 15.4f, 3, 2.6f, 1); }
            using (var lid = B(110, 160, 185)) g.FillEllipse(lid, 11.6f, 0.6f, 2.8f, 1.6f);
            using (var c1 = B(240, 150, 170)) g.FillRectangle(c1, 4, 4.4f, 3.4f, 2.6f);
            using (var c2 = B(150, 120, 200)) g.FillRectangle(c2, 19, 4.4f, 3.4f, 2.6f);
            using (var h = Pn(200, 200, 205, 0.5f)) { g.DrawArc(h, 2.6f, 4.6f, 2, 2, 90, 180); g.DrawArc(h, 21.8f, 4.6f, 2, 2, -90, 180); }
        }

        // Doodle's verdict: a 4. It's always a 4.
        public static void Card(Graphics g, int f)
        {
            using (var st = Pn(118, 76, 40, 1.1f)) g.DrawLine(st, 7, 11, 7, 17);
            using (var c = B(255, 255, 255)) g.FillRectangle(c, 1, 1, 12, 10);
            using (var e = Pn(200, 50, 60, 0.8f)) g.DrawRectangle(e, 1, 1, 12, 10);
            using (var font = new Font("Arial", 8.5f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var ink = B(30, 30, 40))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                if (f == 1) using (var small = new Font("Arial", 7.5f, FontStyle.Bold, GraphicsUnit.Pixel)) g.DrawString("10", small, ink, new RectangleF(1, 1.4f, 12, 10), sf);   // (for the Floppers, naturally)
                else g.DrawString("4", font, ink, new RectangleF(1, 1.4f, 12, 10), sf);
            }
        }

        // Wobble's toolbox
        public static void Tools(Graphics g, int f)
        {
            using (var w = Pn(170, 175, 185, 1.1f)) { g.DrawLine(w, 11, 5, 15, 0.8f); g.DrawEllipse(w, 14, 0, 2.4f, 2.4f); }
            using (var h = Pn(60, 60, 66, 1f)) g.DrawArc(h, 6, 1.6f, 6, 5, 180, 180);
            using (var box = B(210, 50, 45)) g.FillRectangle(box, 1, 4.6f, 16, 7);
            using (var lid = B(175, 35, 35)) g.FillRectangle(lid, 1, 4.6f, 16, 2);
            using (var latch = B(220, 200, 90)) g.FillRectangle(latch, 8, 6, 2, 1.6f);
        }

        // a white flag on a stick: sorry, truce? (waving: 0/1)
        public static void Peace(Graphics g, int f)
        {
            using (var st = Pn(118, 76, 40, 1.1f)) g.DrawLine(st, 3, 21, 3, 1);
            var pts = f == 0 ? new[] { P(3.5f, 1.5f), P(9, 0.5f), P(15, 2.5f), P(15, 9.5f), P(9, 8), P(3.5f, 9.5f) }
                             : new[] { P(3.5f, 1.5f), P(9, 3), P(15, 1.5f), P(15, 8.5f), P(9, 10), P(3.5f, 9.5f) };
            using (var w = B(255, 255, 255)) g.FillPolygon(w, pts);
            using (var e = Pn(170, 180, 195, 0.6f)) g.DrawPolygon(e, pts);
        }

        // the dinner campfire, with a fish roasting on a stick (flickers: 0-2)
        public static void Fire(Graphics g, int f)
        {
            using (var stone = B(140, 140, 150)) for (int k = 0; k < 5; k++) g.FillEllipse(stone, 3 + k * 5, 20, 5, 3.4f);
            using (var log = Pn(110, 70, 38, 2.2f)) { g.DrawLine(log, 6, 21, 23, 16); g.DrawLine(log, 7, 16, 24, 21); }
            float[] hs = { 13, 11, 14 };
            float h = hs[f % 3];
            Fill(g, Color.FromArgb(240, 110, 30), P(8, 19), P(10 + f, 19 - h * 0.6f), P(13, 19 - h), P(16 - f * 0.5f, 19 - h * 0.7f), P(19, 19 - h * 0.85f), P(22, 19));
            Fill(g, Color.FromArgb(255, 200, 60), P(11, 19), P(13 + f * 0.5f, 19 - h * 0.6f), P(15, 19 - h * 0.45f), P(17, 19 - h * 0.55f), P(19, 19));
            using (var stick = Pn(130, 90, 50, 0.9f)) g.DrawLine(stick, 1, 21, 22, 3);
            using (var fish = B(160, 175, 195)) { g.FillEllipse(fish, 17, 2.4f, 7, 3.6f); g.FillPolygon(fish, new[] { P(24, 4.2f), P(27, 2.4f), P(27, 6) }); }
            using (var eye = B(30, 30, 35)) g.FillEllipse(eye, 18.4f, 3.4f, 1, 1);
        }

        // the parade flag (family: red with a fish; Floppers: blue with a snowflake), flapping (0/1)
        public static void Flag(Graphics g, int f, bool frost)
        {
            using (var st = Pn(118, 76, 40, 1.2f)) g.DrawLine(st, 3, 33, 3, 1);
            using (var top = B(230, 200, 80)) g.FillEllipse(top, 1.6f, 0, 2.8f, 2.8f);
            var pts = f == 0 ? new[] { P(3.6f, 2.5f), P(11, 1.5f), P(19, 4), P(19, 12), P(11, 10), P(3.6f, 12) }
                             : new[] { P(3.6f, 2.5f), P(11, 4), P(19, 2.5f), P(19, 10.5f), P(11, 12.5f), P(3.6f, 12) };
            using (var c = frost ? B(40, 80, 160) : B(205, 50, 50)) g.FillPolygon(c, pts);
            float cy = f == 0 ? 6.8f : 7.4f;
            if (frost)
                using (var sn = Pn(255, 255, 255, 0.8f))
                    for (int k = 0; k < 3; k++)
                    {
                        double a = k * Math.PI / 3;
                        float dx = (float)Math.Cos(a) * 3.2f, dy = (float)Math.Sin(a) * 3.2f;
                        g.DrawLine(sn, 11.5f - dx, cy - dy, 11.5f + dx, cy + dy);
                    }
            else
                using (var fish = B(255, 255, 255)) { g.FillEllipse(fish, 7.6f, cy - 1.8f, 7, 3.6f); g.FillPolygon(fish, new[] { P(14.4f, cy), P(17, cy - 2), P(17, cy + 2) }); }
        }

        // ---- home: a little log cabin each, and a front lawn

        // f: bit 0 = night (the window's lit), bit 1 = door open. The door's on the right; mirror it for the Floppers.
        public static void Cabin(Graphics g, int f, bool frost)
        {
            bool night = (f & 1) != 0, open = (f & 2) != 0;
            Color wall = frost ? Color.FromArgb(84, 126, 184) : Color.FromArgb(188, 74, 62);
            Color wallDk = frost ? Color.FromArgb(58, 92, 142) : Color.FromArgb(136, 50, 42);
            Color roof = frost ? Color.FromArgb(46, 58, 94) : Color.FromArgb(94, 58, 44);
            Color snow = Color.FromArgb(248, 251, 255), snowSh = Color.FromArgb(206, 222, 240);
            // chimney (behind the roof)
            using (var c = B(128, 116, 112)) g.FillRectangle(c, 62, 9, 9, 20);
            using (var ln = Pn(96, 86, 84, 0.5f)) { g.DrawLine(ln, 62, 15, 71, 15); g.DrawLine(ln, 62, 21, 71, 21); g.DrawLine(ln, 66.5f, 9, 66.5f, 15); g.DrawLine(ln, 64, 15, 64, 21); g.DrawLine(ln, 69, 15, 69, 21); }
            using (var sn = new SolidBrush(snow)) g.FillEllipse(sn, 60.5f, 6, 12, 5);
            // walls: stacked logs, with corner posts
            using (var w = new SolidBrush(wall)) { g.FillRectangle(w, 10, 33, 70, 34); g.FillPolygon(w, new[] { P(12, 34), P(45, 13), P(78, 34) }); }
            using (var ln = new Pen(wallDk, 0.7f)) for (float y = 38; y < 66; y += 5) g.DrawLine(ln, 10, y, 80, y);
            using (var ln = new Pen(wallDk, 0.6f)) for (float y = 24; y < 34; y += 5) { float hw = (y - 13) * 33f / 21f; g.DrawLine(ln, 45 - hw, y, 45 + hw, y); }
            using (var post = new SolidBrush(wallDk)) { g.FillRectangle(post, 9, 33, 3, 34); g.FillRectangle(post, 78, 33, 3, 34); }
            // the family's sign up in the gable: a fish, or a snowflake
            using (var plate = B(246, 238, 220)) g.FillEllipse(plate, 40, 20.5f, 10, 10);
            using (var rim = new Pen(wallDk, 0.7f)) g.DrawEllipse(rim, 40, 20.5f, 10, 10);
            if (frost)
                using (var sf = Pn(70, 110, 170, 0.8f))
                    for (int k = 0; k < 3; k++) { double a = k * Math.PI / 3; float dx = (float)Math.Cos(a) * 3.3f, dy = (float)Math.Sin(a) * 3.3f; g.DrawLine(sf, 45 - dx, 25.5f - dy, 45 + dx, 25.5f + dy); }
            else
                using (var fish = B(205, 70, 60)) { g.FillEllipse(fish, 41.4f, 24, 5.6f, 3.2f); g.FillPolygon(fish, new[] { P(46.4f, 25.6f), P(48.8f, 23.8f), P(48.8f, 27.4f) }); }
            // roof: two slopes, with an overhang
            using (var r = new SolidBrush(roof))
            {
                g.FillPolygon(r, new[] { P(2, 37), P(45, 7), P(45, 12.5f), P(7, 39) });
                g.FillPolygon(r, new[] { P(88, 37), P(45, 7), P(45, 12.5f), P(83, 39) });
            }
            // snow on the roof, lumpy along the bottom edge
            var pts = new List<PointF>();
            pts.Add(P(1.5f, 36)); pts.Add(P(45, 5.5f)); pts.Add(P(88.5f, 36));
            for (int i = 14; i >= 0; i--)
            {
                float x = 1.5f + i * 87f / 14f;
                float top = x <= 45 ? 36 - (x - 1.5f) * 30.5f / 43.5f : 5.5f + (x - 45) * 30.5f / 43.5f;
                pts.Add(P(x, top + (i % 2 == 0 ? 3.4f : 5.2f)));
            }
            using (var sn = new SolidBrush(snow)) g.FillPolygon(sn, pts.ToArray());
            using (var ice = B(190, 226, 250))       // icicles off the ends of the eaves
                foreach (var ic in new[] { P(4, 38.4f), P(7.5f, 39.6f), P(82.5f, 39.6f), P(86, 38.4f) })
                    g.FillPolygon(ice, new[] { P(ic.X - 1.1f, ic.Y - 0.6f), P(ic.X + 1.1f, ic.Y - 0.6f), P(ic.X, ic.Y + 2.6f + (ic.X % 2)) });
            // window: lit up at night
            if (night) using (var glow = B(70, 255, 210, 110)) g.FillEllipse(glow, 13, 37, 30, 24);
            using (var fr = B(246, 240, 228)) g.FillRectangle(fr, 18, 42, 20, 15);
            using (var gl = night ? B(255, 214, 112) : B(172, 212, 236)) g.FillRectangle(gl, 19.5f, 43.5f, 17, 12);
            if (!night) using (var shine = Pn(232, 246, 255, 0.9f)) { g.DrawLine(shine, 21.5f, 50, 25, 45); g.DrawLine(shine, 30, 54, 34.5f, 47.5f); }
            using (var bar = Pn(246, 240, 228, 1.2f)) { g.DrawLine(bar, 28, 43.5f, 28, 55.5f); g.DrawLine(bar, 19.5f, 49.5f, 36.5f, 49.5f); }
            using (var sn = new SolidBrush(snow)) g.FillEllipse(sn, 16.5f, 55.6f, 23, 3.4f);   // snow on the sill
            // door
            if (open)
            {
                using (var inside = night ? B(236, 176, 96) : B(58, 40, 34)) { g.FillRectangle(inside, 50, 48, 15, 18); g.FillEllipse(inside, 50, 44, 15, 8); }
                using (var slab = B(118, 74, 40)) g.FillPolygon(slab, new[] { P(65, 47), P(69.5f, 45), P(69.5f, 67.5f), P(65, 66) });   // swung open
            }
            else
            {
                using (var d = B(128, 82, 46)) { g.FillRectangle(d, 50, 48, 15, 18); g.FillEllipse(d, 50, 44, 15, 8); }
                using (var pl = Pn(100, 62, 34, 0.6f)) { g.DrawLine(pl, 55, 45, 55, 66); g.DrawLine(pl, 60, 45, 60, 66); }
                using (var knob = B(232, 196, 84)) g.FillEllipse(knob, 61.2f, 55.5f, 2, 2);
                if (frost)
                    using (var sf = Pn(255, 255, 255, 0.7f))
                        for (int k = 0; k < 3; k++) { double a = k * Math.PI / 3; float dx = (float)Math.Cos(a) * 2.2f, dy = (float)Math.Sin(a) * 2.2f; g.DrawLine(sf, 57.5f - dx, 50 - dy, 57.5f + dx, 50 + dy); }
                else
                {
                    using (var wr = Pn(52, 120, 70, 1.3f)) g.DrawEllipse(wr, 55, 47.5f, 5, 5);    // a little wreath
                    using (var bow = B(220, 50, 50)) g.FillEllipse(bow, 56.6f, 51.6f, 1.8f, 1.6f);
                }
            }
            using (var stp = B(150, 150, 158)) g.FillRectangle(stp, 47.5f, 65.5f, 20, 2.6f);
            // snow drifted up round the bottom
            using (var sn = new SolidBrush(snowSh)) for (float x = 4; x < 47; x += 7) g.FillEllipse(sn, x, 63.2f + (x % 2), 11, 7);
            using (var sn = new SolidBrush(snow)) for (float x = 4; x < 47; x += 7) g.FillEllipse(sn, x, 64.2f + (x % 2), 11, 6);
            using (var sn = new SolidBrush(snowSh)) for (float x = 68; x < 84; x += 7) g.FillEllipse(sn, x, 63.2f, 10, 7);
            using (var sn = new SolidBrush(snow)) for (float x = 68; x < 84; x += 7) g.FillEllipse(sn, x, 64.2f, 10, 6);
        }

        // mailbox (0 empty, 1 the flag's up: post!, 2 lid open)
        public static void Mailbox(Graphics g, int f, bool frost)
        {
            using (var post = B(118, 76, 40)) g.FillRectangle(post, 5.8f, 13, 2.6f, 13);
            using (var box = frost ? B(72, 112, 172) : B(198, 62, 54)) { g.FillRectangle(box, 1, 7.5f, 12, 6.5f); g.FillEllipse(box, 1, 4.5f, 12, 6); }
            using (var rim = Pn(70, 50, 50, 0.5f)) g.DrawLine(rim, 1, 14, 13, 14);
            using (var sn = B(248, 251, 255)) g.FillEllipse(sn, 0.6f, 3.4f, 12.8f, 3.4f);
            if (f == 2) using (var d = B(40, 30, 30)) { g.FillEllipse(d, 0.4f, 6, 3, 7.6f); }
            if (f == 2) using (var lid = frost ? B(58, 92, 142) : B(150, 44, 38)) g.FillRectangle(lid, -0.6f, 13, 3.2f, 5);
            using (var st = Pn(60, 60, 64, 0.8f))
            {
                if (f == 1) { g.DrawLine(st, 12.6f, 12, 12.6f, 2.6f); using (var fl = B(235, 60, 50)) g.FillRectangle(fl, 9.2f, 2.2f, 3.4f, 2.6f); }
                else { g.DrawLine(st, 12.6f, 12, 12.6f, 9.5f); using (var fl = B(235, 60, 50)) g.FillRectangle(fl, 12.6f, 8.4f, 1.4f, 2.4f); }
            }
        }

        public static void Mat(Graphics g, int f, bool frost)
        {
            using (var m = frost ? B(70, 110, 170) : B(196, 66, 56)) g.FillRectangle(m, 0.5f, 1, 21, 3);
            using (var s = Pn(250, 244, 230, 0.6f)) for (float x = 3; x < 21; x += 3) g.DrawLine(s, x, 1.4f, x, 3.6f);
        }

        // the picket fence at the end of the lawn
        public static void Fence(Graphics g, int f)
        {
            using (var rail = B(226, 220, 208)) { g.FillRectangle(rail, 0, 6.5f, 40, 2); g.FillRectangle(rail, 0, 11.5f, 40, 2); }
            for (int k = 0; k < 5; k++)
            {
                float x = 2 + k * 8;
                using (var pk = B(244, 240, 230)) g.FillPolygon(pk, new[] { P(x, 4), P(x + 2.5f, 1.5f), P(x + 5, 4), P(x + 5, 16), P(x, 16) });
                using (var ln = Pn(176, 168, 156, 0.45f)) g.DrawPolygon(ln, new[] { P(x, 4), P(x + 2.5f, 1.5f), P(x + 5, 4), P(x + 5, 16), P(x, 16) });
                using (var sn = B(252, 253, 255)) g.FillEllipse(sn, x - 0.4f, 1.6f, 5.8f, 2.4f);
            }
        }

        // ice flowers (they sway a little)
        public static void Flowers(Graphics g, int f)
        {
            Color[] cs = { Color.FromArgb(150, 205, 245), Color.FromArgb(240, 170, 205), Color.FromArgb(190, 170, 240), Color.FromArgb(150, 225, 225) };
            for (int k = 0; k < 4; k++)
            {
                float x = 3 + k * 6, top = 3.5f + (k % 2) * 1.6f, sway = (f == 1 ? 0.6f : -0.6f) * (k % 2 == 0 ? 1 : -1);
                using (var st = Pn(90, 170, 150, 0.7f)) g.DrawLine(st, x, 12, x + sway, top + 1.5f);
                using (var lf = B(110, 190, 160)) g.FillEllipse(lf, x - 2.2f, 8.5f, 2.4f, 1.3f);
                using (var pe = new SolidBrush(cs[k]))
                    for (int i = 0; i < 5; i++)
                    {
                        double a = i * Math.PI * 2 / 5 + k;
                        g.FillEllipse(pe, x + sway + (float)Math.Cos(a) * 1.4f - 1.1f, top + (float)Math.Sin(a) * 1.4f - 1.1f, 2.2f, 2.2f);
                    }
                using (var c = B(255, 250, 220)) g.FillEllipse(c, x + sway - 0.7f, top - 0.7f, 1.4f, 1.4f);
            }
        }

        public static void Pine(Graphics g, int f)
        {
            using (var tr = B(110, 72, 40)) g.FillRectangle(tr, 9.5f, 29, 3, 7);
            using (var gr = B(44, 108, 72))
            {
                g.FillPolygon(gr, new[] { P(11, 1), P(3.5f, 13), P(18.5f, 13) });
                g.FillPolygon(gr, new[] { P(11, 7), P(1.5f, 21.5f), P(20.5f, 21.5f) });
                g.FillPolygon(gr, new[] { P(11, 14), P(0, 30.5f), P(22, 30.5f) });
            }
            using (var sn = B(250, 252, 255))
            {
                g.FillPolygon(sn, new[] { P(11, 1), P(8, 6), P(10, 5.4f), P(11, 6.4f), P(12.6f, 5.2f), P(14, 6) });
                g.FillEllipse(sn, 2.5f, 11.6f, 6, 2.2f); g.FillEllipse(sn, 13.5f, 11.6f, 6, 2.2f);
                g.FillEllipse(sn, 0.5f, 20, 7, 2.4f); g.FillEllipse(sn, 14.5f, 20, 7, 2.4f);
                g.FillEllipse(sn, -0.5f, 29, 8, 2.6f); g.FillEllipse(sn, 14.5f, 29, 8, 2.6f);
            }
        }

        // a lantern on a post (1: lit, at night)
        public static void Lamp(Graphics g, int f)
        {
            if (f == 1) using (var glow = B(80, 255, 214, 110)) g.FillEllipse(glow, 0, 0, 16, 15);
            using (var post = B(62, 62, 70)) { g.FillRectangle(post, 7, 11, 2, 21); g.FillRectangle(post, 5, 30, 6, 2); }
            using (var fr = B(62, 62, 70)) g.FillRectangle(fr, 4.5f, 4, 7, 8);
            using (var gl = f == 1 ? B(255, 220, 120) : B(226, 226, 212)) g.FillRectangle(gl, 5.6f, 5.2f, 4.8f, 5.6f);
            using (var cap = B(62, 62, 70)) g.FillPolygon(cap, new[] { P(3.5f, 4.5f), P(8, 1.5f), P(12.5f, 4.5f) });
            using (var sn = B(250, 252, 255)) g.FillEllipse(sn, 4.2f, 0.8f, 7.6f, 2.4f);
        }

        // the snow along the front lawn
        public const int LawnW = 250;
        public static void Bank(Graphics g, int f)
        {
            using (var sh = B(206, 222, 240)) for (float x = -6; x < LawnW; x += 13) g.FillEllipse(sh, x, 1.6f + (x % 3 == 0 ? 0.8f : 0), 22, 12);
            using (var sn = B(248, 251, 255)) for (float x = -6; x < LawnW; x += 13) g.FillEllipse(sn, x, 2.4f + (x % 3 == 0 ? 0.8f : 0), 22, 11);
            using (var sp = B(255, 255, 255)) for (float x = 9; x < LawnW; x += 31) g.FillEllipse(sp, x, 3.2f, 2, 1.2f);
        }

        // Pip's drum (sticks up: 0, down: 1)
        public static void Drum(Graphics g, int f)
        {
            using (var body = B(205, 55, 55)) g.FillRectangle(body, 2, 6, 12, 7);
            using (var zz = Pn(255, 255, 255, 0.6f)) g.DrawLines(zz, new[] { P(2, 7), P(5, 12), P(8, 7), P(11, 12), P(14, 7) });
            using (var top = B(245, 240, 225)) g.FillEllipse(top, 2, 4.4f, 12, 3.4f);
            using (var rim = Pn(220, 190, 80, 0.6f)) { g.DrawEllipse(rim, 2, 4.4f, 12, 3.4f); g.DrawLine(rim, 2, 13, 14, 13); }
            using (var st = Pn(150, 105, 60, 1f))
                if (f == 0) { g.DrawLine(st, 6, 4, 2, 0.5f); g.DrawLine(st, 10, 4, 15, 1); }
                else { g.DrawLine(st, 6, 5.4f, 1, 3.6f); g.DrawLine(st, 10, 5.4f, 16, 4.2f); }
        }

        // the family's igloo for bedtime, drawn cut open so you can see them inside (stage 0-3 as Wobble builds it)
        // ---- the both-family events

        // Snowmen for the build-off, in five styles, built up from the bottom (stage 0-3).
        public const int SnowyW = 40, SnowyH = 58, SnowyStyles = 5;
        public static readonly string[] SnowyNames = { "a classic snowman", "a snow penguin", "a snowman tower", "a snow bear", "a snow fish" };
        public static void Snowy(Graphics g, int style, int stage)
        {
            float w = SnowyW, h = SnowyH, cx = w / 2, fl = h - 1;
            g.SetClip(new RectangleF(0, fl - (h - 1) * (stage + 1) / 4f, w, h));
            Color snow = Color.FromArgb(250, 252, 255), shade = Color.FromArgb(200, 218, 240), coal = Color.FromArgb(35, 38, 48);
            Action<float, float, float> ball = delegate (float x, float y, float r)
            {
                using (var b = new LinearGradientBrush(new RectangleF(x - r, y - r, r * 2, r * 2), snow, shade, 60f)) g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
                using (var e = Pn(160, 185, 215, 0.7f)) g.DrawEllipse(e, x - r, y - r, r * 2, r * 2);
            };
            Action<float, float, float> dot = delegate (float x, float y, float r) { using (var b = new SolidBrush(coal)) g.FillEllipse(b, x - r, y - r, r * 2, r * 2); };
            Action<float, float, float, float> stick = delegate (float x0, float y0, float x1, float y1)
            {
                using (var p = Pn(110, 72, 40, 1.3f)) { g.DrawLine(p, x0, y0, x1, y1); g.DrawLine(p, x1, y1, x1 + (x1 - x0) * 0.25f, y1 - 3); }
            };
            Action<float, float, float> carrot = delegate (float x, float y, float len)
            {
                using (var b = B(240, 130, 40)) g.FillPolygon(b, new[] { new PointF(x, y - 1.3f), new PointF(x + len, y + 0.3f), new PointF(x, y + 1.3f) });
            };
            switch (style)
            {
                case 0:   // classic: three balls, a top hat and a red scarf
                    stick(cx - 8, 30, cx - 17, 23); stick(cx + 8, 30, cx + 17, 23);
                    ball(cx, fl - 10, 10.5f); ball(cx, fl - 26, 8); ball(cx, fl - 38.5f, 6.2f);
                    dot(cx - 2.2f, fl - 40, 0.9f); dot(cx + 2.2f, fl - 40, 0.9f); carrot(cx + 0.5f, fl - 38, 6);
                    dot(cx, fl - 28, 0.9f); dot(cx, fl - 24, 0.9f);
                    using (var r = B(205, 45, 55)) { g.FillRectangle(r, cx - 6, fl - 34, 12, 2.6f); g.FillRectangle(r, cx + 2, fl - 34, 2.6f, 7); }
                    using (var k = new SolidBrush(coal)) { g.FillRectangle(k, cx - 6.5f, fl - 45, 13, 1.8f); g.FillRectangle(k, cx - 4.2f, fl - 54, 8.4f, 9.5f); }
                    using (var band = B(205, 45, 55)) g.FillRectangle(band, cx - 4.2f, fl - 47.5f, 8.4f, 1.8f);
                    break;
                case 1:   // a snow penguin: one big egg with flippers, a beak and orange feet
                    using (var f = B(240, 140, 40)) { g.FillEllipse(f, cx - 9, fl - 3, 8, 3.6f); g.FillEllipse(f, cx + 1, fl - 3, 8, 3.6f); }
                    using (var b = new LinearGradientBrush(new RectangleF(cx - 12, fl - 44, 24, 44), snow, shade, 60f)) g.FillEllipse(b, cx - 12, fl - 44, 24, 43);
                    using (var e = Pn(160, 185, 215, 0.7f)) g.DrawEllipse(e, cx - 12, fl - 44, 24, 43);
                    using (var fl2 = B(185, 205, 232)) { g.FillEllipse(fl2, cx - 15, fl - 30, 6, 15); g.FillEllipse(fl2, cx + 9, fl - 30, 6, 15); }
                    using (var belly = B(255, 255, 255)) g.FillEllipse(belly, cx - 7, fl - 30, 14, 26);
                    dot(cx - 3.2f, fl - 36, 1.2f); dot(cx + 3.2f, fl - 36, 1.2f);
                    using (var bk = B(245, 150, 40)) g.FillPolygon(bk, new[] { new PointF(cx - 2.6f, fl - 33), new PointF(cx + 2.6f, fl - 33), new PointF(cx, fl - 29.5f) });
                    break;
                case 2:   // a wobbly tower of four, a bucket on top
                    stick(cx - 6, 27, cx - 15, 17); stick(cx + 6, 25, cx + 15, 15);
                    ball(cx, fl - 9.5f, 9.5f); ball(cx + 1.5f, fl - 24, 7.5f); ball(cx - 1, fl - 35.5f, 6); ball(cx + 1, fl - 45, 5);
                    dot(cx - 0.8f, fl - 46.2f, 0.8f); dot(cx + 2.8f, fl - 46.2f, 0.8f); carrot(cx + 1.5f, fl - 44.5f, 5);
                    using (var bk = new LinearGradientBrush(new RectangleF(cx - 5, fl - 57, 10, 8), Color.FromArgb(150, 160, 175), Color.FromArgb(95, 105, 120), 0f))
                        g.FillPolygon(bk, new[] { new PointF(cx - 4.5f, fl - 49.5f), new PointF(cx + 6.5f, fl - 49.5f), new PointF(cx + 5, fl - 56.5f), new PointF(cx - 3, fl - 56.5f) });
                    break;
                case 3:   // a snow bear: round ears, a big tummy, a blue scarf
                    ball(cx, fl - 12, 12);
                    ball(cx - 6.5f, fl - 40, 3.4f); ball(cx + 6.5f, fl - 40, 3.4f);
                    ball(cx, fl - 32, 9);
                    using (var m = B(230, 238, 250)) g.FillEllipse(m, cx - 4, fl - 31, 8, 5.5f);
                    dot(cx, fl - 29.8f, 1.2f); dot(cx - 3.4f, fl - 35, 1); dot(cx + 3.4f, fl - 35, 1);
                    using (var r = B(70, 120, 210)) { g.FillRectangle(r, cx - 7.5f, fl - 24.5f, 15, 2.8f); g.FillRectangle(r, cx - 6, fl - 24.5f, 2.8f, 8); }
                    using (var e = B(225, 235, 248)) { g.FillEllipse(e, cx - 11, fl - 5, 7, 4); g.FillEllipse(e, cx + 4, fl - 5, 7, 4); }
                    break;
                default:  // a fish standing on its tail
                    using (var t = new LinearGradientBrush(new RectangleF(cx - 10, fl - 10, 20, 10), snow, shade, 0f))
                        g.FillPolygon(t, new[] { new PointF(cx, fl - 9), new PointF(cx - 10, fl), new PointF(cx + 10, fl) });
                    using (var b = new LinearGradientBrush(new RectangleF(cx - 10, fl - 52, 20, 44), snow, shade, 0f)) g.FillEllipse(b, cx - 10, fl - 52, 20, 45);
                    using (var e = Pn(160, 185, 215, 0.7f)) g.DrawEllipse(e, cx - 10, fl - 52, 20, 45);
                    using (var fin = B(205, 222, 242)) g.FillPolygon(fin, new[] { new PointF(cx + 9, fl - 34), new PointF(cx + 16, fl - 28), new PointF(cx + 9, fl - 24) });
                    using (var sc = Pn(175, 198, 226, 0.6f))
                        for (int i = 0; i < 4; i++) g.DrawArc(sc, cx - 6, fl - 30 + i * 5, 12, 6, 20, 140);
                    dot(cx - 2, fl - 43, 1.6f);
                    using (var sm = Pn(35, 38, 48, 0.8f)) g.DrawArc(sm, cx - 6, fl - 40, 8, 4, 10, 120);
                    break;
            }
            g.ResetClip();
        }

        // A fish to show off: small, medium or a whopper (14, 20 or 32 wide).
        public static readonly int[] CatchW = { 14, 20, 32 }, CatchH = { 8, 11, 16 };
        public static void Catch(Graphics g, int size)
        {
            float w = CatchW[size], h = CatchH[size];
            Color[] cs = { Color.FromArgb(150, 180, 210), Color.FromArgb(120, 170, 205), Color.FromArgb(240, 150, 70) };
            using (var b = new LinearGradientBrush(new RectangleF(0, 0, w, h), ControlPaint.Light(cs[size]), cs[size], 90f))
            {
                g.FillEllipse(b, w * 0.18f, h * 0.12f, w * 0.78f, h * 0.76f);
                g.FillPolygon(b, new[] { new PointF(w * 0.24f, h * 0.5f), new PointF(0.5f, h * 0.08f), new PointF(0.5f, h * 0.92f) });
            }
            using (var e = Pn(70, 90, 120, 0.6f)) g.DrawEllipse(e, w * 0.18f, h * 0.12f, w * 0.78f, h * 0.76f);
            using (var k = B(30, 30, 40)) g.FillEllipse(k, w * 0.78f, h * 0.33f, Math.Max(1.4f, h * 0.14f), Math.Max(1.4f, h * 0.14f));
        }

        // The family's blanket: red, with little white fish on it and a cream folded-over edge
        public static void Blanket(Graphics g, int w)
        {
            float h = QuiltH;
            var shape = new GraphicsPath();
            shape.AddBezier(1, 5, w * 0.3f, 2, w * 0.7f, 2.6f, w - 1, 5);
            shape.AddLine(w - 1, 5, w - 2, h - 0.5f);
            shape.AddLine(w - 2, h - 0.5f, 2, h - 0.5f);
            shape.CloseFigure();
            g.SetClip(shape);
            using (var red = new LinearGradientBrush(new RectangleF(0, 0, w, h), Color.FromArgb(215, 60, 60), Color.FromArgb(170, 35, 45), 90f))
                g.FillRectangle(red, 0, 0, w, h);
            using (var fish = B(255, 240, 235))
                for (int row = 0; row < 2; row++)
                    for (float x = 6 + row * 7; x < w - 4; x += 14)
                    {   // a little fish: body and tail
                        float y = 10 + row * 5.5f;
                        g.FillEllipse(fish, x - 3, y - 1.4f, 5, 2.8f);
                        g.FillPolygon(fish, new[] { new PointF(x + 1.5f, y), new PointF(x + 4, y - 1.8f), new PointF(x + 4, y + 1.8f) });
                    }
            using (var fold = new LinearGradientBrush(new RectangleF(0, 0, w, 7), Color.FromArgb(255, 248, 230), Color.FromArgb(235, 220, 195), 90f))
                g.FillRectangle(fold, 0, 0, w, 7.5f);
            using (var st = new Pen(Color.FromArgb(190, 200, 60, 60), 0.6f) { DashStyle = DashStyle.Dash })
                g.DrawLine(st, 0, 6, w, 6);
            g.ResetClip();
            using (var e = Pn(130, 30, 40, 0.8f)) g.DrawPath(e, shape);
            shape.Dispose();
        }

        // Juniper's patchwork quilt over the sleeping Floppers
        public static void Quilt(Graphics g, int w)
        {
            Color[] cs = { Color.FromArgb(150, 100, 180), Color.FromArgb(90, 180, 190), Color.FromArgb(240, 140, 170), Color.FromArgb(245, 230, 190), Color.FromArgb(110, 140, 210) };
            var shape = new System.Drawing.Drawing2D.GraphicsPath();
            shape.AddBezier(1, 5, w * 0.3f, 2, w * 0.7f, 2.6f, w - 1, 5);
            shape.AddLine(w - 1, 5, w - 2, QuiltH - 0.5f);
            shape.AddLine(w - 2, QuiltH - 0.5f, 2, QuiltH - 0.5f);
            shape.CloseFigure();
            g.SetClip(shape);
            for (int col = 0; col * 7 < w; col++)
                for (int row = 0; row * 6 < QuiltH; row++)
                    using (var b = new SolidBrush(cs[(col * 2 + row * 3 + (col * row) % 2) % cs.Length])) g.FillRectangle(b, col * 7, 1 + row * 6, 7, 6);
            using (var st = new Pen(Color.FromArgb(120, 255, 255, 255), 0.4f) { DashStyle = DashStyle.Dash })
            {
                for (float x = 7; x < w; x += 7) g.DrawLine(st, x, 0, x, QuiltH);
                for (float y = 7; y < QuiltH; y += 6) g.DrawLine(st, 0, y, w, y);
            }
            g.ResetClip();
            using (var e = Pn(120, 90, 140, 0.8f)) g.DrawPath(e, shape);
        }
    }

    // Little speech bubbles with an icon, and name tags.
    static class BubbleArt
    {
        public const int W = 24, H = 22;
        public static int TagWorldW, TagWorldH;     // the last name tag's size, in world units
        public const int Heart = 0, Bang = 1, Question = 2, Note = 3, Zzz = 4, Grr = 5,
                         Wrench = 6, Pillow = 7, Phones = 8, Star = 9, Hearts = 10, Cloud = 11, Fish = 12, Count = 13;

        public static void HeartAt(Graphics g, float cx, float cy, float s, Color c)
        {
            using (var b = new SolidBrush(c))
            {
                g.FillEllipse(b, cx - 4.8f * s, cy - 4.5f * s, 5.4f * s, 5.4f * s);
                g.FillEllipse(b, cx - 0.6f * s, cy - 4.5f * s, 5.4f * s, 5.4f * s);
                g.FillPolygon(b, new[] { new PointF(cx - 4.6f * s, cy - 0.9f * s), new PointF(cx + 4.6f * s, cy - 0.9f * s), new PointF(cx, cy + 4.7f * s) });
            }
        }
        const int SS = 4;

        public static Bitmap Render(int icon)
        {
            using (var big = new Bitmap(Zoom.Px(W) * SS, Zoom.Px(H) * SS, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                    g.ScaleTransform(SS * Zoom.Z, SS * Zoom.Z);

                    // bubble with a little tail pointing down-left toward the penguin
                    using (var path = RoundRect(new RectangleF(1, 1, 22, 15.5f), 6))
                    {
                        path.AddPolygon(new[] { new PointF(5, 15), new PointF(10, 15), new PointF(3.5f, 21) });
                        path.FillMode = FillMode.Winding;
                        using (var fill = new SolidBrush(Color.FromArgb(252, 252, 255))) g.FillPath(fill, path);
                        using (var edge = new Pen(Color.FromArgb(120, 125, 140), 0.9f)) g.DrawPath(edge, path);
                    }
                    using (var cover = new SolidBrush(Color.FromArgb(252, 252, 255)))
                        g.FillRectangle(cover, 5.4f, 14.2f, 4.2f, 1.6f);            // hide the seam under the tail

                    switch (icon)
                    {
                        case Heart:
                            using (var b = new SolidBrush(Color.FromArgb(232, 60, 85)))
                            {
                                g.FillEllipse(b, 7.2f, 4, 5.4f, 5.4f);
                                g.FillEllipse(b, 11.4f, 4, 5.4f, 5.4f);
                                g.FillPolygon(b, new[] { new PointF(7.4f, 7.6f), new PointF(16.6f, 7.6f), new PointF(12, 13.2f) });
                            }
                            break;
                        case Note:
                            using (var b = new SolidBrush(Color.FromArgb(120, 70, 200)))
                            using (var p = new Pen(Color.FromArgb(120, 70, 200), 1.3f))
                            {
                                g.FillEllipse(b, 7.5f, 9.5f, 4.6f, 3.6f);
                                g.FillEllipse(b, 13f, 8.3f, 4.6f, 3.6f);
                                g.DrawLine(p, 11.6f, 11, 11.6f, 3.8f);
                                g.DrawLine(p, 17.1f, 9.8f, 17.1f, 2.6f);
                                g.FillPolygon(b, new[] { new PointF(11, 3.2f), new PointF(17.7f, 2f), new PointF(17.7f, 4.2f), new PointF(11, 5.4f) });
                            }
                            break;
                        case Wrench:       // Wobble's fixing something
                        {
                            var st = g.Save();
                            g.TranslateTransform(12, 8.6f);
                            g.RotateTransform(40);
                            using (var b = new SolidBrush(Color.FromArgb(110, 120, 138)))
                            {
                                g.FillRectangle(b, -1.3f, -5.5f, 2.6f, 8.5f);
                                g.FillRectangle(b, -3.8f, 2.4f, 7.6f, 2.3f);
                                g.FillRectangle(b, -3.8f, 2.4f, 2.3f, 4.6f);
                                g.FillRectangle(b, 1.5f, 2.4f, 2.3f, 4.6f);
                                g.FillEllipse(b, -2.3f, -7.6f, 4.6f, 4.6f);
                            }
                            g.Restore(st);
                            break;
                        }
                        case Pillow:       // Pebble's bedtime
                            using (var path = RoundRect(new RectangleF(4.5f, 4.4f, 15, 9), 3.6f))
                            using (var b = new LinearGradientBrush(new RectangleF(4, 4, 16, 10), Color.FromArgb(240, 244, 255), Color.FromArgb(160, 178, 232), 90f))
                            using (var edge = new Pen(Color.FromArgb(95, 110, 175), 1f))
                            { g.FillPath(b, path); g.DrawPath(edge, path); }
                            using (var dot = new SolidBrush(Color.FromArgb(115, 130, 200))) g.FillEllipse(dot, 11.2f, 8.1f, 1.6f, 1.6f);
                            break;
                        case Phones:       // Ziggy's own tunes
                            using (var band = new Pen(Color.FromArgb(70, 70, 82), 1.7f)) g.DrawArc(band, 6.3f, 3.4f, 11.4f, 11, 185, 170);
                            using (var b = new SolidBrush(Color.FromArgb(235, 70, 150)))
                            { g.FillEllipse(b, 4.6f, 7.4f, 4.4f, 6.2f); g.FillEllipse(b, 15f, 7.4f, 4.4f, 6.2f); }
                            break;
                        case Star:         // Puddle: ta-da!
                        {
                            var pts = new PointF[10];
                            for (int k = 0; k < 10; k++)
                            {
                                double t = -Math.PI / 2 + k * Math.PI / 5;
                                float r = k % 2 == 0 ? 6.4f : 2.7f;
                                pts[k] = new PointF(12 + (float)Math.Cos(t) * r, 9 + (float)Math.Sin(t) * r);
                            }
                            using (var b = new SolidBrush(Color.FromArgb(255, 200, 30))) g.FillPolygon(b, pts);
                            using (var edge = new Pen(Color.FromArgb(200, 130, 0), 0.8f)) g.DrawPolygon(edge, pts);
                            break;
                        }
                        case Hearts:       // Waddles, full of love
                            HeartAt(g, 8.6f, 6.6f, 0.62f, Color.FromArgb(255, 130, 165));
                            HeartAt(g, 14.4f, 8.8f, 0.8f, Color.FromArgb(232, 60, 85));
                            break;
                        case Fish:         // gone fishing
                            Art.Fish(g, 12, 8.8f, 0, 15);
                            break;
                        case Cloud:        // grumpy
                            using (var b = new SolidBrush(Color.FromArgb(120, 128, 145)))
                            {
                                g.FillEllipse(b, 5, 6, 7, 6);
                                g.FillEllipse(b, 9, 3.4f, 7.5f, 7.5f);
                                g.FillEllipse(b, 13.5f, 6, 6, 5.5f);
                                g.FillRectangle(b, 7.5f, 8.5f, 10, 3.4f);
                            }
                            using (var rain = new Pen(Color.FromArgb(70, 130, 220), 1.1f))
                            {
                                g.DrawLine(rain, 9, 12.8f, 8.2f, 15);
                                g.DrawLine(rain, 12.5f, 12.8f, 11.7f, 15);
                                g.DrawLine(rain, 16, 12.8f, 15.2f, 15);
                            }
                            break;
                        default:
                            string text = icon == Bang ? "!" : icon == Question ? "?" : icon == Grr ? "grr" : "zzz";
                            Color col = icon == Bang ? Color.FromArgb(225, 90, 20)
                                      : icon == Question ? Color.FromArgb(40, 110, 210)
                                      : icon == Grr ? Color.FromArgb(205, 40, 40) : Color.FromArgb(70, 120, 190);
                            float size = icon == Zzz || icon == Grr ? 8.5f : 11f;
                            using (var f = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel))
                            using (var b = new SolidBrush(col))
                            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                                g.DrawString(text, f, b, new RectangleF(1, 1, 22, 15.5f), sf);
                            break;
                    }
                }
                var small = new Bitmap(Zoom.Px(W), Zoom.Px(H), PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(small))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(big, new Rectangle(0, 0, Zoom.Px(W), Zoom.Px(H)));
                }
                return small;
            }
        }

        // A dark rounded tag with the penguin's name in white; the leader's is gold, with a star.
        // friend / rival, if given, go on a small second line: "♥ Pebble  grr Ziggy".
        public static Bitmap RenderTag(string name, bool leader = false, string friend = null, string rival = null)
        {
            if (leader) name = "★ " + name;
            var ink = leader ? Color.FromArgb(255, 214, 70) : Color.White;
            string fs = friend != null ? "♥ " + friend : null, rs = rival != null ? "grr " + rival : null;
            using (var f = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var small = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                SizeF sz, fsz = SizeF.Empty, rsz = SizeF.Empty;
                using (var tmp = new Bitmap(1, 1)) using (var mg = Graphics.FromImage(tmp))
                {
                    sz = mg.MeasureString(name, f);
                    if (fs != null) fsz = mg.MeasureString(fs, small);
                    if (rs != null) rsz = mg.MeasureString(rs, small);
                }
                bool sub = fs != null || rs != null;
                float subW = fsz.Width + rsz.Width + (fs != null && rs != null ? 4 : 0);
                int w = (int)Math.Ceiling(Math.Max(sz.Width, subW)) + 10, h = sub ? 30 : 18;
                TagWorldW = w; TagWorldH = h;
                var b = new Bitmap(Zoom.Px(w), Zoom.Px(h), PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(b))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(Zoom.Z, Zoom.Z);
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using (var path = RoundRect(new RectangleF(0.5f, 0.5f, w - 1, h - 1), 8))
                    using (var bg = new SolidBrush(Color.FromArgb(225, 28, 32, 44)))
                    using (var edge = new Pen(leader ? Color.FromArgb(230, 255, 200, 60) : Color.FromArgb(200, 255, 255, 255), leader ? 1.5f : 1f))
                    {
                        g.FillPath(bg, path);
                        g.DrawPath(edge, path);
                    }
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        using (var inkB = new SolidBrush(ink)) g.DrawString(name, f, inkB, new RectangleF(0, 0, w, 19), sf);
                    if (sub)
                    {
                        float x = (w - subW) / 2f;
                        if (fs != null)
                        {
                            using (var pink = new SolidBrush(Color.FromArgb(255, 140, 170))) g.DrawString(fs, small, pink, x, 15);
                            x += fsz.Width + 4;
                        }
                        if (rs != null)
                            using (var red = new SolidBrush(Color.FromArgb(255, 120, 90))) g.DrawString(rs, small, red, x, 15);
                    }
                }
                return b;
            }
        }

        static GraphicsPath RoundRect(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    // ---------------------------------------------------------------- windows

    // One penguin's window: layered, per-pixel alpha. Clicks on fully transparent
    // pixels fall through to whatever is underneath, so only the penguin is clickable.
    // The size setting. The penguins' world keeps its own units (a penguin is always 53 x 63 of them); on screen one unit
    // is Z pixels. Everything coming in from the screen (work areas, windows, the cursor) is divided by Z, and every
    // sprite is drawn Z times bigger and placed at Z times its position, so the whole world scales together.
    static class Zoom
    {
        public static float Z = 1f;
        public static readonly float[] Sizes = { 1f, 1.3f, 1.6f };
        public static readonly string[] SizeNames = { "Small", "Medium", "Large" };
        public static int Px(int n) { return Math.Max(1, (int)Math.Round(n * Z)); }           // a sprite's size in pixels
        public static int Scr(int v) { return (int)Math.Round(v * Z); }                        // a position: world -> screen
        public static int Wld(int v) { return (int)Math.Round(v / Z); }                        // ...and screen -> world
        public static Rectangle Wld(Rectangle r) { return Rectangle.FromLTRB(Wld(r.Left), Wld(r.Top), Wld(r.Right), Wld(r.Bottom)); }
        public static Point CursorPos { get { var c = System.Windows.Forms.Cursor.Position; return new Point(Wld(c.X), Wld(c.Y)); } }
    }

    class SpriteWindow : Form
    {
        readonly int wd, ht;
        readonly bool through;     // fully click-through (bubbles, name tags)

        public SpriteWindow() : this(Art.W, Art.H) { }

        public SpriteWindow(int w, int h, bool clickThrough = false, bool pixels = false)   // w, h in world units (or pixels)
        {
            if (!pixels) { w = Zoom.Px(w); h = Zoom.Px(h); }
            wd = w; ht = h; through = clickThrough;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            Size = new Size(w, h);
            Cursor = Cursors.Hand;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80000 /*LAYERED*/ | 0x80 /*TOOLWINDOW*/ | 0x08000000 /*NOACTIVATE*/ | 0x8 /*TOPMOST*/;
                if (through) cp.ExStyle |= 0x20 /*TRANSPARENT*/;
                return cp;
            }
        }
        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21 /*WM_MOUSEACTIVATE*/) { m.Result = new IntPtr(3) /*MA_NOACTIVATE*/; return; }
            base.WndProc(ref m);
        }

        public void Draw(IntPtr screenDC, IntPtr memDC, IntPtr hbm, int x, int y, byte alpha = 255)
        {
            var old = Native.SelectObject(memDC, hbm);
            var pos = new Native.POINT { X = x <= -30000 ? x : Zoom.Scr(x), Y = y <= -30000 ? y : Zoom.Scr(y) };
            var size = new Native.SIZE { cx = wd, cy = ht };
            var src = new Native.POINT();
            var blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = alpha, AlphaFormat = 1 };
            Native.UpdateLayeredWindow(Handle, screenDC, ref pos, ref size, memDC, ref src, 0, ref blend, 2 /*ULW_ALPHA*/);
            Native.SelectObject(memDC, old);
        }
    }

    // Invisible window that receives the global "shoo" hotkey.
    class HotkeyWindow : NativeWindow
    {
        public event EventHandler Pressed;
        public HotkeyWindow() { CreateHandle(new CreateParams()); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312 /*WM_HOTKEY*/ && Pressed != null) Pressed(this, EventArgs.Empty);
            base.WndProc(ref m);
        }
    }

    // ---------------------------------------------------------------- family

    // Who gets on with whom among the core six. Fixed: these don't change.
    static class Family
    {
        // first listed = shown on the name tag
        static readonly string[][] FriendPairs = {
            new[] { "Waddles", "Pebble" },     // best friends
            new[] { "Ziggy", "Pip" },          // big brother, little brother
            new[] { "Wobble", "Puddle" },      // Wobble admires Puddle (and copies her slides)
            new[] { "Waddles", "Pip" },        // Waddles looks out for the little one
            new[] { "Juniper", "Pearl" },      // next door: Juniper and the littlest Flopper
            new[] { "Bubbles", "Bolt" },       // the captain and his first mate
            new[] { "Doodle", "Mochi" },       // the artist and her favourite (well-fed) model
        };
        public static readonly string[][] RivalPairs = {
            new[] { "Puddle", "Ziggy" },       // the two fast ones
            new[] { "Pebble", "Ziggy" },       // Ziggy keeps waking Pebble up
            new[] { "Ziggy", "Bubbles" },      // the two leaders: the real feud between the families
        };

        static bool In(string[][] pairs, string a, string b)
        {
            foreach (var pr in pairs) if ((pr[0] == a && pr[1] == b) || (pr[0] == b && pr[1] == a)) return true;
            return false;
        }
        static List<string> Of(string[][] pairs, string name)
        {
            var list = new List<string>();
            foreach (var pr in pairs) { if (pr[0] == name) list.Add(pr[1]); else if (pr[1] == name) list.Add(pr[0]); }
            return list;
        }

        // Across the fence: the two leaders are proper rivals (in RivalPairs); these are only pretending to be.
        public static readonly string[][] SoftPairs = {
            new[] { "Puddle", "Bolt" },        // the two speedsters: who's faster? (neither will admit they like it)
            new[] { "Pebble", "Mochi" },       // she keeps pinching his snacks... and they keep ending up napping together
            new[] { "Wobble", "Doodle" },      // she sneers at his work, then sketches it when he isn't looking
            new[] { "Waddles", "Juniper" },    // the two sensible ones: secretly firm friends
        };
        public static bool SoftRivals(string a, string b) { return In(SoftPairs, a, b); }
        public static bool AreFriends(string a, string b) { return In(FriendPairs, a, b); }
        public static bool AreRivals(string a, string b) { return In(RivalPairs, a, b); }
        public static bool Admires(string fan, string star) { return fan == "Wobble" && star == "Puddle"; }
        public static List<string> FriendsOf(string name) { return Of(FriendPairs, name); }
        public static List<string> RivalsOf(string name) { return Of(RivalPairs, name); }
        public static string BestFriend(string name) { var l = FriendsOf(name); return l.Count > 0 ? l[0] : null; }
        public static string Rival(string name) { var l = RivalsOf(name); return l.Count > 0 ? l[0] : null; }

        public static string Label(string name, string other)
        {
            if ((name == "Waddles" && other == "Pebble") || (name == "Pebble" && other == "Waddles")) return "best friend";
            if (name == "Ziggy" && other == "Pip") return "little brother";
            if (name == "Pip" && other == "Ziggy") return "big brother";
            if (name == "Wobble" && other == "Puddle") return "hero";
            if (name == "Puddle" && other == "Wobble") return "biggest fan";
            return null;
        }
    }

    // A little window listing who's friends with whom.
    class ChartForm : Form
    {
        readonly string[] names;

        public ChartForm(string[] coreNames)
        {
            names = coreNames;
            Text = "Penguin friendships";
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(430, 36 + names.Length * 34);
            BackColor = Color.FromArgb(28, 32, 44);
            DoubleBuffered = true;
            TopMost = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var head = new Font("Segoe UI", 11f, FontStyle.Bold))
            using (var nameF = new Font("Segoe UI", 10.5f, FontStyle.Bold))
            using (var body = new Font("Segoe UI", 9.5f))
            using (var white = new SolidBrush(Color.White))
            using (var gold = new SolidBrush(Color.FromArgb(255, 214, 70)))
            using (var pink = new SolidBrush(Color.FromArgb(255, 140, 170)))
            using (var red = new SolidBrush(Color.FromArgb(255, 120, 90)))
            using (var dim = new SolidBrush(Color.FromArgb(150, 160, 180)))
            {
                g.DrawString("Who gets on with whom", head, white, 14, 8);
                float y = 38;
                foreach (var n in names)
                {
                    g.DrawString(n == "Ziggy" ? "★ Ziggy" : n, nameF, n == "Ziggy" ? gold : white, 14, y);
                    float x = 104;
                    foreach (var f in Family.FriendsOf(n))
                    {
                        string lab = Family.Label(n, f);
                        string t = "♥ " + f + (lab != null ? " (" + lab + ")" : "");
                        g.DrawString(t, body, pink, x, y + 1);
                        x += g.MeasureString(t, body).Width + 6;
                    }
                    foreach (var r in Family.RivalsOf(n))
                    {
                        string t = "grr " + r;
                        g.DrawString(t, body, red, x, y + 1);
                        x += g.MeasureString(t, body).Width + 6;
                    }
                    if (x == 104) g.DrawString("-", body, dim, x, y + 1);
                    y += 34;
                }
            }
        }
    }

    // ---------------------------------------------------------------- state

    // How a penguin tends to behave. The core five each have their own; everyone else is Ordinary.
    class Personality
    {
        public string Trait;
        // chance weights for: look, wave, sleep, slide, dance, hop, fly
        public int[] Weights = { 20, 15, 12, 18, 12, 16, 7 };
        public float SpeedMin = 1.2f, SpeedRange = 1.0f;
        public int Restless = 240;          // 1-in-N chance per walking tick to start something
        public float SlideMin = 5f;         // belly-slide launch speed
        public int ClimbPct = 65;           // chance to climb a window it walks into
        public int TripOdds;                // 1-in-N chance per walking tick to trip over (0 = never)
        public int CuriousTicks = 16;       // how long the cursor must linger before it stops to look
        public int GreetRange = 31;         // how close another penguin must be to say hi
        public int PetHearts = 60;          // ticks between hearts while petted
        public int PetLimit;                // after this long being petted: PetEnd (0 = enjoys it forever)
        public int PetEnd = -1;
        public int Accessory = Art.NoOutfit;
        public bool Leader;                 // leads parades, snowmen and tug of war
        public bool Small;                  // drawn smaller (shorter head for stacking)
        public bool TagAlong;               // follows the big ones around and copies them

        public static readonly Personality Ordinary = new Personality { Trait = "ordinary" };

        public static Personality For(string name)
        {
            switch (name)
            {
                case "Pebble": return new Personality {   // sleepy: naps a lot, ambles, dozes off when petted
                    Trait = "sleepy", Weights = new[] { 20, 8, 42, 6, 4, 10, 2 }, SpeedMin = 0.8f, SpeedRange = 0.5f,
                    Restless = 300, ClimbPct = 35, PetLimit = 220, PetEnd = PenguinApp.SLEEP, Accessory = Art.Nightcap };
                case "Waddles": return new Personality {  // friendly: waves at everyone, notices you fast, loves pets
                    Trait = "friendly", Weights = new[] { 20, 38, 8, 10, 12, 10, 2 }, SpeedMin = 1.0f, SpeedRange = 0.6f,
                    CuriousTicks = 6, GreetRange = 70, PetHearts = 35, Accessory = Art.Scarf };
                case "Wobble": return new Personality {   // clumsy: trips over nothing, fumbles climbs (hence the hard hat)
                    Trait = "clumsy", Weights = new[] { 28, 14, 10, 18, 14, 14, 2 }, SpeedMin = 1.0f, SpeedRange = 0.8f,
                    ClimbPct = 30, TripOdds = 900, Accessory = Art.HardHat };
                case "Puddle": return new Personality {   // slider: belly-slides everywhere, fast
                    Trait = "slippery", Weights = new[] { 12, 10, 8, 52, 6, 10, 2 }, SlideMin = 7f,
                    Restless = 170, Accessory = Art.Goggles };
                case "Pip": return new Personality {      // the little brother: small, quick little steps, tags along and copies the big ones
                    Trait = "little brother", Weights = new[] { 18, 22, 8, 14, 14, 22, 2 }, SpeedMin = 1.6f, SpeedRange = 0.6f,
                    CuriousTicks = 8, GreetRange = 48, PetHearts = 40, TripOdds = 2500, ClimbPct = 50,
                    Small = true, TagAlong = true, Accessory = Art.Propeller };
                // ---- the Floppers, next door
                case "Bubbles": return new Personality {  // the captain: brisk march, keeps watch from up high, no time for cuddles
                    Trait = "captain", Weights = new[] { 34, 8, 5, 8, 4, 12, 9 }, SpeedMin = 1.5f, SpeedRange = 0.4f,
                    Restless = 190, ClimbPct = 90, CuriousTicks = 24, PetLimit = 90, PetEnd = PenguinApp.WALK, Accessory = Art.SailorCap };
                case "Juniper": return new Personality {  // the gentle one: knits, waves, slow and steady, loves a cuddle
                    Trait = "motherly", Weights = new[] { 26, 30, 14, 3, 8, 6, 2 }, SpeedMin = 0.8f, SpeedRange = 0.4f,
                    ClimbPct = 25, CuriousTicks = 8, GreetRange = 65, PetHearts = 35, Accessory = Art.Shawl };
                case "Bolt": return new Personality {     // sporty show-off: fast, slides and hops, always warming up
                    Trait = "sporty", Weights = new[] { 10, 10, 3, 34, 8, 28, 7 }, SpeedMin = 2.0f, SpeedRange = 0.8f,
                    Restless = 140, SlideMin = 6.5f, ClimbPct = 80, Accessory = Art.Sweatband };
                case "Doodle": return new Personality {   // the artist: watches everything, aloof... "hmph" if you pet her too long
                    Trait = "artsy", Weights = new[] { 38, 6, 10, 8, 14, 6, 3 }, SpeedMin = 1.0f, SpeedRange = 0.5f,
                    CuriousTicks = 30, PetLimit = 130, PetEnd = PenguinApp.LOOK, Accessory = Art.Beret };
                case "Mochi": return new Personality {    // the foodie: snacks, naps, in no hurry
                    Trait = "foodie", Weights = new[] { 22, 14, 28, 8, 10, 8, 2 }, SpeedMin = 0.9f, SpeedRange = 0.5f,
                    Restless = 260, ClimbPct = 40, PetHearts = 40, Accessory = Art.Bow };
                case "Pearl": return new Personality {    // the youngest: small, bouncy, tags along after her family
                    Trait = "little sister", Weights = new[] { 18, 24, 8, 14, 16, 20, 2 }, SpeedMin = 1.5f, SpeedRange = 0.5f,
                    CuriousTicks = 8, GreetRange = 48, PetHearts = 40, TripOdds = 2500, ClimbPct = 50,
                    Small = true, TagAlong = true, Accessory = Art.EggShell };
                case "Ziggy": return new Personality {    // the leader, and hyper: dances, hops, flies, hurries; too busy for long pets
                    Trait = "leader", Leader = true, Weights = new[] { 8, 10, 2, 12, 32, 26, 10 }, SpeedMin = 2.0f, SpeedRange = 0.9f,
                    Restless = 130, ClimbPct = 90, PetLimit = 110, PetEnd = PenguinApp.DANCE, Accessory = Art.Headphones };
            }
            return Ordinary;
        }
    }

    class Penguin
    {
        public Personality Me = Personality.Ordinary;
        public int PetTicks;                  // how long the cursor has rested on this penguin
        public int ThrowCool, ThrowAnim, HitTimer;   // snowball fight
        public float HopFromX, HopFromY;      // tower: where the hop up started
        public Penguin HopOnto;               // tower: whose head it is hopping onto
        public float SummonY;                 // called to an activity: the floor it flies down to
        public Penguin SummonOnto;            // ...or the window this penguin is standing on (Pip, to Pearl's balcony)
        public int RideFor;                   // piggyback: how long to ride once up (0 = until told to get down)
        public Penguin HelpedBy;              // Pip: the big sibling coming to help it up
        public Penguin Buddy;                 // walking together: the friend it keeps step with
        public Penguin CatchWho, Catcher;     // the catch: who it is running to catch / who is coming to catch it
        public bool PendingSlide, SlideFail;  // copying a slide (after a short look), and botching it
        public int SlideDir, NapUntil;        // which way to slide; until when someone is already napping beside it
        public Penguin Target;                // ambush: the rival it's throwing at
        public bool Pest;                     // hopped onto a rival's head uninvited
        public int GlareUntil;                // you flung its friend: it glares at your cursor until then
        public int PetTotal;                  // how much you've petted it this session
        public Penguin MakeUpWith;            // after sulking: the sibling who comes to make up
        public bool LaughNext;                // hit by a snowball: laughs it off once the stars clear
        public bool Returning;                // just dropped back in: the family says hello when it lands
        public bool WaveAfter;                // waking from bedtime: wave at you after the yawn
        public int Fish, EatT;                // dinner: fish still to eat, and how far through this one
        public bool Dozing;                   // fell asleep at the dinner table
        public int PileAt;                    // parade pile-up: when it crashed into the one in front (0 = still up)
        public float PrevX;                   // where it was at the start of this tick (did it walk?)
        public int PoseKind;                  // screenshot: 0 wave, 1 ta-da
        public int GogglesUntil;              // Puddle: goggles down over the eyes until then
        public int ScarfUntil;                // Bubbles: wearing Juniper's scarf until then
        public bool HatAskew;                 // Wobble: hard hat knocked crooked
        public bool Pillow;                   // Pebble: asleep on his pillow
        public string CopyName;               // Pip: whose idle habit he's copying
        public bool Tiptoe;                   // Pip: tiptoeing past someone asleep
        public int Juggle;                    // Wobble: fumbling the fish he was thrown
        public bool FixWall;                  // Wobble: walked into a wall (might fix it)
        public List<Penguin> Visits;          // Waddles: who's still to say hi to
        public bool HoldPet;                  // waiting, and being patted / given a scarf
        public int Attn;                      // inspection pose: 0 attention, 1 salute, 2 dozing, 3 posing, 4 waving
        public FishHole Hole;                 // ice fishing: its hole in the ice
        public int FishPhase, FishT, Catches; // 0 chipping the hole, 1 waiting, 2 a bite!, 3 caught one
        public bool FishNap;                  // nodded off over the rod
        public bool HugNap, Wobbly;           // group hug: fell asleep in it / losing balance in a squeeze
        public int Shiver;                    // family huddle: brrr, still cold
        public int Pose;                      // at a meeting: what it's doing (see MeetFrame)
        public float GigV, GigA, GigB;        // at a show: walking speed, and two spots of its own (home, the snow pile...)
        public int GigStep;
        public float GigLift;                 // standing on something (a stage, a stool)
        public float X, Y, Vx, Vy, Speed;   // X = centre, Y = feet (screen coords)
        public int Dir = 1;                 // 1 right, -1 left
        public int State;
        public bool OnFloor;                // standing on the taskbar / bottom of the work area
        public IntPtr Surf;                 // window it stands on (or climbs)
        public bool Umbrella, Moved, Spin, Near, NextSlide, Shooed;
        public float FlyBaseY, SlideV, HopV, HopOff, GrabDx, GrabDy;
        public Point Down;
        public int AfterLand, Cooldown, BumpCool, ClimbCool, NextDir;
        public int Tick, Timer;
        public Penguin Base, Rider;         // stacking
        public object Job;                  // Snowman or Tug this penguin is part of
        public float TargetX, TugOff;       // where to walk to for a job / place on the rope
        public int FaceDir, NextState, WatchX;
        public int TypeFrame, ShakeTimer;     // typing along with you
        public int NearTicks;                 // how long the cursor has hovered close by
        // speech bubble
        public int Bubble = -1, BubbleTimer, QCool;
        public SpriteWindow BubbleWin;
        public int BubbleKey = -1, BubbleX, BubbleY;
        // name tag
        public string Name;
        public bool Hovered;
        public int HoverLinger;
        public SpriteWindow TagWin;
        public IntPtr TagBmp;
        public int TagW, TagH = 18, TagX = int.MinValue, TagY;
        public bool TagShown, BubbleShown;
        public SpriteWindow Win;
        public int LastFrame = -1, LastX = int.MinValue, LastY = int.MinValue;
        public int Mood, MoodUntil;           // a passing mood (Art.Happy...) and until when
        public int PrevState = -1;            // last tick's state (moods on the way out of a tumble, a pet...)
        public int Stumble, Twirl;            // Wobble's stumble / Pearl's twirl, mid-walk
        public int SantaUntil;                // Flipmas: in a Santa hat till then
        public int HabitPhase, HabitT, HabitNext;        // a habit of their own: which part, how long into it; none again before HabitNext
    }

    class Snowman
    {
        public float X;
        public int Stage = -1, Progress, Life, MeltTimer, Idle, Style;   // Style: 0 the classic, 1-4 PropArt.Snowy's
        public bool Melting;
        public List<Penguin> Crew = new List<Penguin>();
        public SpriteWindow Win;
        public int LastKey = -1, LastX, LastY;
    }

    class Tug
    {
        public List<Penguin> Left = new List<Penguin>(), Right = new List<Penguin>();
        public float C, C0, V, SL = 1, SR = 1;
        public int Phase, Timer, BoostL, BoostR, RopeOff;
        public bool Versus;                 // the family vs the Floppers
        public bool Snap; public int SnapAt;   // this time the rope gives way (Timer == SnapAt)
        public SpriteWindow Rope;
        public IntPtr RopeBmp;
        public List<Penguin> All() { var a = new List<Penguin>(Left); a.AddRange(Right); return a; }
    }

    class Snowball
    {
        public float X, Y, Vx, Vy;
        public Penguin Target, From;        // an ambush: who it's meant for, and who threw it
        public bool FromLeft;
        public int Life, Flight;            // dinner fish: ticks flown / ticks to arrive
        public bool Right;
        public SpriteWindow Win;
    }

    // Two teams lobbing snowballs at each other; the team with more hits wins.
    class Fight
    {
        public List<Penguin> Left = new List<Penguin>(), Right = new List<Penguin>();
        public List<Snowball> Balls = new List<Snowball>();
        public int Timer, HitsL, HitsR;
        public bool Versus;
        public List<Penguin> All() { var a = new List<Penguin>(Left); a.AddRange(Right); return a; }
    }

    // Penguins hop onto each other's heads, Ziggy on top, until it wobbles and topples.
    class Tower
    {
        public List<Penguin> Crew;          // [0] is the base, the rest climb in order
        public float Site;
        public int Built, Phase, Timer;     // Built = penguins in the stack so far
                                            // Phase: 0 lining up + stacking, 1 admiring, 3 the base takes it for a stroll, 2 wobbling, 4 fallen
        public int Wait, Leg, Legs;         // lining up: how long so far / the stroll: legs walked, and how many it'll be
        public float Pace = 0.6f;           // the stroll: how fast this leg
        public int Dir = 1;                 // which side the queue waits on (-1: to the right of the base)
        public Tower Rival;                 // a tower race against the neighbours
        public bool Won;
        public bool Frost, Joint;           // the Floppers' own tower / one giant tower, both families together
    }

    // Everyone dances in time; Ziggy DJs if he's there.
    class Party
    {
        public List<Penguin> Crew;
        public Penguin Dj;
        public int Timer;
        public List<Penguin> Left, Right;   // a dance-off: the two families take turns
    }

    // Two rivals race to the edge of the screen; their friends cheer.
    class Race
    {
        public Penguin A, B;
        public int Dir, Phase, Timer;
        public float Finish;
        public List<Penguin> Fans = new List<Penguin>();
    }

    // After a team game: everyone lines up, high-fives down the line, and cheers together.
    class GoodGame { public List<Penguin> Crew; public int Phase, Timer, T; }

    // Keeping warm like real emperor penguins: a tight cluster that slowly shuffles, Pip in the middle.
    class Huddle { public List<Penguin> Order; public float Center; public int Timer, T, ShakeOff; public bool FromLeft; public Penguin Napper; }

    // Everyone lines up for a family photo. Flash!
    class Photo
    {
        public List<Penguin> Crew;
        public int Phase, Timer;
        public bool PebbleNaps;
        public SpriteWindow Flash;
        public IntPtr FlashBmp;
        public Penguin Snapper;               // taking the photo (null: the self-timer)
        public SpriteWindow Cam;
        public int FX, FY;
    }

    // A hole in the ice for fishing (drawn in its own little window on the floor).
    class FishHole
    {
        public SpriteWindow Win;
        public int Key = -1, X, Y, A = -1;
    }

    // Ziggy inspects the troops: everyone lines up at attention and he walks down the line.
    class Inspection
    {
        public Penguin Chief;
        public List<Penguin> Line = new List<Penguin>(), Todo;
        public int Dir, Phase, T, Age;
        public bool Walking;
    }

    // Waddles calls everyone to dinner and hands out fish. Ziggy gives his to Pip; Pebble nods off mid-meal.
    class Dinner
    {
        public List<Penguin> Crew;           // seated left to right, facing the cook
        public Penguin Cook;
        public int Phase, Timer, Serve, T, Age;
        public bool PebbleNaps, Shared;
        public List<Snowball> Fish = new List<Snowball>();
        public SpriteWindow Bucket;
        public float BX;
        public int BY;
    }

    // A media player is open: everyone sits in a row and watches, munching fish.
    class Movie
    {
        public List<Penguin> Crew;
        public IntPtr Win;
        public int Age, LastSeen;
        public bool Browser;                // a video site in the browser (rather than a media player)
    }

    // Lights out: everyone snuggles up in a row. Waddles tucks Pip in, Ziggy keeps watch for a bit.
    class Bedtime
    {
        public List<Penguin> Crew; public bool Idle; public int Start;
        public bool Frost; public float C, Half; public int Floor = int.MinValue, Stage = -1, Shown = -1, T;
        public SpriteWindow Cover; public IntPtr[] Pics;          // the family's blanket, or Juniper's quilt
    }

    // Pet one penguin long enough and everyone comes over for a cuddle.
    class Hug
    {
        public Penguin Center;
        public List<Penguin> Crew;
        public int T, Squeeze;              // how long it's gone on; a squeeze in progress
        public bool Auto;                   // started by itself (not by petting): the middle one hugs too, and it ends on its own
    }

    // A little heart floating up from a group hug.
    // Two neighbours from either side meet up in the middle: Kind = which pair (see PenguinApp.MeetPairs).
    class Meeting
    {
        public Penguin A, B;                  // A from the family, B a Flopper
        public int Kind, Spot, T, Wait;
        public float X;
        public bool Arrived, Nap;
        public Penguin Catcher;               // a date: the parent who's spotted them
        public int Caught;                    // ...and when they got there (0 = not yet)
        public List<Penguin> Crew;            // the picnic: everyone
        public SpriteWindow Blanket;
        public IntPtr BlanketHbm;             // drawn to fit everyone at the picnic
        public int Build = -1, BuildStage, BuildShown = -1;   // the art critique: what Wobble's making
        public SpriteWindow BuildWin;
        public float BuildX;
        public int BlanketW;
        public int Floor;
        public int Step, Mark, Way, Roll, Sub;   // pairs at home: how far along, which way, a dice roll
        public float PX;                      // ...the ramp / the finish line
        public bool Oops, Broken;             // ...does it go wrong this time; has the ramp given way
    }

    // One of them hosts something of their own: storytime, a sing-along, a snow fort...
    // A family's cabin and front lawn (scenery).
    class Home
    {
        public bool Frost, Up;
        public int Gen;
        public Rectangle Area;
        public Thing House;
    }

    class Gig
    {
        public int Kind, T, Wait = 500, Phase, Step, Mark, Dir = 1, Floor, FortStage = -1, FortShown = -1, Last = -1;
        public Penguin Host;
        public List<Penguin> Crew = new List<Penguin>();     // the host first
        public List<Penguin> Order;                          // storytime: who nods off when
        public Penguin Odd;                                  // copycat: who got it wrong
        public float Center;
        public bool Frost;
        public SpriteWindow Fort;
        public SpriteWindow Easel, Pot;                      // Doodle's easel, Mochi's pot
        public IntPtr[] Pics;                                // the portrait as it comes along
        public int Pic = -1, PicShown = -1, Sub;
        public float EaselX, PotX;
        public Dictionary<Penguin, SpriteWindow> Piles = new Dictionary<Penguin, SpriteWindow>();   // hide and seek: everyone's snow pile
        // both families together: the family's side is 0, the Floppers' 1
        public List<Penguin> Fam, Fro, Acts;
        public Penguin Act;                                  // the build-off's judge
        public SpriteWindow[] Wins = new SpriteWindow[2];
        public int[] Style = new int[2], Hits = new int[2], Max = new int[2], StageOf = { -1, -1 };
        public float[] Spot = new float[2];
        public IntPtr[][] Owned;                             // art made just for this one
        public List<Snowball> Balls = new List<Snowball>();
        public Thing[] Batons = new Thing[2];
        public int Win = -1;
        public Dictionary<Penguin, int> Size = new Dictionary<Penguin, int>();
        public Dictionary<Penguin, float> Seat = new Dictionary<Penguin, float>();
    }

    // Something left standing for a while afterwards (Wobble's birdhouse...), then fading away.
    class Prop
    {
        public SpriteWindow Win;
        public IntPtr Hbm;
        public int X, Y, Life;
    }

    // A prop in a scene: standing on the floor, or held by a penguin. It goes (with a quick fade) once Alive says so.
    class Thing
    {
        public SpriteWindow Win;
        public IntPtr[] R, L;                 // frames (L: facing left; null if it looks the same both ways)
        public int W, H;
        public Penguin Owner;                 // held: follows its owner
        public bool Raised;                   //   ...held up high in the front flipper (a flag)
        public float Dx, Dy;                  //   ...this far in front / up from the feet
        public float[] DxF, DyF;              //   ...or per frame
        public float X; public int Floor;     // standing: bottom centre
        public int Lift;                      //   ...raised up (on a stage)
        public Func<float> MoveX;             //   ...or rolling along the floor
        public bool Left;                     //   ...facing left
        public Func<int> Frame;
        public Func<bool> Alive;
        public bool Front;                    // kept in front of the penguins
        public bool OwnArt;                   // drawn to fit: delete the frames afterwards
        public object Tag;
        public int Fade = -1, FadeLen = 15, Key = -1, LX, LY, LA;
    }

    class Floaty
    {
        public SpriteWindow Win;
        public float X0, Y, Phase, Vx, Vy, Grav;
        public int Life, Max, Kind, Key = -1;       // Kind: 0/1 heart, 2 snowflake, 3 warm breath
    }

    // Follow the leader: everyone marches in a line behind Ziggy.
    class Parade
    {
        public Penguin Leader;
        public List<Penguin> Line = new List<Penguin>();
        public int Timer;
        public bool Kid;                    // Pip trying to lead (only Waddles plays along)
        public int Stunt, StuntT, Stunts, Done, Leaps;   // something exciting on the way: 1 slide train, 2 leapfrog, 3 pile-up
        public Penguin Jumper;              // leapfrog: whose turn it is
        public int LeapT, LeapWait;
        public int StuntCool = 160 + new Random().Next(120);
    }

    class WinInfo { public IntPtr H; public Rectangle R; }

    // Movement history of a window that penguins are on (for riding along / shake detection).
    class Track { public Rectangle R; public int SX, SY, Rev, RevTimer, MoveTimer; }

    // ---------------------------------------------------------------- simulation + tray

    class PenguinApp : ApplicationContext
    {
        public const int FALL = 0, WALK = 1, LOOK = 2, FLY = 3, WAVE = 4, SLEEP = 5, SLIDE = 6, DANCE = 7,
                  HELD = 8, THROWN = 9, CURIOUS = 10, GREET = 11, RIDE = 12, CLIMB = 13, OFF = 14,
                  GOTO = 15, BUILD = 16, ADMIRE = 17, READY = 18, TUG = 19, WATCH = 20, YAWN = 21, SWAY = 22,
                  FACEPLANT = 23, DAZED = 24, PET = 25, FOLLOW = 26, FIGHT = 27, HOPUP = 28, PARTY = 29, SUMMON = 30, HELP = 31, HUG = 32, HIFIVE = 33, TOGETHER = 34, NAPWITH = 35, CATCH = 36,
                  RACE = 37, CHEER = 38, STARE = 39, BLINK = 40, SULK = 41, AMBUSH = 42, SHAKEOFF = 43, SHAKEHANDS = 44, GUARD = 45, JEALOUS = 46,
                  TEASE = 47, MAKEUP = 48, GG = 49, HUDDLE = 50, PHOTO = 51, BED = 52, TUCK = 53, BEDGUARD = 54, DINE = 55, COOK = 56, GROOVE = 57, MOVIE = 58, PEEK = 59, POSE = 60,
                  GOGGLE = 61, HATFIX = 62, SLEEPWALK = 63, LISTEN = 64, IDLE = 65,
                  PILLOW = 66, GRUMP = 67, SCARF = 68, VISIT = 69, REPAIR = 70, SHOWOFF = 71, CLAP = 72,
                  ATTN = 74, INSPECT = 75, CHECKPIP = 76, SNEAK = 77, STARTLE = 78, HOLD = 79, ICEFISH = 80, FISHWATCH = 81,
                  MEET = 82,              // a get-together across the fence (driven by UpdateMeetings)
                  GIG = 83,               // someone's own show: storytime, a concert... (driven by UpdateGigs)
                  WARMUP = 84, ANGEL = 85, FORAGE = 86,   // Bolt's warm-up, Pearl's snow angel, Mochi following her nose
                  SHARE = 87, SNATCH = 88,                // sharing Mochi's fish... or Ziggy pinching it
                  RINK = 89, COURSE = 90,                 // Puddle's ice rink; Bubbles charting a course (Bolt marching behind)
                  COCOA = 91, SKETCH = 92;                // Juniper's cocoa (and her guests); Doodle sketching what she saw
        const int W = Art.W, H = Art.H;
        const int ShooTicks = 2000;    // ~60 s

        readonly IntPtr[,,] hbm = new IntPtr[Art.Outfits, 2, Art.Frames];
        readonly IntPtr screenDC, memDC;
        readonly List<Penguin> penguins = new List<Penguin>();
        List<WinInfo> wins = new List<WinInfo>();
        List<WinInfo> scratch = new List<WinInfo>();
        readonly Dictionary<IntPtr, Track> tracks = new Dictionary<IntPtr, Track>();
        readonly Random rnd = new Random();
        readonly Native.EnumWindowsProc enumCb;
        readonly Timer timer;
        readonly NotifyIcon tray;
        readonly ContextMenuStrip menu;
        readonly HotkeyWindow hotkey;
        bool follow, hotkeyOk;
        Rectangle virt;
        Rectangle[] screenBounds, workAreas;
        int target, ticks, shooUntil;

        // speech bubbles, names, fullscreen
        readonly IntPtr[] bubbleHbm = new IntPtr[BubbleArt.Count];
        static readonly string[] NamePool = {
            "Pebble", "Waddles", "Biscuit", "Nugget", "Pip", "Sprout", "Mochi", "Dumpling", "Puddle", "Flurry",
            "Noodle", "Bean", "Socks", "Tofu", "Marble", "Button", "Crumble", "Snowy", "Pickle", "Fizz",
            "Toast", "Bramble", "Clover", "Ziggy", "Juniper", "Maple", "Sushi", "Pudding", "Tumble", "Wobble",
            "Frosty", "Peanut", "Olive", "Mittens", "Skipper", "Bubbles", "Cocoa", "Hazel", "Sleet", "Gizmo" };
        // The core six: always on screen, always these names (in this order).
        static readonly string[] CoreNames = { "Pebble", "Waddles", "Wobble", "Puddle", "Ziggy", "Pip" };
        // The Floppers: the rival family next door, living on the right-hand side (tray toggle).
        static readonly string[] FrostNames = { "Bubbles", "Juniper", "Bolt", "Doodle", "Mochi", "Pearl" };
        public const int MinPenguins = 6;
        static readonly string[] RandomPool = Array.FindAll(NamePool, n => Array.IndexOf(CoreNames, n) < 0 && Array.IndexOf(FrostNames, n) < 0);
        bool frostOn = true;
        int feud = 70, savedFeud = -1;               // between the families: 100 all-out feud ... 0 firm friends
        readonly List<Meeting> meetings = new List<Meeting>();
        readonly int[] meetCool = new int[20];
        static readonly string[][] MeetPairs = {
            new[] { "Ziggy", "Bubbles" }, new[] { "Puddle", "Bolt" }, new[] { "Pebble", "Mochi" },
            new[] { "Wobble", "Doodle" }, new[] { "Waddles", "Juniper" },
            new[] { "Pip", "Pearl" }, new[] { "Pip", "Pearl" }, new[] { "Pip", "Pearl" },
            new[] { "Waddles", "Juniper" }, new[] { "Wobble", "Doodle" },
            // pairs at home (StartDuo)
            new[] { "Wobble", "Puddle" }, new[] { "Waddles", "Pebble" }, new[] { "Puddle", "Ziggy" }, new[] { "Wobble", "Pebble" },
            new[] { "Bubbles", "Pearl" }, new[] { "Juniper", "Bubbles" }, new[] { "Bolt", "Bubbles" }, new[] { "Juniper", "Mochi" }, new[] { "Doodle", "Mochi" }, new[] { "Doodle", "Doodle" } };
        const int Judge = 9;
        const int LeadersMeet = 0, RaceMeet = 1, SnackMeet = 2, ArtMeet = 3, TeaMeet = 4,
                  MeetCute = 5, DateMeet = 6, Balcony = 7, Picnic = 8;
        const int FirstDuo = 10, RampDuo = 10, FishDuo = 11, ZigRace = 12, ToolNap = 13,
                  SaluteDuo = 14, KnitDuo = 15, PushDuo = 16, SnackDuo = 17, SketchDuo = 18, DrawSolo = 19;
        const int SnugW = 30;
        // Pip and Pearl: have they met yet, and how many secret dates (and getting-caughts) since the last picnic
        int romance, dates, savedRomance = -1, savedDates = -1;
        int judgeAt;                                    // a snowman's just been finished: Doodle will be over to "critique" it
        const string SettingsKey = @"Software\DesktopPenguins";
        readonly List<string> unusedNames = new List<string>(RandomPool);
        bool hiddenFs;

        // snowman & tug of war
        readonly IntPtr[] snowHbm = new IntPtr[SnowArt.Stages];
        Snowman snow;
        Tug tug;
        Parade parade;
        Fight fight;
        readonly List<Tower> towers = new List<Tower>();
        Party party;
        Hug hug;
        Race race;
        GoodGame gg;
        Huddle huddle;
        Photo photo;
        Bedtime bedtime;
        Dinner dinner;
        // The Floppers' own family activity, running alongside the family's on their side of the screen.
        // (Update and End work on the plain fields; FrostSide swaps these in for the length of a call.)
        Huddle fHuddle; Photo fPhoto; Bedtime fBedtime; Dinner fDinner; Hug fHug; Parade fParade;
        bool frostTurn, twinStart, wasTwin;
        int twinCool;
        object twinOf;
        readonly List<int> frostBag = new List<int>();   // the Floppers' own picks, in turns
        int lastFrostPick = -1;
        Movie movie;
        int movieCool;
        bool music;                         // something's playing: dance!
        Penguin dj;
        readonly bool[] loud = new bool[90];
        int loudI, lastBeat, grooveBeat, lastPose = -1000, lastPeek;
        float slowLevel;
        int loudCount, lastLoudTick, lastPlayingTick;
        bool videoFg;                       // the active window is a video: watch it rather than dance
        readonly HashSet<IntPtr> knownWins = new HashSet<IntPtr>();
        readonly Dictionary<uint, string> procNames = new Dictionary<uint, string>();
        readonly object peekJob = new object();
        readonly uint myPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        int lastDinner = -1000000;
        readonly IntPtr[] fishHbm = new IntPtr[2];
        readonly IntPtr[] holeHbm = new IntPtr[3];
        readonly IntPtr[] floatHbm = new IntPtr[5];      // hearts, snowflake, puff, music note
        readonly IntPtr[] fortHbm = new IntPtr[SnowArt.FortStages];
        readonly IntPtr[] pileHbm = new IntPtr[SnowArt.PileStages];
        readonly IntPtr[,] buildHbm = new IntPtr[SnowArt.Builds, SnowArt.BuildStages];
        readonly List<Prop> props = new List<Prop>();
        readonly List<Thing> things = new List<Thing>();
        IntPtr[][] aSnowy, aBaton, aSnug, aSketch, aEasel, aKnit, aAngel, aIce, aTray, aPage; IntPtr[][][] aCatch;
        IntPtr[][] aTree, aLights, aGarland, aBaubles, aStockings, aCookies, aPearls, aMisc, aTopStar, aPresents, aGift;   // Flipmas
        IntPtr[][] aBook, aStand, aStage, aAmp, aRamp, aBoard, aPole, aBasket, aYarn, aBell, aTable3, aStool, aRibbon, aTea, aCard, aTools, aPeace, aFire, aFlagFam, aFlagFro, aDrum,
                    aCabinFam, aCabinFro, aMailFam, aMailFro, aMatFam, aMatFro, aFence, aFlowers, aPine, aLamp, aBank;
        int lastBuild = -1;
        readonly IntPtr[] camHbm = new IntPtr[2];
        int cookTurn, fCookTurn, photoTurn, fPhotoTurn;   // who cooks / takes the photo next, each family
        readonly List<Gig> gigs = new List<Gig>();
        readonly List<Floaty> floaties = new List<Floaty>();
        const int FloatW = 14, FloatH = 13;
        IntPtr bucketHbm;
        List<Penguin> ggPending;            // a team game just ended: cheer once the dust settles
        int ggAt, lastWelcome, lastNightBed = -1000000;
        float iceX; int iceY, iceUntil, rinkNext; bool iceSlipped;
        int cocoaLeft, cocoaNext;                              // Juniper's tray: mugs still on it; her next pot no sooner than this
        int sketchWant = -1, sketchUntil, sketchNext; float sketchX;       // something Doodle saw and wants to draw
        public readonly List<int> sketchbook = new List<int>(); // today's pages, newest first (not kept anywhere)      // Puddle's ice patch, while it lasts
        readonly List<int> activityBag = new List<int>();   // shuffled turns for the automatic activities
        int lastActivity = -1;
        int lastBusy;                       // the last tick a group activity was going on
        int dueSince;                       // when the free time ran out (a group activity is due)
        int lastIdleHuddle = -100000;       // the you've-gone-quiet huddle: not over and over
        // Ziggy is hardly ever standing still, so when one of his moments with Pip comes up, it keeps trying for ~10 s
        int wantCheckPip, wantSneak, wantInspect, wantPiggy, wantLesson;
        const int FreeTime = 2000;          // ~60 s of free time between group activities
        bool scarfOnPip;                    // Waddles has lent Pip her scarf
        int scarfSince = -100000;
        Inspection inspect;
        bool awayLong, idleBedDone;
        Penguin favourite;                  // the one you've petted most this session
        readonly List<Snowball> strays = new List<Snowball>();   // ambush snowballs, outside any fight
        ChartForm chart;
        IntPtr ballHbm;

        // typing / idle / cursor-wave detection
        readonly bool[] keyDown = new bool[256];
        readonly Queue<int> keyTicks = new Queue<int>();
        readonly Queue<int> revTicks = new Queue<int>();
        readonly List<int> curHist = new List<int>();
        int lastCurX, curSign, lastRevX, lastRevY, swayUntil;

        static int LastOf(Queue<int> q) { int last = 0; foreach (var v in q) last = v; return last; }
        float swayCenter, swayAmp = 40;
        uint idleMs;

        public PenguinApp(int count)
        {
            target = count;
            frostOn = LoadFrostOn();
            homesOn = LoadHomesOn();
            feud = savedFeud = LoadFeud();
            romance = savedRomance = LoadInt("Romance", 0);
            dates = savedDates = LoadInt("Dates", 0);
            Bitmap[,] frames = null;
            for (int o = 0; o < Art.BaseOutfits; o++)
            {
                var set = Art.RenderAll(o);
                for (int d = 0; d < 2; d++)
                    for (int f = 0; f < Art.Frames; f++)
                        hbm[o, d, f] = Art.ToHBitmap(set[d, f]);
                if (o == Art.NoOutfit) frames = set;
                else foreach (var b in set) b.Dispose();
            }
            for (int s = 0; s < SnowArt.Stages; s++)
                using (var b = SnowArt.Render(s)) snowHbm[s] = Art.ToHBitmap(b);
            using (var b = SnowArt.RenderBall()) ballHbm = Art.ToHBitmap(b);
            for (int i = 0; i < 2; i++)
                using (var b = SnowArt.RenderFish(i == 1)) fishHbm[i] = Art.ToHBitmap(b);
            for (int i = 0; i < holeHbm.Length; i++)
                using (var b = SnowArt.RenderHole(i)) holeHbm[i] = Art.ToHBitmap(b);
            for (int i = 0; i < floatHbm.Length; i++)
                using (var b = i == 2 ? SnowArt.RenderFlake(FloatW, FloatH) : i == 3 ? SnowArt.RenderPuff(FloatW, FloatH) : i == 4 ? SnowArt.RenderNote(FloatW, FloatH)
                             : SnowArt.RenderHeart(FloatW, FloatH, i == 0 ? Color.FromArgb(240, 60, 90) : Color.FromArgb(255, 135, 170)))
                    floatHbm[i] = Art.ToHBitmap(b);
            using (var b = SnowArt.RenderBucket()) bucketHbm = Art.ToHBitmap(b);
            for (int i = 0; i < SnowArt.FortStages; i++)
                using (var b = SnowArt.RenderFort(i)) fortHbm[i] = Art.ToHBitmap(b);
            aBook = MakeArt(PropArt.BookW, PropArt.BookH, 2, PropArt.Book, true);
            aStand = MakeArt(PropArt.StandW, PropArt.StandH, 1, PropArt.Stand, false);
            aStage = MakeArt(PropArt.StageW, PropArt.StageH, 2, PropArt.Stage, false);
            aAmp = MakeArt(PropArt.AmpW, PropArt.AmpH, 2, PropArt.Amp, false);
            aRamp = MakeArt(PropArt.RampW, PropArt.RampH, 1, PropArt.Ramp, true);
            aBoard = MakeArt(PropArt.BoardW, PropArt.BoardH, 10, PropArt.Board, false);
            aPole = MakeArt(PropArt.PoleW, PropArt.PoleH, 5, PropArt.Pole, true);
            aBasket = MakeArt(PropArt.BasketW, PropArt.BasketH, 1, PropArt.Basket, false);
            aKnit = MakeArt(PropArt.KnitW, PropArt.KnitH, 1, PropArt.KnitScarf, true);
            aAngel = MakeArt(PropArt.AngelW, PropArt.AngelH, 2, PropArt.SnowAngel, false);
            aIce = MakeArt(PropArt.IceW, PropArt.IceH, 1, PropArt.IcePatch, false);
            aTray = MakeArt(PropArt.TrayW, PropArt.TrayH, 5, PropArt.CocoaTray, false);
            aPage = MakeArt(PropArt.PageW, PropArt.PageH, PropArt.Sketches, PropArt.SketchPage, false);
            aTree = MakeArt(PropArt.TreeW, PropArt.TreeH, PropArt.TreeTilts.Length, PropArt.Big(PropArt.Tree), false);
            aLights = MakeArt(PropArt.DecoW, PropArt.DecoH, 4, PropArt.Big(PropArt.TreeLights), false);
            aGarland = MakeArt(PropArt.DecoW, PropArt.DecoH, 1, PropArt.Big(PropArt.FishGarland), false);
            aBaubles = MakeArt(PropArt.DecoW, PropArt.DecoH, 9, PropArt.Big(PropArt.Baubles), false);
            aStockings = MakeArt(PropArt.DecoW, PropArt.DecoH, 13, PropArt.Big(PropArt.Stockings), false);
            aCookies = MakeArt(PropArt.DecoW, PropArt.DecoH, 5, PropArt.Big(PropArt.Cookies), false);
            aPearls = MakeArt(PropArt.DecoW, PropArt.DecoH, 1, PropArt.Big(PropArt.PearlString), false);
            aMisc = MakeArt(PropArt.DecoW, PropArt.DecoH, 16, PropArt.Big(PropArt.TreeMisc), false);
            aTopStar = MakeArt(PropArt.TopStarW, PropArt.TopStarH, 3, PropArt.Big(PropArt.TopStar), false);
            aPresents = MakeArt(PropArt.PresentsW, PropArt.PresentsH, 13, PropArt.Presents, false);
            aGift = MakeArt(PropArt.GiftW, PropArt.GiftH, PropArt.GiftItems + 12, PropArt.Gift, false);
            aYarn = MakeArt(PropArt.YarnW, PropArt.YarnH, 8, PropArt.Yarn, false);
            aBell = MakeArt(PropArt.BellW, PropArt.BellH, 1, PropArt.Bell, false);
            aTable3 = MakeArt(PropArt.Table3W, PropArt.Table3H, 4, PropArt.Table3, false);
            aStool = MakeArt(PropArt.StoolW, PropArt.StoolH, 1, PropArt.Stool, false);
            aRibbon = MakeArt(PropArt.RibbonW, PropArt.RibbonH, 2, PropArt.Ribbon, true);
            aTea = MakeArt(PropArt.TeaW, PropArt.TeaH, 1, PropArt.Tea, false);
            aCard = MakeArt(PropArt.CardW, PropArt.CardH, 2, PropArt.Card, false);
            aSnowy = new IntPtr[PropArt.SnowyStyles][];
            for (int st = 0; st < PropArt.SnowyStyles; st++)
            {
                aSnowy[st] = new IntPtr[4];
                for (int k = 0; k < 4; k++) { int a1 = st, a2 = k; using (var b = PropArt.Make(PropArt.SnowyW, PropArt.SnowyH, delegate (Graphics g) { PropArt.Snowy(g, a1, a2); })) aSnowy[st][k] = Art.ToHBitmap(b); }
            }
            aCatch = new IntPtr[3][][];
            for (int k = 0; k < 3; k++) { int sz = k; aCatch[k] = MakeArt(PropArt.CatchW[k], PropArt.CatchH[k], 1, delegate (Graphics g, int f) { PropArt.Catch(g, sz); }, true); }
            aBaton = new[] { new[] { fishHbm[1] }, new[] { fishHbm[0] } };
            aSketch = MakeArt(PropArt.SketchW, PropArt.SketchH, 2, PropArt.Sketch, true);
            aEasel = MakeArt(PropArt.CanvasW, PropArt.CanvasH, PropArt.CanvasSubjects * 5, PropArt.Easel, false);
            aSnug = MakeArt(SnugW, PropArt.QuiltH, 1, delegate (Graphics g, int f) { PropArt.Blanket(g, SnugW); }, false);
            aTools = MakeArt(PropArt.ToolW, PropArt.ToolH, 1, PropArt.Tools, true);
            aPeace = MakeArt(PropArt.PeaceW, PropArt.PeaceH, 2, PropArt.Peace, true);
            aFire = MakeArt(PropArt.FireW, PropArt.FireH, 3, PropArt.Fire, true);
            aFlagFam = MakeArt(PropArt.FlagW, PropArt.FlagH, 2, delegate (Graphics g, int f) { PropArt.Flag(g, f, false); }, true);
            aFlagFro = MakeArt(PropArt.FlagW, PropArt.FlagH, 2, delegate (Graphics g, int f) { PropArt.Flag(g, f, true); }, true);
            aDrum = MakeArt(PropArt.DrumW, PropArt.DrumH, 2, PropArt.Drum, true);
            aCabinFam = MakeArt(PropArt.CabinW, PropArt.CabinH, 2, delegate (Graphics g, int f) { PropArt.Cabin(g, f, false); }, true);
            aCabinFro = MakeArt(PropArt.CabinW, PropArt.CabinH, 2, delegate (Graphics g, int f) { PropArt.Cabin(g, f, true); }, true);
            aMailFam = MakeArt(PropArt.MailW, PropArt.MailH, 1, delegate (Graphics g, int f) { PropArt.Mailbox(g, f, false); }, true);
            aMailFro = MakeArt(PropArt.MailW, PropArt.MailH, 1, delegate (Graphics g, int f) { PropArt.Mailbox(g, f, true); }, true);
            aMatFam = MakeArt(PropArt.MatW, PropArt.MatH, 1, delegate (Graphics g, int f) { PropArt.Mat(g, f, false); }, true);
            aMatFro = MakeArt(PropArt.MatW, PropArt.MatH, 1, delegate (Graphics g, int f) { PropArt.Mat(g, f, true); }, true);
            aFence = MakeArt(PropArt.FenceW, PropArt.FenceH, 1, PropArt.Fence, true);
            aFlowers = MakeArt(PropArt.FlowerW, PropArt.FlowerH, 2, PropArt.Flowers, true);
            aPine = MakeArt(PropArt.PineW, PropArt.PineH, 1, PropArt.Pine, true);
            aLamp = MakeArt(PropArt.LampW, PropArt.LampH, 2, PropArt.Lamp, true);
            aBank = MakeArt(PropArt.LawnW, PropArt.BankH, 1, PropArt.Bank, true);
            for (int k = 0; k < SnowArt.Builds; k++)
                for (int i = 0; i < SnowArt.BuildStages; i++)
                    using (var b = SnowArt.RenderBuild(k, i)) buildHbm[k, i] = Art.ToHBitmap(b);
            for (int i = 0; i < SnowArt.PileStages; i++)
                using (var b = SnowArt.RenderPile(i)) pileHbm[i] = Art.ToHBitmap(b);
            for (int i = 0; i < 2; i++)
                using (var b = SnowArt.RenderCamera(i == 1)) camHbm[i] = Art.ToHBitmap(b);
            for (int i = 0; i < BubbleArt.Count; i++)
                using (var b = BubbleArt.Render(i)) bubbleHbm[i] = Art.ToHBitmap(b);
            screenDC = Native.GetDC(IntPtr.Zero);
            memDC = Native.CreateCompatibleDC(screenDC);

            enumCb = EnumCallback;
            UpdateScreens();
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate { UpdateScreens(); };

            hotkey = new HotkeyWindow();
            hotkey.Pressed += delegate { Shoo(); };
            hotkeyOk = Native.RegisterHotKey(hotkey.Handle, 1, 0x1 /*ALT*/ | 0x2 /*CTRL*/ | 0x4000 /*NOREPEAT*/, (uint)Keys.P);

            tray = new NotifyIcon();
            using (var icon = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(icon))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(frames[0, Art.Stand], new Rectangle(-6, -18, 44, 52));
                }
                tray.Icon = Icon.FromHandle(icon.GetHicon());
            }
            tray.Text = "Desktop Penguins";
            menu = new ContextMenuStrip();
            var bookItem = new ToolStripMenuItem("Penguin book…", null, delegate { OpenBook(null, 0); });
            bookItem.Font = new Font(bookItem.Font, FontStyle.Bold);
            menu.Items.Add(bookItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Add a penguin", null, delegate { target = Math.Min(target + 1, 60); });
            menu.Items.Add("Remove a penguin", null, delegate { target = Math.Max(target - 1, MinPenguins); });
            homesItem = new ToolStripMenuItem("Homes");
            homesItem.Checked = homesOn;
            homesItem.CheckOnClick = true;
            homesItem.CheckedChanged += delegate { homesOn = homesItem.Checked; SaveHomesOn(homesOn); };
            menu.Items.Add(homesItem);
            menu.Items.Add(hotkeyOk ? "Shoo!  (Ctrl+Alt+P)" : "Shoo!", null, delegate { Shoo(); });
            // (the rest lives in the book: these switches are kept for it)
            followItem = new ToolStripMenuItem("Follow the mouse");
            followItem.CheckOnClick = true;
            followItem.CheckedChanged += delegate { follow = followItem.Checked; };
            frostItem = new ToolStripMenuItem("The Floppers (neighbours)");
            frostItem.Checked = frostOn;
            frostItem.CheckOnClick = true;
            frostItem.CheckedChanged += delegate { frostOn = frostItem.Checked; SaveFrostOn(frostOn); };
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { OpenBook(null, 0); };
            tray.Visible = true;

            timer = new Timer();
            timer.Interval = 30;
            timer.Tick += OnTick;
            timer.Start();
        }

        // ---------------------------------------------------------------- the penguin book
        // Right-click a penguin (or double-click the tray icon): who's who, a button for everything, and the schedule.
        PenguinBook book;
        ToolStripMenuItem frostItem, followItem, homesItem;

        void ShowChart()
        {
            if (chart == null || chart.IsDisposed) chart = new ChartForm(CoreNames);
            chart.Show(); chart.Activate();
        }

        void OpenBook(Penguin p, int page)
        {
            if (book == null || book.IsDisposed) book = new PenguinBook(this);
            book.ShowPage(page, p != null ? p.Name : null);
            if (!book.Visible) book.Show();
            if (book.WindowState == FormWindowState.Minimized) book.WindowState = FormWindowState.Normal;
            book.Activate();
        }

        static readonly string[] StateNames = {
            "falling", "walking", "looking around", "flying", "waving", "asleep", "belly-sliding", "dancing",
            "being held", "flying through the air", "curious about your cursor", "saying hi", "riding piggyback", "climbing", "away",
            "on the way somewhere", "building a snowman", "admiring the snowman", "getting ready", "pulling the rope", "watching", "yawning", "swaying",
            "flat on their face", "seeing stars", "being petted", "following the leader", "in a snowball fight", "hopping up", "partying", "flying over", "helping someone up", "hugging", "high-fiving", "walking with a friend", "napping beside a friend", "running to catch someone",
            "racing", "cheering", "in a staring contest", "blinking", "sulking", "lobbing a snowball", "shaking it off", "shaking hands", "standing guard", "jealous",
            "teasing", "making up", "saying good game", "huddling up", "in the family photo", "tucked in bed", "tucking someone in", "guarding the beds", "eating dinner", "cooking dinner", "grooving to the music", "watching the video", "peeking at a window", "striking a pose",
            "fixing goggles", "fixing hard hat", "sleepwalking", "listening to music", "just standing about",
            "napping on a pillow", "grumpy", "lending a scarf", "doing the rounds", "repairing something", "showing off", "clapping", "busy",
            "standing to attention", "inspecting the troops", "checking on Pip", "sneaking up", "startled!", "waiting", "ice fishing", "watching the fishing",
            "at a get-together", "at a family show",
            "warming up", "making a snow angel", "following her nose", "sharing a fish", "pinching a fish", "polishing an ice rink", "charting a course", "having cocoa", "sketching" };
        static readonly string[] MeetNames = { "leaders' stand-off", "slide race", "snack stand-off", "art critique", "tea for two",
            "meet-cute", "secret date", "balcony scene", "truce picnic", "snowman judging",
            "ramp-building", "fish delivery", "race", "toolbox nap", "salute lesson", "scarf fitting", "push-up contest", "snack heist", "sketching session", "easel" };

        string Doing(Penguin p)
        {
            var m = p.Job as Meeting;
            if (p.State == MEET && m != null) return "at the " + MeetNames[m.Kind];
            var gz = p.Job as Gig;
            if (p.State == GIG && gz != null) return gz.Host == p ? "hosting the " + GigNames[gz.Kind - GigFirst] : "at " + gz.Host.Name + "'s " + GigNames[gz.Kind - GigFirst];
            string s = p.State >= 0 && p.State < StateNames.Length ? StateNames[p.State] : "busy";
            if (p.Rider != null) s += ", " + p.Rider.Name + " on top";
            return s;
        }

        // A rough fingerprint of what everyone's doing: did a button actually start something?
        string Snapshot()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var p in penguins)
                sb.Append(p.Name).Append(p.State).Append(',').Append(p.Job == null ? 0 : p.Job.GetHashCode()).Append(',').Append(p.Rider != null).Append(p.HopOnto != null).Append(';');
            sb.Append(snow == null ? 0 : snow.GetHashCode()).Append(tug != null).Append(parade != null).Append(fight != null).Append(towers.Count)
              .Append(party != null).Append(hug != null).Append(TwinOn()).Append(huddle != null).Append(photo != null).Append(bedtime != null).Append(dinner != null)
              .Append(meetings.Count).Append(inspect != null).Append(race != null).Append(scarfOnPip).Append(strays.Count).Append(gigs.Count);
            return sb.ToString();
        }

        class BufferedPanel : Panel
        {
            public BufferedPanel() { DoubleBuffered = true; ResizeRedraw = true; }
        }

        class PenguinBook : Form
        {
            readonly PenguinApp app;
            static readonly Color Bg = Color.FromArgb(28, 32, 44), Card = Color.FromArgb(36, 41, 56), CardHi = Color.FromArgb(52, 59, 80),
                                  Line = Color.FromArgb(62, 70, 92), Gold = Color.FromArgb(255, 214, 70), Pink = Color.FromArgb(255, 140, 170),
                                  Red = Color.FromArgb(255, 120, 90), Amber = Color.FromArgb(255, 176, 90), Dim = Color.FromArgb(150, 160, 180),
                                  Ice = Color.FromArgb(140, 200, 255), Warm = Color.FromArgb(255, 200, 140), Green = Color.FromArgb(130, 224, 150),
                                  Ink = Color.FromArgb(232, 236, 244);
            readonly Font tabF = new Font("Segoe UI", 11f, FontStyle.Bold), bigF = new Font("Segoe UI", 17f, FontStyle.Bold),
                          headF = new Font("Segoe UI", 10.5f, FontStyle.Bold), bodyF = new Font("Segoe UI", 9.5f),
                          boldF = new Font("Segoe UI", 9.5f, FontStyle.Bold), smallF = new Font("Segoe UI", 8.5f),
                          smallB = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            static readonly string[] TabNames = { "Penguins", "Actions", "Activities" };
            readonly Rectangle[] tabRects = new Rectangle[3];
            readonly Control[] pages = new Control[3];
            int page;
            readonly Timer refresh = new Timer();
            readonly ToolTip tips = new ToolTip();

            // page 1: who's who
            readonly ListBox list = new ListBox();
            readonly BufferedPanel card = new BufferedPanel();
            readonly List<string> rowKeys = new List<string>();
            readonly Dictionary<int, Bitmap> faces = new Dictionary<int, Bitmap>();
            string sel;

            // page 2: buttons
            readonly FlowLayoutPanel acts = new FlowLayoutPanel();
            readonly Label status = new Label();
            readonly List<KeyValuePair<Button, Func<string>>> liveText = new List<KeyValuePair<Button, Func<string>>>();

            // page 3: the schedule
            readonly BufferedPanel sumBar = new BufferedPanel(), sched = new BufferedPanel();
            readonly Panel schedScroll = new Panel();
            class Row { public string Name, Who, When, Chance, Cool; public Func<string> Now; public bool Head; public int H; }
            readonly List<Row> rows = new List<Row>();
            static readonly int[] ColX = { 10, 150, 272, 516, 624, 694 }, ColW = { 134, 116, 236, 100, 64, 62 };

            public PenguinBook(PenguinApp owner)
            {
                app = owner;
                Text = "Penguin book";
                FormBorderStyle = FormBorderStyle.FixedSingle;
                MaximizeBox = false;
                StartPosition = FormStartPosition.CenterScreen;
                ClientSize = new Size(820, 580);
                BackColor = Bg;
                ForeColor = Ink;
                Font = bodyF;
                DoubleBuffered = true;
                TopMost = true;
                KeyPreview = true;
                for (int i = 0; i < 3; i++) tabRects[i] = new Rectangle(14 + i * 132, 8, 124, 32);

                BuildPenguins();
                BuildActions();
                BuildActivities();
                for (int i = 0; i < 3; i++) { pages[i].Bounds = new Rectangle(0, 48, 820, 532); Controls.Add(pages[i]); }
                ShowPage(0, null);

                refresh.Interval = 500;
                refresh.Tick += delegate { Live(); };
                refresh.Start();
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
                else if (e.Control && e.KeyCode == Keys.Tab) ShowPage((page + (e.Shift ? 2 : 1)) % 3, null);
                else if (e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D3 && e.Alt) ShowPage(e.KeyCode - Keys.D1, null);
                base.OnKeyDown(e);
            }

            protected override void OnFormClosed(FormClosedEventArgs e)
            {
                refresh.Stop(); refresh.Dispose(); tips.Dispose();
                foreach (var b in faces.Values) b.Dispose();
                faces.Clear();
                tabF.Dispose(); bigF.Dispose(); headF.Dispose(); bodyF.Dispose(); boldF.Dispose(); smallF.Dispose(); smallB.Dispose();
                base.OnFormClosed(e);
            }

            public void ShowPage(int n, string who)
            {
                page = n;
                for (int i = 0; i < 3; i++) pages[i].Visible = i == n;
                if (who != null) sel = who;
                Live();
                Invalidate(new Rectangle(0, 0, ClientSize.Width, 48));
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                for (int i = 0; i < 3; i++) if (tabRects[i].Contains(e.Location)) ShowPage(i, null);
                base.OnMouseDown(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                for (int i = 0; i < 3; i++)
                {
                    var r = tabRects[i];
                    if (i == page)
                        using (var b = new SolidBrush(Card)) g.FillRectangle(b, r);
                    TextRenderer.DrawText(g, (i + 1) + "  " + TabNames[i], tabF, r, i == page ? Gold : Dim,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    if (i == page)
                        using (var b = new SolidBrush(Gold)) g.FillRectangle(b, r.X + 10, r.Bottom - 3, r.Width - 20, 3);
                }
                string hint = "right-click a penguin to open its page  ·  Esc closes";
                TextRenderer.DrawText(g, hint, smallF, new Rectangle(420, 8, 388, 32), Dim, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                using (var p = new Pen(Line)) g.DrawLine(p, 0, 47, ClientSize.Width, 47);
            }

            void Live()
            {
                if (IsDisposed) return;
                if (page == 0) { SyncList(); card.Invalidate(); }
                else if (page == 1)
                {
                    foreach (var kv in liveText) { string t = kv.Value(); if (kv.Key.Text != t) kv.Key.Text = t; }
                    if (app.forceSeq != shownSeq) { shownSeq = app.forceSeq; Say(app.forceMsg, app.forceOk ? Green : Amber); }
                    else if (app.forceTry != null) Say("Getting everyone ready for: " + app.forceName + "...", Ink);
                }
                else { sumBar.Invalidate(); sched.Invalidate(); }
            }

            static string Secs(int t)
            {
                int s = Math.Max(0, t) * 30 / 1000;
                if (s < 90) return s + " s";
                if (s < 5400) return (s / 60) + " min";
                return (s / 3600) + " h " + (s / 60 % 60) + " min";
            }

            // ============================================================ page 1: penguins

            static readonly Dictionary<string, string[]> Info = new Dictionary<string, string[]> {
                // he/she, role, what they're like, things they do
                { "Pebble", new[] { "he", "the sleepy one",
                    "Naps whenever he can and ambles about slowly. Pet him for long enough and he dozes off right there. He and Mochi next door are rivals over snacks... though they usually end up napping side by side.",
                    "Fetches his pillow for a proper nap|Ice fishing (and nodding off over the rod)|Snack stand-offs with Mochi|Hosts storytime (and nods off last)|Cooks dinner (and dozes off at the stove)" } },
                { "Waddles", new[] { "she", "the gentle mom figure",
                    "Friendly to everyone: waves a lot, notices you first and loves being petted. She keeps an eye on the whole family, and she secretly gets on very well with Juniper next door.",
                    "Does the rounds, saying hi to everyone|Lends Pip her scarf when he's cold|Tea with Juniper (it calms the feud)|Ice fishing, twice as keen as most|Plays along with Pip's parades|Leads the sing-along|Cooks the family dinner" } },
                { "Wobble", new[] { "he", "the clumsy fixer",
                    "Trips over nothing and fumbles his climbs, hence the hard hat. He's handy, though, and always fixing something. He's Puddle's biggest fan, and Doodle's favourite thing to critique.",
                    "Trips and face-plants|Fixes the snowman, and walls he walks into|Applauds Puddle's slides|Slips on Puddle's ice|Builds a birdhouse, a sled or a bench while Doodle critiques|Builds a snow fort (it falls on him)|Takes the family photo (eventually)" } },
                { "Puddle", new[] { "she", "the slider",
                    "Belly-slides everywhere, as fast as she can, and always has to show off afterwards. Her goggles slip down for the big slides. She has a flirty racing rivalry with Bolt.",
                    "Belly-slides, then strikes a pose|Pulls her goggles down for a slide|Polishes a little ice rink and skates on it|Slide races with Bolt|Runs the slide train" } },
                { "Ziggy", new[] { "he", "the cool dad figure · leader",
                    "Hyper and in charge. He dances, hops, flies and hurries everywhere, and he's too busy for long pets. He leads every family game, keeps watch over Pip, and has a real feud with Captain Bubbles next door.",
                    "Leads snowmen, parades and tug of war|Inspects the troops|Checks on Pip, guards him while he sleeps|Piggyback rides and slide lessons for Pip|Stand-offs with Captain Bubbles|Pinches Mochi's fish if he's close|Plays a guitar concert|Cooks dinner at top speed" } },
                { "Pip", new[] { "he", "the little brother",
                    "Small and quick, with little steps. He tags along after the big ones and copies whatever they do. He's the Romeo of the story, sweet on Pearl from the family next door.",
                    "Copies the big ones' habits, Bolt's warm-up too (and runs out of puff)|Sneaks up on Ziggy|Rides piggyback on Ziggy|Tries to lead his own parade|Secret dates with Pearl, and the balcony scene|Plays copycat with the family" } },
                { "Bubbles", new[] { "he", "the captain · leader",
                    "The Floppers' captain: a brisk march, a love of climbing up high to keep watch, and no time at all for cuddles. Ziggy is his one true rival, and he won't shake hands while the feud is on.",
                    "Keeps watch from the window tops|Charts a course with spyglass and map (and marches off the wrong way)|Leads the Floppers in the versus games|Stand-offs with Ziggy|Runs drill practice" } },
                { "Juniper", new[] { "she", "the gentle mom figure",
                    "Slow and steady, always knitting, quick to wave and very fond of a cuddle. Over tea with Waddles, she's quietly working on a truce between the families.",
                    "Knits|Makes cocoa for whoever's near (Mochi has seconds)|Tea with Waddles (it calms the feud)|Waves at everyone|Hosts a knitting circle|Cooks the Floppers' dinner" } },
                { "Bolt", new[] { "he", "the sporty show-off",
                    "Fast and always warming up, with plenty of slides and hops. He can't resist challenging Puddle to a race.",
                    "Warms up: lunges, star jumps, a flex, then a sprint|Slide races with Puddle|Push-up contests with Bubbles|Marches behind the captain|Gives Pearl a turbo piggyback|Leads a workout|Cooks dinner at top speed" } },
                { "Doodle", new[] { "she", "the artist",
                    "Watches everything and sketches it. She's a bit aloof, and gives a sharp \"hmph\" if you pet her for too long. She critiques Wobble's work harshly and is secretly a fan.",
                    "Sketches whatever funny thing just happened, then shows you|Judges every new snowman|Art critiques with Wobble|Paints the family portrait|Takes the Floppers' photo" } },
                { "Mochi", new[] { "she", "the foodie",
                    "Snacks, naps, and is never in a hurry. She's Pebble's rival over food, and the two usually make peace with a nap.",
                    "Follows her nose and digs for snacks, shares the fish (unless Ziggy pinches it), then naps|Snack stand-offs with Pebble|The snack heist on Juniper|Holds a taste test|Cooks dinner (tastes it first)" } },
                { "Pearl", new[] { "she", "the little sister",
                    "The youngest Flopper: small and bouncy, tagging along after her family. She's the Juliet of the story, and she likes to wait on a window top for Pip to fly up.",
                    "Makes snow angels (a friend may flop down and make a messy one), then curtsies to you|Twirls as she skips along|Waits on window-top balconies|Secret dates with Pip|Salute lessons from Bubbles|Plays hide and seek" } },
            };

            static string Wears(int acc)
            {
                switch (acc)
                {
                    case Art.Nightcap: return "a nightcap";
                    case Art.Scarf: return "a scarf";
                    case Art.HardHat: return "a hard hat";
                    case Art.Goggles: return "swim goggles";
                    case Art.Headphones: return "headphones";
                    case Art.Propeller: return "a propeller cap";
                    case Art.SailorCap: return "a sailor cap";
                    case Art.Shawl: return "a knitted shawl";
                    case Art.Sweatband: return "a sweatband";
                    case Art.Beret: return "a beret";
                    case Art.Bow: return "a bow";
                    case Art.EggShell: return "a knitted bonnet and pearls";
                }
                return "nothing special";
            }

            string Clan(Penguin p) { return IsCore(p) ? "The Waddlers" : IsFrost(p) ? "The Floppers" : "Visitor"; }

            Bitmap Face(int acc)
            {
                Bitmap b;
                if (!faces.TryGetValue(acc, out b)) { b = Art.Render(Art.Stand, acc); faces[acc] = b; }
                return b;
            }

            List<Penguin> Ordered()
            {
                var l = new List<Penguin>();
                foreach (var n in CoreNames) { var p = app.Core(n); if (p != null) l.Add(p); }
                foreach (var n in FrostNames) { var p = app.Core(n); if (p != null) l.Add(p); }
                foreach (var p in app.penguins) if (!l.Contains(p)) l.Add(p);
                return l;
            }

            void BuildPenguins()
            {
                var pg = new Panel { BackColor = Bg };
                list.Bounds = new Rectangle(12, 10, 214, 512);
                list.BorderStyle = BorderStyle.None;
                list.BackColor = Card;
                list.ForeColor = Ink;
                list.DrawMode = DrawMode.OwnerDrawFixed;
                list.ItemHeight = 42;
                list.IntegralHeight = false;
                list.DrawItem += DrawRow;
                list.SelectedIndexChanged += delegate
                {
                    if (list.SelectedIndex >= 0) { sel = (string)list.Items[list.SelectedIndex]; card.Invalidate(); }
                };
                card.Bounds = new Rectangle(236, 10, 572, 512);
                card.BackColor = Card;
                card.Paint += PaintCard;
                pg.Controls.Add(list);
                pg.Controls.Add(card);
                pages[0] = pg;
            }

            string RowKey(Penguin p) { return p.Name + "|" + Doing(p); }
            string Doing(Penguin p) { return app.Doing(p); }

            void SyncList()
            {
                var l = Ordered();
                bool same = l.Count == list.Items.Count;
                for (int i = 0; same && i < l.Count; i++) same = (string)list.Items[i] == l[i].Name;
                if (!same)
                {
                    list.BeginUpdate();
                    list.Items.Clear();
                    rowKeys.Clear();
                    foreach (var p in l) { list.Items.Add(p.Name); rowKeys.Add(RowKey(p)); }
                    list.EndUpdate();
                }
                if (sel == null || !list.Items.Contains(sel)) sel = l.Count > 0 ? l[0].Name : null;
                int want = sel != null ? list.Items.IndexOf(sel) : -1;
                if (list.SelectedIndex != want) list.SelectedIndex = want;
                for (int i = 0; i < l.Count && i < rowKeys.Count; i++)
                {   // only redraw the rows whose doings changed (no flicker)
                    string k = RowKey(l[i]);
                    if (k != rowKeys[i]) { rowKeys[i] = k; list.Invalidate(list.GetItemRectangle(i)); }
                }
            }

            void DrawRow(object sender, DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                var g = e.Graphics;
                var r = e.Bounds;
                bool on = (e.State & DrawItemState.Selected) != 0;
                using (var b = new SolidBrush(on ? CardHi : Card)) g.FillRectangle(b, r);
                if (on) using (var b = new SolidBrush(Gold)) g.FillRectangle(b, r.X, r.Y + 4, 3, r.Height - 8);
                var p = app.Core((string)list.Items[e.Index]);
                if (p == null) return;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(Face(p.Me.Accessory), new Rectangle(r.X + 6, r.Y + 1, 34, 40));
                Color c = IsCore(p) ? Warm : IsFrost(p) ? Ice : Ink;
                TextRenderer.DrawText(g, (p.Me.Leader ? "★ " : "") + p.Name, boldF, new Point(r.X + 44, r.Y + 4), c, TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, Doing(p), smallF, new Rectangle(r.X + 44, r.Y + 21, r.Width - 48, 19), Dim, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            int Para(Graphics g, string t, Font f, Color c, int x, int y, int w)
            {
                var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
                var sz = TextRenderer.MeasureText(g, t, f, new Size(w, 2000), flags);
                TextRenderer.DrawText(g, t, f, new Rectangle(x, y, w, sz.Height), c, flags);
                return y + sz.Height;
            }

            void PaintCard(object sender, PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var p = sel != null ? app.Core(sel) : null;
                if (p == null) { TextRenderer.DrawText(g, "Nobody here yet.", headF, new Point(20, 20), Dim, TextFormatFlags.NoPrefix); return; }
                string[] info;
                Info.TryGetValue(p.Name, out info);
                var me = p.Me;

                // portrait
                using (var b = new SolidBrush(Color.FromArgb(44, 50, 68))) g.FillEllipse(b, 14, 16, 112, 112);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(Face(me.Accessory), new Rectangle(17, 6, 106, 126));

                // name, family, who they are
                int x = 140, y = 14;
                Color fc = IsCore(p) ? Warm : IsFrost(p) ? Ice : Ink;
                TextRenderer.DrawText(g, (me.Leader ? "★ " : "") + p.Name, bigF, new Point(x - 4, y), fc, TextFormatFlags.NoPrefix);
                y += 36;
                string who = Clan(p) + (info != null ? "  ·  " + info[0] : "");
                TextRenderer.DrawText(g, who, boldF, new Point(x, y), Ink, TextFormatFlags.NoPrefix); y += 20;
                if (info != null) { y = Para(g, char.ToUpper(info[1][0]) + info[1].Substring(1), bodyF, Ink, x, y, 244) + 2; }
                if (info == null || info[1].IndexOf(me.Trait) < 0) y = Para(g, "Personality: " + me.Trait, bodyF, Ink, x, y, 244) + 2;
                string look = "Wears " + Wears(me.Accessory) + (IsFrost(p) ? ", with the Floppers' snowflake pin" : "");
                y = Para(g, look, bodyF, Ink, x, y, 244) + 3;
                string now = "Now: " + Doing(p);
                if (app.favourite == p) now += "  ·  your favourite ♥";
                y = Para(g, now, bodyF, Green, x, y, 244) + 2;
                if (p.PetTotal > 0) TextRenderer.DrawText(g, "Petted for " + Secs(p.PetTotal) + " today", smallF, new Point(x, y), Dim, TextFormatFlags.NoPrefix);

                // tendencies, as little bars
                string[] wl = { "look", "wave", "sleep", "slide", "dance", "hop", "fly" };
                int bx = 398, by = 14;
                TextRenderer.DrawText(g, "Tends to...", smallB, new Point(bx, by), Dim, TextFormatFlags.NoPrefix); by += 18;
                for (int i = 0; i < 7; i++)
                {
                    TextRenderer.DrawText(g, wl[i], smallF, new Point(bx, by), Dim, TextFormatFlags.NoPrefix);
                    int len = (int)(Math.Min(52, me.Weights[i]) / 52f * 106) + 2;
                    using (var b = new SolidBrush(Color.FromArgb(56, 64, 86))) g.FillRectangle(b, bx + 50, by + 5, 108, 8);
                    using (var b = new SolidBrush(IsFrost(p) ? Ice : Warm)) g.FillRectangle(b, bx + 50, by + 5, len, 8);
                    by += 16;
                }
                float spd = me.SpeedMin + me.SpeedRange / 2;
                TextRenderer.DrawText(g, "speed", smallF, new Point(bx, by), Dim, TextFormatFlags.NoPrefix);
                using (var b = new SolidBrush(Color.FromArgb(56, 64, 86))) g.FillRectangle(b, bx + 50, by + 5, 108, 8);
                using (var b = new SolidBrush(Green)) g.FillRectangle(b, bx + 50, by + 5, (int)(Math.Min(2.5f, spd) / 2.5f * 106) + 2, 8);

                // about
                y = Math.Max(y + 20, 164);
                using (var pen = new Pen(Line)) g.DrawLine(pen, 16, y - 6, card.Width - 16, y - 6);
                string about = info != null ? info[2] : "A visiting penguin: ordinary habits, no family ties. Turn up the count in the Actions page to have more of them.";
                y = Para(g, about, bodyF, Ink, 16, y + 2, card.Width - 32) + 12;

                // relationships
                TextRenderer.DrawText(g, "Friends & rivals", headF, new Point(16, y), Gold, TextFormatFlags.NoPrefix); y += 24;
                int lx = 16;
                foreach (var f in Family.FriendsOf(p.Name))
                {
                    string lab = Family.Label(p.Name, f);
                    lx = Chip(g, "♥ " + f + (lab != null ? " (" + lab + ")" : ""), Pink, lx, y);
                }
                foreach (var r in Family.RivalsOf(p.Name)) lx = Chip(g, ((p.Name == "Ziggy" && r == "Bubbles") || (p.Name == "Bubbles" && r == "Ziggy") ? "true rival: " : "grr ") + r, Red, lx, y);
                foreach (var pr in Family.SoftPairs)
                    if (pr[0] == p.Name || pr[1] == p.Name) lx = Chip(g, "~ soft rival: " + (pr[0] == p.Name ? pr[1] : pr[0]), Amber, lx, y);
                if (p.Name == "Wobble") lx = Chip(g, "☆ big fan of Puddle", Gold, lx, y);
                if (p.Name == "Pip" || p.Name == "Pearl") lx = Chip(g, "♡ " + (p.Name == "Pip" ? "Pearl" : "Pip") + (app.romance > 0 ? " (sweethearts)" : " (not met yet)"), Pink, lx, y);
                if (lx == 16) TextRenderer.DrawText(g, "no one in particular", bodyF, new Point(16, y), Dim, TextFormatFlags.NoPrefix);
                y += 32;

                // habits
                if (info != null)
                {
                    TextRenderer.DrawText(g, "Things " + info[0] + " does", headF, new Point(16, y), Gold, TextFormatFlags.NoPrefix); y += 24;
                    foreach (var h in info[3].Split('|'))
                    {
                        TextRenderer.DrawText(g, "•  " + h, bodyF, new Point(22, y), Ink, TextFormatFlags.NoPrefix);
                        y += 19;
                    }
                }
                if (p.Name == "Doodle" && app.sketchbook.Count > 0)
                {   // today's pages
                    int n = Math.Min(4, app.sketchbook.Count), tw = 76, th = 62, sx = card.Width - 16 - n * (tw + 6) + 6, sy = card.Height - 30 - th;
                    TextRenderer.DrawText(g, "Her sketchbook, today", smallB, new Point(sx, sy - 18), Dim, TextFormatFlags.NoPrefix);
                    for (int i = 0; i < n; i++)
                    {
                        int f = app.sketchbook[i];
                        using (var b = PropArt.Make(PropArt.PageW, PropArt.PageH, delegate (Graphics pg) { PropArt.SketchPage(pg, f); }))
                            g.DrawImage(b, new Rectangle(sx + i * (tw + 6), sy, tw, th));
                    }
                }
                TextRenderer.DrawText(g, "See the Activities page for when these happen.", smallF, new Point(16, card.Height - 22), Dim, TextFormatFlags.NoPrefix);
            }

            int Chip(Graphics g, string t, Color c, int x, int y)
            {
                var sz = TextRenderer.MeasureText(g, t, smallF, Size.Empty, TextFormatFlags.NoPrefix);
                if (x + sz.Width + 14 > card.Width - 12) return x;     // out of room
                using (var path = Round(new Rectangle(x, y, sz.Width + 10, 22), 10))
                {
                    using (var b = new SolidBrush(Color.FromArgb(40, c))) g.FillPath(b, path);
                    using (var pen = new Pen(Color.FromArgb(150, c))) g.DrawPath(pen, path);
                }
                TextRenderer.DrawText(g, t, smallF, new Rectangle(x, y, sz.Width + 10, 22), c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                return x + sz.Width + 16;
            }

            static GraphicsPath Round(Rectangle r, int d)
            {
                var p = new GraphicsPath();
                p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                p.CloseFigure();
                return p;
            }

            // ============================================================ page 2: actions

            void BuildActions()
            {
                var pg = new Panel { BackColor = Bg };
                acts.Bounds = new Rectangle(12, 6, 800, 478);
                acts.AutoScroll = true;
                acts.BackColor = Bg;
                pg.Controls.Add(acts);
                status.Bounds = new Rectangle(12, 490, 796, 32);
                status.BackColor = Card;
                status.ForeColor = Dim;
                status.TextAlign = ContentAlignment.MiddleLeft;
                status.Padding = new Padding(10, 0, 0, 0);
                status.Text = "Click something to make it happen. Hover a button for details.";
                pg.Controls.Add(status);
                pages[0 + 1] = pg;
                tips.InitialDelay = 300;
                tips.AutoPopDelay = 15000;

                Head("Games", "family vs family when the Floppers are on; any button stops whatever's going on and does it now");
                const string notEnough = "Not enough of them could get there in time. Try again?";
                Force("Build a snowman", "Ziggy leads a crew to build a snowman. Afterwards Doodle may come over to judge it.",
                    delegate { if (app.snow != null) app.RemoveSnowman(); }, delegate { return app.Did(app.StartSnowman); }, notEnough);
                Force("Tug of war!", "Two teams on a rope. Click a puller during the game to cheer that side on.", null,
                    delegate { return app.Did(delegate { app.StartTug(true); }); }, notEnough);
                Force("Snowball fight!", "Two sides lob snowballs until one side gives up.", null,
                    delegate { return app.Did(delegate { app.StartFight(true); }); }, notEnough);
                Force("Penguin tower!", "They stack up on each other's heads. With the Floppers, two towers race.", null,
                    delegate { return app.Did(delegate { app.StartTower(true); }); }, notEnough);
                Force("Waddlers' tower", "Just the Waddlers, on their own side: Ziggy near the top, Pip right on top.", null,
                    delegate { return app.StartSoloTower(); }, notEnough);
                Force("Floppers' tower", "Just the Floppers, on their side: Bubbles near the top, Pearl right on top.", null,
                    delegate { bool ok = false; app.FrostSide(delegate { ok = app.StartSoloTower(); }); return ok; }, notEnough, true);
                Force("Giant tower", "Both families in one tower, taking turns from each side. Pip and Pearl end up at the very top.", null,
                    delegate { return app.StartJointTower(); }, notEnough);
                Force("Dance party!", "Everyone dances. With the Floppers, it's a dance-off and the families take turns.", null,
                    delegate { return app.Did(delegate { app.StartParty(true); }); }, notEnough);
                Force("Follow Ziggy!", "Ziggy leads a parade and the Waddlers follow in a line.", null,
                    delegate { return app.Did(app.StartParade); }, notEnough);

                Head("Family time", "the Floppers join in when the feud is below 40, otherwise they do their own on their side");
                Force("Family huddle", "Everyone squeezes together to keep warm. Brrr.", null, delegate { return app.Did(app.StartHuddle); }, notEnough);
                Force("Group hug!", "A big group hug.", null, delegate { return app.Did(app.StartGroupHug); }, notEnough);
                Force("Family photo", "Everyone lines up and poses for a photo. Every other time someone takes it instead of the self-timer: Wobble for the Waddlers (once he's pointing the camera the right way), Doodle for the Floppers.", null, delegate { return app.Did(app.StartPhoto); }, notEnough);
                Force("Family dinner", "Someone cooks fish and everyone sits down to eat. Fish roasted over a campfire. The cook takes turns: Waddles, Pebble (who dozes off at the stove), Ziggy (top speed); next door, Juniper, Mochi (tastes it first), Bolt.", null, delegate { return app.Did(app.StartDinner); }, notEnough);
                Force("Bedtime", "Everyone goes to bed, and the little ones get tucked in. Waddles tucks the Waddlers in under a red blanket with fish on it; the Floppers sleep under Juniper's patchwork quilt. Move the mouse to wake them.", null,
                    delegate { return app.Did(delegate { app.StartBedtime(false); }); }, notEnough);

                Head("Hosted", "one of the Waddlers leads something of their own; the Floppers do their own thing on their side meanwhile");
                Force("Pebble's storytime", "Pebble tells a story. One by one everyone nods off... and then so does he.", null,
                    delegate { return app.StartGig(10); }, Missing("Pebble"));
                Force("Waddles' sing-along", "Everyone sways and sings along with Waddles. Pip sings it very loud.", null,
                    delegate { return app.StartGig(11); }, Missing("Waddles"));
                Force("Wobble's snow fort", "Wobble builds a snow fort and the others bring the snow. It's a great fort, until it falls on him.", null,
                    delegate { return app.StartGig(12); }, Missing("Wobble"));
                Force("Puddle's slide train", "All aboard for one long belly-slide behind Puddle. Wobble, at the back, doesn't quite stop.", null,
                    delegate { return app.StartGig(13); }, Missing("Puddle"));
                Force("Ziggy's concert", "Ziggy plays the guitar and the family dances. There's a solo.", null,
                    delegate { return app.StartGig(14); }, Missing("Ziggy"));
                Force("Pip's copycat", "Pip does a move and everyone copies. Somebody always gets it wrong.", null,
                    delegate { return app.StartGig(15); }, Missing("Pip"));

                Head("Hosted by the Floppers", "on their side of the screen; the Waddlers carry on with whatever they were doing");
                Force("Bubbles' drill practice", "Captain Bubbles drills the troops: salute, quick march, about turn. Someone turns the wrong way; someone dozes off.", null,
                    delegate { return app.StartFrostGig(16); }, Missing("Bubbles"), true);
                Force("Juniper's knitting circle", "Everyone knits with Juniper (well, Doodle sketches and Mochi snacks). Bolt gets in a tangle.", null,
                    delegate { return app.StartFrostGig(17); }, Missing("Juniper"), true);
                Force("Bolt's workout", "Star jumps, squats, stretches, running on the spot. Mochi takes a snack break. Bolt flexes; everyone else flops.", null,
                    delegate { return app.StartFrostGig(18); }, Missing("Bolt"), true);
                Force("Doodle's portrait", "Doodle paints the family's portrait on her easel. Holding still is hard.", null,
                    delegate { return app.StartFrostGig(19); }, Missing("Doodle"), true);
                Force("Mochi's taste test", "One by one they try Mochi's cooking. Everyone has an opinion. Then she finishes the pot and naps.", null,
                    delegate { return app.StartFrostGig(20); }, Missing("Mochi"), true);
                Force("Pearl's hide and seek", "Pearl counts while everyone runs off across their side and builds a snow pile to hide in. She finds them one by one (poof!). Mochi falls asleep in hers.", null,
                    delegate { return app.StartFrostGig(21); }, Missing("Pearl"), true);

                Head("Little moments", "whoever's needed is brought over first");
                Force("Ziggy checks on Pip", "Ziggy walks over to see how Pip is doing.",
                    delegate { app.FetchNear(app.Little(), app.Leader(), 320, 950, 210); }, delegate { return app.TryCheckPip(); }, Missing("Ziggy", "Pip"));
                Force("Troop inspection", "Ziggy lines the Waddlers up and inspects them.",
                    delegate { app.Gather(app.Leader(), 600, 340); }, delegate { return app.TryInspect(); }, Missing("Ziggy"));
                Force("Scarf for Pip", "Waddles lends Pip her scarf.",
                    delegate { app.scarfSince = -100000; app.FetchNear(app.Little(), app.Core("Waddles"), 220, 580); },
                    delegate { return app.Did(app.TryScarf); }, Missing("Waddles", "Pip"), false, delegate { return app.scarfOnPip ? "Pip's already wearing Waddles' scarf." : null; });
                Force("Wobble fixes snowman", "Wobble pats the snowman back into shape.",
                    delegate
                    {
                        var w = app.Core("Wobble"); var sn = app.snow;
                        if (w != null && sn != null && sn.Stage == 4 && !sn.Melting && (!w.OnFloor || Math.Abs(w.X - sn.X) > 700)) app.Fetch(w, sn.X + (w.X < sn.X ? -150 : 150));
                    },
                    delegate { return app.Did(app.TryFixSnowman); },
                    Missing("Wobble"), false, NoSnowman);
                Force("Pip sneaks up", "Pip tiptoes up while Ziggy has his headphones on... boo!",
                    delegate { app.FetchNear(app.Little(), app.Leader(), 250, 430, 60); }, delegate { return app.TrySneak(); }, Missing("Ziggy", "Pip"));
                Force("Waddles' rounds", "Waddles visits everyone nearby to say hi.",
                    delegate { app.Gather(app.Core("Waddles"), 700, 200); }, delegate { return app.Did(app.TryRounds); }, Missing("Waddles"));
                Force("Ice fishing", "Someone chips a hole in the ice and fishes.", null, delegate { return app.Did(app.TryFishing); }, notEnough);
                Force("Piggyback ride", "Pip hops onto Ziggy's back.",
                    delegate { app.FetchNear(app.Little(), app.Leader(), 70, 150); }, delegate { return app.TryPiggyback(); }, Missing("Ziggy", "Pip"));
                Force("Slide lesson", "Ziggy shows Pip how to slide. Pip botches it.",
                    delegate { app.FetchNear(app.Little(), app.Leader(), 70, 140); }, delegate { return app.TrySlideLesson(); }, Missing("Ziggy", "Pip"));
                Force("Pip's own parade", "Pip tries to lead a parade. Only Waddles plays along.", null,
                    delegate { return app.Did(app.TryPipParade); }, Missing("Pip"));
                Force("Sneak snowball", "A rival lobs a snowball out of nowhere.",
                    delegate
                    {
                        foreach (var pr in Family.RivalPairs)
                        {
                            var x = app.Core(pr[0]); var y = app.Core(pr[1]);
                            if (x != null && y != null && app.Rivals(x, y)) { app.FetchNear(y, x, 260, 400, 130); break; }
                        }
                    },
                    delegate { return app.Did(app.TryAmbush); }, delegate { return "No rivals around who aren't on a truce right now."; });
                Force("Ziggy guards Pip", "Pip has a nap and Ziggy stands guard.",
                    delegate { app.FetchNear(app.Leader(), app.Little(), 120, 480); },
                    delegate
                    {
                        var pip = app.Little();
                        if (pip != null && pip.OnFloor && pip.Job == null && pip.State != SLEEP) { pip.State = SLEEP; pip.Timer = 500; pip.Tick = 0; }
                        return app.Did(app.TryGuard);
                    }, Missing("Ziggy", "Pip"));

                Head("Neighbours", "get-togethers in the middle of the screen (needs the Floppers on)");
                for (int k = 0; k < 9; k++)
                {
                    int kind = k;
                    string a = MeetPairs[k][0], b = MeetPairs[k][1];
                    string label = char.ToUpper(MeetNames[k][0]) + MeetNames[k].Substring(1);
                    string tip = kind == Picnic ? "Both families spread a blanket for a picnic. The feud drops a lot."
                               : kind == ArtMeet ? "Wobble builds something small (a birdhouse, a sled or a bench) while Doodle \"critiques\". It falls to bits when he gets flustered. It stays standing for a minute afterwards."
                               : a + " and " + b + ": the " + MeetNames[k] + ".";
                    Force(label, tip,
                        delegate
                        {
                            if (kind > MeetCute && kind <= Picnic && app.romance == 0) app.romance = 1;    // skip ahead: they've met
                            app.ToFloor(app.Core(a));
                            if (kind != Balcony) app.ToFloor(app.Core(b));
                        },
                        delegate { app.TryMeeting(kind); return app.meetings.Exists(m => m.Kind == kind); },
                        delegate { return MeetWhy(kind); }, true,
                        delegate { return kind == Balcony && (app.Core("Pearl") == null || app.Core("Pearl").OnFloor || app.Core("Pearl").Surf == IntPtr.Zero) ? "Pearl has to be standing on top of a window first. Drop her on one." : null; });
                }
                Head("Pairs at home", "two from the same family, on their own side");
                foreach (var row in new[] {
                    new object[] { "Wobble's ramp", "Wobble builds Puddle a ramp. Half the time it gives way. When it holds she flies, sometimes with a flip, and sometimes Wobble has a go himself and gets stuck.", RampDuo },
                    new object[] { "A fish for Pebble", "Waddles brings Pebble a fish. He nods off, and she tucks a blanket round him.", FishDuo },
                    new object[] { "Race you, Ziggy", "Puddle challenges Ziggy. He's too cool to try, until it's too late.", ZigRace },
                    new object[] { "Toolbox nap", "Pebble naps on Wobble's toolbox. Wobble either joins him or wakes him with a clang.", ToolNap },
                    new object[] { "Salute lesson", "Captain Bubbles teaches Pearl to salute. Sometimes she's better at it than he is.", SaluteDuo },
                    new object[] { "A scarf for Bubbles", "Juniper knits Bubbles a teal scarf and puts it round his neck. He pretends not to like it, and keeps it on for about five minutes.", KnitDuo },
                    new object[] { "Push-up contest", "Bolt and Bubbles, until somebody drops.", PushDuo },
                    new object[] { "Snack heist", "Mochi pinches Juniper's snack, or gets caught tiptoeing. Either way, Juniper shares.", SnackDuo },
                    new object[] { "Sketching Mochi", "Doodle tries to sketch Mochi, who won't keep still. Sometimes she shows Mochi the sketch, and Mochi tries to eat it.", SketchDuo },
                    new object[] { "Doodle's painting", "Doodle sets up her easel and paints something: a fish, the mountains, a snowman, herself, or your mouse pointer. Sometimes she scribbles it out and starts again.", DrawSolo } })
                {
                    int kd = (int)row[2];
                    string pa = MeetPairs[kd][0], pb = MeetPairs[kd][1];
                    Force((string)row[0], (string)row[1], delegate { app.ToFloor(app.Core(pa)); app.ToFloor(app.Core(pb)); },
                          delegate { return app.StartDuo(kd); }, delegate { return MeetWhy(kd); });
                }
                Force("Turbo piggyback", "Bolt gives Pearl a piggyback at top speed.", delegate { app.ToFloor(app.Core("Pearl")); app.ToFloor(app.Core("Bolt")); },
                      delegate { var pl = app.Core("Pearl"); var bo = app.Core("Bolt"); if (pl != null && bo != null && app.Available(pl) && app.Available(bo) && Math.Abs(pl.X - bo.X) > 150) pl.X = bo.X - 40; return app.TryTurbo(); }, notEnough);

                Head("Both families", "the five big get-togethers in the middle (needs the Floppers on)");
                Force("Snowman build-off", "Each side builds a snowman, in a random style each. Doodle judges. She is not impartial.", null, delegate { return app.StartBothGig(22); }, notEnough);
                Force("Slide relay", "A relay race to the middle, with a fish for a baton.", null, delegate { return app.StartBothGig(23); }, notEnough);
                Force("Fort siege", "Both sides build a wall and lob snowballs over it. Wobble's wall stands up better.", null, delegate { return app.StartBothGig(24); }, notEnough);
                Force("Fishing contest", "Biggest catch wins. Half the time Pebble and Mochi cheat and get caught; otherwise it's fair, and the winner's side marches a lap of honour.", null, delegate { return app.StartBothGig(25); }, notEnough);
                Force("Talent show", "Two acts from each side on a little stage. Each side cheers its own.", null, delegate { return app.StartBothGig(26); }, notEnough);
                Force("Flipmas!", "The big one. Ziggy and Bubbles call a truce (with a shove from Pip and Pearl). Bolt hauls in a tree and Wobble holds it up, briefly. Everyone decorates it their own way: Wobble gets tangled in the lights, Puddle belly-slides past flicking baubles on, Mochi eats the cookies, Pebble dozes off against the trunk. Pip puts the star on top. Then presents across the fence (new pairs every time), carols in the snow, a photo, and a nap round the tree. The tree stays up, twinkling, for about ten minutes. Without the Floppers, the Waddlers have it on their own.", null,
                    delegate { return app.StartFlipmas(); }, notEnough);

                Force("Snowman judging", "Doodle comes over to critique the snowman.",
                    delegate { app.ToFloor(app.Core("Wobble")); app.ToFloor(app.Core("Doodle")); },
                    delegate { return app.StartJudging(); },
                    Missing("Wobble", "Doodle"), true, NoSnowman);
                Act("Make peace", "The feud cools by 20.", null, delegate { app.Nudge(-20); app.SaveFeud(); }, null,
                    delegate { return "Feud is now " + app.feud + " (" + app.FeudWord() + ")."; });
                Act("Stir up the feud", "The feud heats up by 20.", null, delegate { app.Nudge(20); app.SaveFeud(); }, null,
                    delegate { return "Feud is now " + app.feud + " (" + app.FeudWord() + ")."; });

                Head("Settings", null);
                Act("Add a penguin", "One more visitor waddles in.", null, delegate { app.target = Math.Min(app.target + 1, 60); }, null,
                    delegate { return "Now " + app.target + " (not counting the Floppers). They'll arrive in a moment."; });
                Act("Remove a penguin", "The last visitor leaves. The core six always stay.", null, delegate { app.target = Math.Max(app.target - 1, MinPenguins); }, null,
                    delegate { return "Now " + app.target + " (not counting the Floppers)."; });
                var fol = Act("Follow the mouse", "They waddle after your cursor.", null, delegate { app.followItem.Checked = !app.followItem.Checked; }, null,
                    delegate { return app.follow ? "They're following the mouse." : "They're doing their own thing again."; });
                liveText.Add(new KeyValuePair<Button, Func<string>>(fol, delegate { return "Follow the mouse: " + (app.follow ? "on" : "off"); }));
                var fro = Act("The Floppers", "The Waddlers' rival family next door, on the right-hand side.", null, delegate { app.frostItem.Checked = !app.frostItem.Checked; }, null,
                    delegate { return app.frostOn ? "The Floppers are moving back in." : "The Floppers have gone home."; });
                liveText.Add(new KeyValuePair<Button, Func<string>>(fro, delegate { return "The Floppers: " + (app.frostOn ? "on" : "off"); }));
                var hom = Act("Homes", "The two cabins and their front lawns, one at each end of the taskbar.", null, delegate { app.homesItem.Checked = !app.homesItem.Checked; }, null,
                    delegate { return app.homesOn ? "The homes are back." : "The homes are put away."; });
                liveText.Add(new KeyValuePair<Button, Func<string>>(hom, delegate { return "Homes: " + (app.homesOn ? "on" : "off"); }));
                int cur = PenguinApp.LoadSize();
                var siz = Act("Penguin size", "Small, Medium or Large. They start again at the new size, everything scaled together.", null,
                    delegate { app.SetSize((PenguinApp.LoadSize() + 1) % Zoom.Sizes.Length); }, null,
                    delegate { return "Restarting at the new size..."; });
                liveText.Add(new KeyValuePair<Button, Func<string>>(siz, delegate { return "Penguin size: " + Zoom.SizeNames[cur] + " (click for " + Zoom.SizeNames[(cur + 1) % Zoom.Sizes.Length] + ")"; }));
                var sww = Act("Start with Windows", "Open Desktop Penguins when you sign in.", null, delegate { try { SetStartWithWindows(!StartsWithWindows()); } catch { } }, null,
                    delegate { return StartsWithWindows() ? "They'll start with Windows." : "They won't start with Windows."; });
                liveText.Add(new KeyValuePair<Button, Func<string>>(sww, delegate { return "Start with Windows: " + (StartsWithWindows() ? "on" : "off"); }));
                Act("Friendship chart", "Who gets on with whom.", null, delegate { app.ShowChart(); }, null, null);
                Act("Shoo!", "Everyone hides for about a minute.", null, delegate { app.Shoo(); }, null, delegate { return "Shoo! They'll be back in about a minute."; });
                Act("Exit", "Close Desktop Penguins.", null, delegate { Close(); app.Quit(); }, null, null);
            }

            string Busy()
            {
                if (app.hiddenFs) return "They're paused while something is fullscreen.";
                if (app.ticks < app.shooUntil) return "They were shooed. They'll be back in " + Secs(app.shooUntil - app.ticks) + ".";
                return null;
            }
            string Group()
            {
                string b = Busy(); if (b != null) return b;
                if (app.GroupBusy()) return "Something's already going on. Wait for it to finish.";
                return null;
            }
            string Personal()
            {
                string b = Group(); if (b != null) return b;
                if (app.inspect != null) return "Ziggy's in the middle of an inspection.";
                return null;
            }
            string Neighbourly()
            {
                if (!app.frostOn) return "Turn the Floppers on first (Settings, below).";
                return Personal();
            }
            static Func<string> Need(string what) { return delegate { return "Didn't start: needs " + what + "."; }; }

            string MeetWhy(int k)
            {
                if (app.meetings.Exists(m => m.Kind == k)) return "That's already going on.";
                if (k > MeetCute && k <= Picnic && app.romance == 0) return "Pip and Pearl haven't met yet. Try the meet-cute first.";
                if (k >= MeetCute && k <= Balcony && app.meetings.Exists(m => m.Kind >= MeetCute && m.Kind <= Balcony)) return "Pip and Pearl are already together.";
                if (k == Picnic && app.meetings.Count > 0) return "Wait for the other get-togethers to finish.";
                var a = app.Core(MeetPairs[k][0]); var b = app.Core(MeetPairs[k][1]);
                if (a == null || b == null) return (a == null ? MeetPairs[k][0] : MeetPairs[k][1]) + " isn't here right now.";
                if (!app.Available(a) || a.Rider != null) return a.Name + " is busy (" + Doing(a) + ").";
                if (k == Balcony) { if (!app.OnBalcony(b)) return "Pearl has to be standing on top of a window first. Drop her on one."; }
                else if (!app.Available(b) || b.Rider != null) return b.Name + " is busy (" + Doing(b) + ").";
                if (k != Balcony && k != Picnic && k < FirstDuo && !(app.meetings.Count < 3)) return "All three meeting spots are taken.";
                return "Couldn't start it just now. Try again in a moment.";
            }

            void Head(string t, string sub)
            {
                var l = new Label();
                l.AutoSize = false;
                l.Size = new Size(770, sub != null ? 44 : 30);
                l.Margin = new Padding(2, 10, 0, 2);
                l.Paint += delegate(object o, PaintEventArgs e)
                {
                    TextRenderer.DrawText(e.Graphics, t, headF, new Point(0, 4), Gold, TextFormatFlags.NoPrefix);
                    if (sub != null) TextRenderer.DrawText(e.Graphics, sub, smallF, new Point(1, 25), Dim, TextFormatFlags.NoPrefix);
                };
                acts.Controls.Add(l);
                acts.SetFlowBreak(l, true);
            }

            // A button that stops everything and makes it happen (the result comes back from the app a moment later).
            void Force(string text, string tip, Action prep, Func<bool> attempt, string fail, bool frost = false)
            {
                Force(text, tip, prep, attempt, delegate { return fail; }, frost);
            }
            void Force(string text, string tip, Action prep, Func<bool> attempt, Func<string> fail, bool frost = false, Func<string> never = null)
            {
                var b = Act(text, tip, null, null, null);
                b.Tag = new object[] { prep, attempt, fail, frost, never };     // never: it can't happen right now (no use stopping everything)
            }
            string NoSnowman() { return app.snow == null || app.snow.Stage != 4 || app.snow.Melting ? "Needs a finished snowman. Build one first." : null; }
            Func<string> Missing(params string[] who)
            {
                return delegate
                {
                    foreach (var n in who) if (app.Core(n) == null) return n + " isn't here right now.";
                    return "Couldn't get " + string.Join(" and ", who) + " there in time. Try again?";
                };
            }
            int shownSeq;

            Button Act(string text, string tip, Func<string> pre, Action run, Func<string> fail, Func<string> done = null)
            {
                var b = new Button();
                b.Text = text;
                b.Size = new Size(184, 34);
                b.Margin = new Padding(2, 2, 6, 4);
                b.FlatStyle = FlatStyle.Flat;
                b.BackColor = Card;
                b.ForeColor = Ink;
                b.Font = bodyF;
                b.FlatAppearance.BorderColor = Line;
                b.FlatAppearance.MouseOverBackColor = CardHi;
                b.FlatAppearance.MouseDownBackColor = Color.FromArgb(70, 80, 108);
                b.Cursor = Cursors.Hand;
                b.UseVisualStyleBackColor = false;
                tips.SetToolTip(b, tip);
                b.Click += delegate
                {
                    var f = b.Tag as object[];
                    if (f != null)
                    {   // force it
                        if ((bool)f[3] && !app.frostOn) { Say("Turn the Floppers on first (Settings, below).", Amber); return; }
                        if (app.hiddenFs) { Say("They're paused while something is fullscreen.", Amber); return; }
                        string no = f[4] != null ? ((Func<string>)f[4])() : null;
                        if (no != null) { Say(no, Amber); return; }
                        Say("Stopping everything for: " + text.TrimEnd('!') + "...", Ink);
                        app.Force(text.TrimEnd('!'), (Action)f[0], (Func<bool>)f[1], (Func<string>)f[2]);
                        Live();
                        return;
                    }
                    string why = pre != null ? pre() : null;
                    if (why != null) { Say(why, Amber); return; }
                    string before = fail != null ? app.Snapshot() : null;
                    run();
                    if (IsDisposed) return;
                    if (fail == null) Say(done != null ? done() : text, Green);
                    else if (app.Snapshot() != before) Say("Started: " + text.TrimEnd('!'), Green);
                    else Say(fail(), Amber);
                };
                acts.Controls.Add(b);
                return b;
            }

            void Say(string t, Color c) { status.Text = t; status.ForeColor = c; }

            // ============================================================ page 3: activities

            void H(string name, string sub) { rows.Add(new Row { Head = true, Name = name, When = sub }); }
            void R(string name, string who, string when, string chance, string cool, Func<string> now)
            {
                rows.Add(new Row { Name = name, Who = who, When = when, Chance = chance, Cool = cool, Now = now });
            }

            string ListState(List<int> l, int k, bool on)
            {
                if (on) return "on now";
                if (l.Count == 0) return "new round";
                int i = l.IndexOf(k);
                if (i == l.Count - 1) return "next up";
                return i >= 0 ? "waiting" : "had a turn";
            }
            string PairState(PenguinApp.PairEv e)
            {
                if (app.pending == e) return "starting";
                if (e.Name == "Meet-cute" && app.romance > 0) return "done";
                if (app.pairList.Count == 0) return "new round";
                int i = app.pairList.LastIndexOf(e);
                if (i < 0) return app.lastPair == e ? "just had it" : "had a turn";
                return i == app.pairList.Count - 1 ? "next up" : "waiting";
            }
            List<PenguinApp.PairEv> NewPairs() { app.InitPairs(); return app.pairEvents; }
            string FrostRunning(int kind)
            {
                if (app.GigOn(kind)) return "on now";
                if (!app.frostOn) return "";
                int i = app.frostBag.IndexOf(kind);
                if (app.frostBag.Count == 0) return "";
                if (i == app.frostBag.Count - 1) return "next up";
                return i >= 0 ? "waiting" : "had a turn";
            }
            string On(params int[] states)
            {
                foreach (var p in app.penguins) if (Array.IndexOf(states, p.State) >= 0) return "on now";
                return "";
            }
            string MeetNow(int k)
            {
                if (!app.frostOn) return "off";
                if (app.meetings.Exists(m => m.Kind == k)) return "on now";
                if (k == MeetCute && app.romance > 0) return "done";
                if (k > MeetCute && k <= Picnic && app.romance == 0) return "not met";
                if (app.meetCool[k] > app.ticks) return Secs(app.meetCool[k] - app.ticks);
                if (k == Picnic && app.dates < 4) return app.dates + "/4 dates";
                return "ready";
            }

            void BuildActivities()
            {
                var pg = new Panel { BackColor = Bg };
                sumBar.Bounds = new Rectangle(12, 6, 796, 62);
                sumBar.BackColor = Card;
                sumBar.Paint += PaintSummary;
                schedScroll.Bounds = new Rectangle(12, 74, 796, 448);
                schedScroll.AutoScroll = true;
                schedScroll.BackColor = Card;
                sched.BackColor = Card;
                sched.Paint += PaintSched;
                schedScroll.Controls.Add(sched);
                pg.Controls.Add(sumBar);
                pg.Controls.Add(schedScroll);
                pages[2] = pg;

                H("How they take turns", "Pair time (about a minute: up to two pair events at once), then a family event (each family does one of its own, at the same time), then pair time, then something for both families together; round and round. Each category is its own list: nothing comes round again until everything in that list has had a turn. If the next one can't happen right now, the one after it goes first and it waits at the front of the line. A short break after each group event. Bedtime, dinner at six and the book's buttons pause the cycle.");

                H("Pair events", "Two of them; several can be on at once. Get-togethers across the fence need the Floppers on. Whoever's needed is brought over first.");
                foreach (var e0 in app.pairEvents.Count > 0 ? app.pairEvents : NewPairs())
                {
                    var e = e0;
                    R(e.Name, e.Who, e.Name == "Secret date" ? "after they've met (twice a round)" : e.Name == "Meet-cute" ? "they haven't met yet" : e.Name == "Balcony scene" ? "Pearl is standing on top of a window" : "its turn, both free", "", "", delegate { return PairState(e); });
                }

                H("Family events", "Each family picks the next one from its own list, and they do them at the same time, each at home (the Waddlers in the left third, the Floppers in the right).");
                foreach (int k0 in FamKinds) { int k = k0; R(FamName(k), k >= 10 && k <= 15 ? FamName(k).Split('\'')[0] + " + the Waddlers" : "the Waddlers", k == 6 ? "its turn; the cook takes turns (Waddles, Pebble, Ziggy)" : k == 0 ? "its turn, no snowman standing; Doodle may come to judge it" : "its turn", "", "", delegate { return ListState(app.famList, k, app.cyclePhase == 1 && app.famPick == k && app.phaseLive); }); }
                foreach (int k0 in FroKinds) { int k = k0; R(FroName(k), "the Floppers", k == 2 ? "its turn; the cook takes turns (Juniper, Mochi, Bolt)" : "its turn", "", "", delegate { return app.frostOn ? ListState(app.froList, k, app.cyclePhase == 1 && app.froPick == k && app.phaseLive) : "off"; }); }

                H("Both families", "Everyone together. The competitive ones are family vs family; the friendly ones bring the neighbours along. While the feud's 40 or more, the friendly ones happen anyway, grudgingly.");
                foreach (int k0 in BothKinds) { int k = k0; R(BothName(k), "everyone", k == 109 ? "after 4 secret dates" : "its turn", "", "", delegate { return ListState(app.bothList, k, app.cyclePhase == 3 && app.bothPick == k && app.phaseLive); }); }

                H("Any time", "Not part of the cycle: these happen whenever they fit.");
                R("Bedtime", "everyone", "you've been idle 5+ min, or it's 23:00–05:00. The Waddlers under Waddles' red blanket; the Floppers under Juniper's quilt", "every 3 s", "1 h at night",
                    delegate { if (app.bedtime != null) return "on now"; int h = DateTime.Now.Hour; return h >= 23 || h < 5 ? "night" : ""; });
                R("Dinner at six", "both families", "between 18:00 and 19:00 (1 in 30, every 3 s)", "", "2 h", delegate { return app.dinner != null ? "on now" : ""; });
                R("Fixing the snowman", "Wobble", "a finished snowman within 800 px", "1 in 6 · 6 s", "", delegate { return On(REPAIR); });
                R("The rounds", "Waddles", "2+ of the Waddlers within 800 px", "1 in 10 · 6 s", "", delegate { return On(VISIT); });
                R("Ice fishing", "the Waddlers (Pebble and Waddles are twice as keen)", "someone free on flat ground", "1 in 7 · 6 s", "", delegate { return On(ICEFISH); });
                R("Standing guard", "Ziggy", "Pip is asleep and Ziggy is within 500 px", "every 1 s", "", delegate { return On(GUARD); });
                R("Snowman judging", "Doodle", "a snowman has just been finished (retries every 10 s while it stands)", "always", "", delegate { return app.meetings.Exists(m => m.Kind == Judge) ? "on now" : app.judgeAt > 0 ? "soon" : ""; });
                R("The feud simmers", "Ziggy & Bubbles", "the feud creeps up by 1 while it's below 55", "every 40 s", "", delegate { return app.feud.ToString(); });

                H("Reactions", "Set off by what you do, or by what's happening on screen.");
                R("Music", "anyone free", "about 3 s of sound playing: they listen, then groove", "", "", delegate { return app.music ? "playing" : ""; });
                R("Movie night", "the Waddlers", "a video is playing in the window you're using", "", "", delegate { return app.movie != null ? "on now" : ""; });
                R("Welcome back", "everyone", "you come back after 2+ min away", "", "", delegate { return app.awayLong ? "away" : ""; });
                R("Favourite", "the most-petted", "petted for 5+ s this session: gets extra love", "every 1 s", "", delegate { return app.favourite != null ? app.favourite.Name : "nobody"; });
                R("Jealousy", "a rival", "you pet someone for about 1.5 s", "", "", delegate { return On(JEALOUS); });
                R("Hug", "a friend", "you pet someone for about 3 s", "", "", delegate { return app.hug != null && app.hug.Crew.Count <= 2 ? "on now" : ""; });
                R("Helping up", "a big sibling", "someone face-plants (Ziggy runs to Pip first)", "", "", delegate { return On(HELP); });
                R("Pillow nap", "Pebble", "he dozes off: fetches his pillow", "", "", delegate { return On(PILLOW); });
                R("Warm-up", "Bolt", "he goes to hop about: sometimes a whole warm-up instead (1 in 3)", "", "", delegate { return On(WARMUP); });
                R("Snow angel", "Pearl", "on the ground, about to look about or hop: sometimes a snow angel (1 in 4)", "", "", delegate { return On(ANGEL); });
                R("Following her nose", "Mochi", "about to look about or nap: sometimes she smells a snack (1 in 3)", "", "", delegate { return On(FORAGE); });
                R("Copycat", "Pip", "Bolt warming up near him: Pip joins in, a beat behind, and runs out of puff (3 in 5)", "", "", delegate { return app.penguins.Exists(q => q.State == WARMUP && q.HabitPhase == 1) ? "on now" : ""; });
                R("Second angel", "Juniper, Pip, Wobble or Doodle", "Pearl's making a snow angel nearby: one flops down and makes a messy one (about 1 in 2)", "", "", delegate { return app.penguins.Exists(q => q.State == ANGEL && q.HabitPhase == 1) ? "on now" : ""; });
                R("Half each", "whoever's nearest (a friend first)", "Mochi digs up a fish: someone comes to share it (about 1 in 3)", "", "", delegate { return On(SHARE); });
                R("Ice rink", "Puddle", "about to slide on the ground: sometimes she polishes a little rink and skates (about 1 in 5, at most every 5 min)", "", "", delegate { return On(RINK); });
                R("Slippery!", "Wobble", "he walks onto Puddle's ice patch while it lasts (30 s): flat on his face", "", "", delegate { return app.iceUntil > app.ticks ? "ice out" : ""; });
                R("Charting a course", "Bubbles", "about to look about or hop: sometimes spyglass, map, off he marches... wrong way (about 1 in 3)", "", "", delegate { return app.penguins.Exists(q => q.State == COURSE && q.HabitPhase == 0) ? "on now" : ""; });
                R("First mate", "Bolt", "Bubbles sets off near him: falls in and marches behind", "", "", delegate { return app.penguins.Exists(q => q.State == COURSE && q.HabitPhase == 1) ? "on now" : ""; });
                R("Cocoa", "Juniper", "about to look about or wave: sometimes a pot of cocoa, for up to three nearby (at most every 3 min)", "", "", delegate { return app.penguins.Exists(q => q.State == COCOA && q.HabitPhase == 0) ? "on now" : ""; });
                R("Seconds", "Mochi", "at Juniper's cocoa: always holds her mug out for more", "", "", delegate { return ""; });
                R("Sketching", "Doodle", "something funny happens where she can see it: she draws it, then shows you the page", "", "", delegate { return On(SKETCH); });
                R("Fish thief", "Ziggy", "Mochi digs up a fish and Ziggy's close: he pinches it and slides off (about 1 in 6)", "", "", delegate { return On(SNATCH); });
                R("Showing off", "Puddle", "after a good slide; Wobble applauds", "", "", delegate { return On(SHOWOFF); });
                R("Napping together", "a friend", "someone's asleep nearby", "", "", delegate { return On(NAPWITH); });
                R("Curious", "anyone", "your cursor lingers near them", "", "", delegate { return On(CURIOUS); });
                R("Glaring", "friends", "you fling a penguin across the screen: its friends glare at your cursor", "", "", delegate { return ""; });

                var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
                int y = 34;
                foreach (var r in rows)
                {
                    int h;
                    if (r.Head) h = 30 + TextRenderer.MeasureText(r.When, smallF, new Size(730, 2000), flags).Height + 8;
                    else
                    {
                        h = 0;
                        string[] cells = { r.Name, r.Who, r.When, r.Chance, r.Cool };
                        for (int c = 0; c < 5; c++)
                            if (!string.IsNullOrEmpty(cells[c]))
                                h = Math.Max(h, TextRenderer.MeasureText(cells[c], c == 0 ? smallB : smallF, new Size(ColW[c], 2000), flags).Height);
                        h += 10;
                    }
                    r.H = h;
                    y += h;
                }
                sched.Bounds = new Rectangle(0, 0, 758, y + 10);
            }

            void PaintSummary(object sender, PaintEventArgs e)
            {
                var g = e.Graphics;
                int left = FreeTime - (app.ticks - app.lastBusy);
                string free = app.CycleNow() + (app.music ? " · music's playing" : "");
                TextRenderer.DrawText(g, "Right now: " + free + "   ·   you've been idle " + Secs((int)(app.idleMs / 30)), boldF, new Point(12, 8), Ink, TextFormatFlags.NoPrefix);
                string love = app.romance == 0 ? "Pip & Pearl haven't met yet" : "Pip & Pearl: " + app.dates + " secret date" + (app.dates == 1 ? "" : "s") + (app.dates < 4 ? " (picnic after 4)" : " (picnic ready)");
                string fe = app.frostOn ? "Feud: " + app.feud + " (" + app.FeudWord() + ")" : "The Floppers are off";
                TextRenderer.DrawText(g, fe, bodyF, new Point(12, 34), app.feud >= 70 ? Red : app.feud >= 40 ? Amber : Green, TextFormatFlags.NoPrefix);
                int fx = 12 + TextRenderer.MeasureText(g, fe, bodyF, Size.Empty, TextFormatFlags.NoPrefix).Width + 8;
                if (app.frostOn)
                {
                    using (var b = new SolidBrush(Color.FromArgb(56, 64, 86))) g.FillRectangle(b, fx, 40, 100, 8);
                    using (var b = new SolidBrush(app.feud >= 70 ? Red : app.feud >= 40 ? Amber : Green)) g.FillRectangle(b, fx, 40, app.feud, 8);
                    fx += 116;
                }
                TextRenderer.DrawText(g, "·   " + love, bodyF, new Point(fx, 34), Pink, TextFormatFlags.NoPrefix);
            }

            void PaintSched(object sender, PaintEventArgs e)
            {
                var g = e.Graphics;
                var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
                string[] heads = { "Activity", "Who", "Starts when", "Chance", "Cooldown", "Now" };
                for (int c = 0; c < 6; c++) TextRenderer.DrawText(g, heads[c], smallB, new Point(ColX[c], 10), Dim, TextFormatFlags.NoPrefix);
                using (var pen = new Pen(Line)) g.DrawLine(pen, 8, 30, sched.Width - 8, 30);
                int y = 34, n = 0;
                foreach (var r in rows)
                {
                    if (y + r.H >= e.ClipRectangle.Top && y <= e.ClipRectangle.Bottom)
                    {
                        if (r.Head)
                        {
                            TextRenderer.DrawText(g, r.Name, headF, new Point(10, y + 10), Gold, TextFormatFlags.NoPrefix);
                            TextRenderer.DrawText(g, r.When, smallF, new Rectangle(10, y + 32, 730, r.H - 32), Dim, flags);
                        }
                        else
                        {
                            if (n % 2 == 1) using (var b = new SolidBrush(Color.FromArgb(41, 47, 64))) g.FillRectangle(b, 4, y, sched.Width - 8, r.H);
                            string[] cells = { r.Name, r.Who, r.When, r.Chance, r.Cool };
                            for (int c = 0; c < 5; c++)
                                if (!string.IsNullOrEmpty(cells[c]))
                                    TextRenderer.DrawText(g, cells[c], c == 0 ? smallB : smallF, new Rectangle(ColX[c], y + 5, ColW[c], r.H - 5), c == 0 ? Ink : c == 2 ? Ink : Dim, flags);
                            string now = r.Now != null ? r.Now() : "";
                            Color nc = now == "on now" || now == "playing" ? Green : now == "ready" || now == "next up" ? Gold : Dim;
                            if (now != "") TextRenderer.DrawText(g, now, now == "on now" ? smallB : smallF, new Rectangle(ColX[5], y + 5, ColW[5], r.H - 5), nc, flags);
                        }
                    }
                    if (r.Head) n = 0; else n++;
                    y += r.H;
                }
            }
        }

        // A value under HKCU\...\Run starts the app when you sign in to Windows.
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "DesktopPenguins";

        static bool StartsWithWindows()
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue(RunName) != null;
        }

        static void SetStartWithWindows(bool on)
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
                else k.DeleteValue(RunName, false);
            }
        }

        void Quit()
        {
            timer.Stop();
            Native.UnregisterHotKey(hotkey.Handle, 1);
            hotkey.DestroyHandle();
            tray.Visible = false;
            foreach (var p in penguins) ClosePenguinWindows(p);
            if (snow != null) snow.Win.Close();
            if (tug != null && tug.Rope != null) tug.Rope.Close();
            EndFight(null);
            ClearStrays();
            EndPhoto();
            EndDinner();
            ExitThread();
        }

        // ---------- screens & windows ----------

        void UpdateScreens()
        {
            virt = Zoom.Wld(SystemInformation.VirtualScreen);
            var all = Screen.AllScreens;
            screenBounds = new Rectangle[all.Length];
            workAreas = new Rectangle[all.Length];
            for (int i = 0; i < all.Length; i++) { screenBounds[i] = Zoom.Wld(all[i].Bounds); workAreas[i] = Zoom.Wld(all[i].WorkingArea); }
        }

        int FloorAt(int x)
        {
            int best = int.MinValue;
            for (int i = 0; i < workAreas.Length; i++)
                if (x >= workAreas[i].Left && x < workAreas[i].Right && workAreas[i].Bottom > best)
                    best = workAreas[i].Bottom;
            return best;
        }

        int ScreenTopAt(int x, int y)
        {
            for (int i = 0; i < screenBounds.Length; i++)
                if (screenBounds[i].Contains(x, y)) return screenBounds[i].Top;
            return int.MaxValue;
        }

        void RefreshWindows()
        {
            scratch.Clear();
            Native.EnumWindows(enumCb, IntPtr.Zero);   // top of z-order first
            var t = wins; wins = scratch; scratch = t;
        }

        static bool Cloaked(IntPtr h)
        {
            int cloaked;
            return Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0;
        }

        static Rectangle FrameRect(IntPtr h)
        {
            Native.RECT r;
            if (Native.DwmGetWindowAttribute(h, 9, out r, Marshal.SizeOf(typeof(Native.RECT))) != 0)
                Native.GetWindowRect(h, out r);
            return Zoom.Wld(Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom));          // (in world units)
        }

        // Current rectangle of a window, or false if it was closed / minimized / hidden.
        static bool GetRect(IntPtr h, out Rectangle r)
        {
            r = Rectangle.Empty;
            if (!Native.IsWindow(h) || !Native.IsWindowVisible(h) || Native.IsIconic(h) || Cloaked(h)) return false;
            r = FrameRect(h);
            return true;
        }

        bool EnumCallback(IntPtr h, IntPtr l)
        {
            if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
            if (Native.GetWindowTextLength(h) == 0) return true;
            int ex = Native.GetWindowLong(h, -20);
            if ((ex & 0x80) != 0 || (ex & 0x20) != 0) return true;           // tool / click-through overlays
            if (Cloaked(h)) return true;
            var sb = new StringBuilder(64);
            Native.GetClassName(h, sb, 64);
            string cls = sb.ToString();
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") return true;
            var r = FrameRect(h);
            if (r.Width < 60 || r.Height < 30) return true;
            scratch.Add(new WinInfo { H = h, R = r });
            return true;
        }

        int IndexOf(IntPtr h)
        {
            for (int i = 0; i < wins.Count; i++) if (wins[i].H == h) return i;
            return -1;
        }

        bool Covered(int i, int x, int y)
        {
            for (int j = 0; j < i; j++) if (wins[j].R.Contains(x, y)) return true;
            return false;
        }

        // Can a penguin stand on the top edge of window i at column x?
        bool Standable(int i, int x, int top)
        {
            if (top - 34 < ScreenTopAt(x, top)) return false;   // no room above (e.g. maximized)
            return !Covered(i, x, top - 1) && !Covered(i, x, top);
        }

        // Any window whose top edge at (x, y) can be stood on.
        IntPtr SupportAt(int x, int y)
        {
            for (int i = 0; i < wins.Count; i++)
            {
                var r = wins[i].R;
                if (r.Top == y && x >= r.Left && x < r.Right && Standable(i, x, y)) return wins[i].H;
            }
            return IntPtr.Zero;
        }

        // Is the penguin still standing on its window?
        bool StillSupported(Penguin p)
        {
            int x = (int)p.X, y = (int)p.Y;
            int i = IndexOf(p.Surf);
            if (i >= 0)
            {
                var r = wins[i].R;
                return r.Top == y && x >= r.Left && x < r.Right && Standable(i, x, y);
            }
            Track t;   // not in the cached list yet (e.g. just appeared): use the live rectangle
            if (tracks.TryGetValue(p.Surf, out t))
                return t.R.Top == y && x >= t.R.Left && x < t.R.Right;
            return false;
        }

        bool FindLanding(int x, int y0, int y1, out int land, out bool floor, out IntPtr surf)
        {
            land = int.MaxValue; floor = false; surf = IntPtr.Zero;
            int f = FloorAt(x);
            if (f != int.MinValue && f <= y1) { land = f; floor = true; }
            for (int i = 0; i < wins.Count; i++)
            {
                var r = wins[i].R;
                int t = r.Top;
                if (t > y0 && t <= y1 && t < land && x >= r.Left && x < r.Right && Standable(i, x, t))
                { land = t; floor = false; surf = wins[i].H; }
            }
            return land != int.MaxValue;
        }

        void EnsureTrack(IntPtr h)
        {
            Rectangle r;
            if (h != IntPtr.Zero && !tracks.ContainsKey(h) && GetRect(h, out r)) tracks[h] = new Track { R = r };
        }

        static bool StandsOnSurface(Penguin p)
        {
            switch (p.State)
            {
                case WALK: case LOOK: case WAVE: case SLEEP: case DANCE: case CURIOUS: case GREET: case SLIDE: case CLIMB:
                case GOTO: case BUILD: case ADMIRE: case READY: case WATCH: case YAWN: case SWAY:
                case FACEPLANT: case DAZED: case PET: case FOLLOW: case FIGHT: case PARTY: case HELP: case HUG:
                case HIFIVE: case TOGETHER: case NAPWITH: case CATCH:
                case RACE: case CHEER: case STARE: case BLINK: case SULK: case AMBUSH: case SHAKEOFF: case SHAKEHANDS:
                case GUARD: case JEALOUS:
                case TEASE: case MAKEUP: case GG: case HUDDLE: case PHOTO: case BED: case TUCK: case BEDGUARD:
                case DINE: case COOK: case GROOVE: case MOVIE: case PEEK: case POSE:
                case GOGGLE: case HATFIX: case SLEEPWALK: case LISTEN: case IDLE:
                case PILLOW: case GRUMP: case SCARF: case VISIT: case REPAIR: case SHOWOFF: case CLAP:
                case ATTN: case INSPECT: case CHECKPIP: case SNEAK: case STARTLE: case HOLD: case ICEFISH: case FISHWATCH:
                case MEET: case GIG: case WARMUP: case ANGEL: case FORAGE: case SHARE: case SNATCH: case RINK: case COURSE: case COCOA: case SKETCH:
                    return true;
            }
            return false;
        }

        // Can another penguin stand on this one's head?
        static bool CanCarry(Penguin p)
        {
            switch (p.State)
            {
                case WALK: case LOOK: case WAVE: case SLEEP: case DANCE: case CURIOUS: case GREET: case RIDE:
                case GOTO: case BUILD: case ADMIRE: case READY: case WATCH: case YAWN: case SWAY:
                case DAZED: case PET: case FOLLOW: case FIGHT: case PARTY: case HELP: case HUG:
                case HIFIVE: case TOGETHER: case CATCH:
                case RACE: case CHEER: case STARE: case BLINK: case SULK: case AMBUSH: case SHAKEOFF: case SHAKEHANDS:
                case GUARD: case JEALOUS:
                case TEASE: case MAKEUP: case GG: case HUDDLE: case PHOTO: case BED: case TUCK: case BEDGUARD:
                case DINE: case COOK: case GROOVE: case MOVIE: case PEEK: case POSE:
                case GOGGLE: case HATFIX: case SLEEPWALK: case LISTEN: case IDLE:
                case PILLOW: case GRUMP: case SCARF: case VISIT: case REPAIR: case SHOWOFF: case CLAP:
                case ATTN: case INSPECT: case CHECKPIP: case SNEAK: case STARTLE: case HOLD: case ICEFISH: case FISHWATCH:
                case MEET: case GIG:
                    return true;
            }
            return false;
        }

        // Follow windows that penguins stand on: ride along when moved, fly off when shaken, drop when closed.
        void TrackSurfaces()
        {
            var seen = new HashSet<IntPtr>();
            foreach (var p in penguins)
                if (p.Surf != IntPtr.Zero && StandsOnSurface(p)) seen.Add(p.Surf);

            foreach (var h in seen)
            {
                Rectangle r;
                if (!GetRect(h, out r))
                {   // closed / minimized: everybody drops
                    foreach (var p in penguins)
                        if (p.Surf == h && StandsOnSurface(p)) StartFalling(p, false);
                    tracks.Remove(h);
                    continue;
                }
                Track t;
                if (!tracks.TryGetValue(h, out t)) { tracks[h] = new Track { R = r }; continue; }

                int dx = r.X - t.R.X, dy = r.Y - t.R.Y;
                t.R = r;
                int i = IndexOf(h);
                if (i >= 0) wins[i].R = r;
                if (t.RevTimer > 0 && --t.RevTimer == 0) t.Rev = 0;
                if (dx == 0 && dy == 0) { if (t.MoveTimer > 0) t.MoveTimer--; continue; }

                t.MoveTimer = 8;
                int sx = Math.Sign(dx), sy = Math.Sign(dy);
                if (sx != 0) { if (t.SX != 0 && sx != t.SX) { t.Rev++; t.RevTimer = 40; } t.SX = sx; }
                if (sy != 0) { if (t.SY != 0 && sy != t.SY) { t.Rev++; t.RevTimer = 40; } t.SY = sy; }

                bool shaken = t.Rev >= 4;
                foreach (var p in penguins)
                {
                    if (p.Surf != h || !StandsOnSurface(p)) continue;
                    p.X += dx; p.Y += dy;
                    if (shaken) Fling(p, dx, dy);
                }
                if (shaken) t.Rev = 0;
            }

            if (ticks % 300 == 0)   // forget windows nobody stands on any more
            {
                var stale = new List<IntPtr>();
                foreach (var k in tracks.Keys) if (!seen.Contains(k)) stale.Add(k);
                foreach (var k in stale) tracks.Remove(k);
            }
        }

        bool WindowMoving(IntPtr h)
        {
            Track t;
            return h != IntPtr.Zero && tracks.TryGetValue(h, out t) && t.MoveTimer > 0;
        }

        // ---------- lifecycle ----------

        void Spawn(string name = null)
        {
            var p = new Penguin();
            string core = Array.Find(CoreNames, n => Core(n) == null);
            if (name != null) p.Name = name;
            else if (core != null) p.Name = core;
            else
            {
                if (unusedNames.Count == 0) unusedNames.AddRange(RandomPool);
                int ni = rnd.Next(unusedNames.Count);
                p.Name = unusedNames[ni];
                unusedNames.RemoveAt(ni);
            }
            p.Me = Personality.For(p.Name);
            Reset(p);
            p.Win = new SpriteWindow();
            p.Win.MouseDown += delegate(object s, MouseEventArgs e) { Grab(p, e); };
            p.Win.MouseUp += delegate { Release(p); };
            p.Win.MouseCaptureChanged += delegate { if (!p.Win.Capture) Release(p); };
            p.Win.MouseEnter += delegate { p.Hovered = true; };
            p.Win.MouseLeave += delegate { p.Hovered = false; p.HoverLinger = 35; };
            p.Win.Show();
            if (hiddenFs) Native.ShowWindow(p.Win.Handle, 0);
            penguins.Add(p);
        }

        void RemovePenguin(Penguin last)
        {
            penguins.Remove(last);
            Detach(last);
            if (last.Rider != null) { last.Rider.Base = null; last.Rider = null; }
            foreach (var q in penguins)
            {   // let go of anyone who was busy with it
                if (q.Base == last) q.Base = null;
                if (q.Job == last) { q.Job = null; q.State = WALK; q.Tick = 0; }
            }
            ClosePenguinWindows(last);
            if (Array.IndexOf(CoreNames, last.Name) < 0 && Array.IndexOf(FrostNames, last.Name) < 0) unusedNames.Add(last.Name);
        }

        void ClosePenguinWindows(Penguin p)
        {
            CloseHole(p);
            p.Win.Close();
            if (p.BubbleWin != null) p.BubbleWin.Close();
            if (p.TagWin != null) p.TagWin.Close();
            if (p.TagBmp != IntPtr.Zero) { Native.DeleteObject(p.TagBmp); p.TagBmp = IntPtr.Zero; }
        }

        // ---------- speech bubbles ----------

        void Say(Penguin p, int icon, int duration = 60)
        {
            p.Bubble = icon; p.BubbleTimer = duration;
            BubbleMood(p, icon, duration);
        }

        // "?" — with a cooldown so a confused penguin doesn't spam it
        void Puzzled(Penguin p)
        {
            if (p.QCool > 0) return;
            p.QCool = 240;
            Say(p, BubbleArt.Question, 50);
        }

        // Bubble above-right of the head; name tag centred above the head.
        void DrawExtras(Penguin p, int headX, int headTop)
        {
            bool off = p.State == OFF;

            bool showTag = !off && (p.Hovered || p.State == HELD || p.HoverLinger > 0);
            if (p.HoverLinger > 0 && !p.Hovered) p.HoverLinger--;
            if (showTag)
            {
                if (p.TagWin == null)
                {
                    using (var b = BubbleArt.RenderTag(p.Name, p.Me.Leader, Family.BestFriend(p.Name), Family.Rival(p.Name)))
                    { p.TagBmp = Art.ToHBitmap(b); p.TagW = BubbleArt.TagWorldW; p.TagH = BubbleArt.TagWorldH;
                      p.TagWin = new SpriteWindow(b.Width, b.Height, true, true); }
                    p.TagWin.Show();
                }
                int tx = headX - p.TagW / 2, ty = headTop - p.TagH - 4;
                if (!p.TagShown || tx != p.TagX || ty != p.TagY)
                {
                    p.TagWin.Draw(screenDC, memDC, p.TagBmp, tx, ty);
                    p.TagX = tx; p.TagY = ty; p.TagShown = true;
                }
            }
            else if (p.TagShown)
            {
                p.TagWin.Draw(screenDC, memDC, p.TagBmp, -32000, -32000);
                p.TagShown = false;
            }

            if (p.BubbleTimer > 0 && !off)
            {
                p.BubbleTimer--;
                if (p.BubbleWin == null) { p.BubbleWin = new SpriteWindow(BubbleArt.W, BubbleArt.H, true); p.BubbleWin.Show(); }
                int bx = headX + 6, by = headTop - BubbleArt.H - (showTag ? p.TagH + 2 : 2);
                if (!p.BubbleShown || p.Bubble != p.BubbleKey || bx != p.BubbleX || by != p.BubbleY)
                {
                    p.BubbleWin.Draw(screenDC, memDC, bubbleHbm[p.Bubble], bx, by);
                    p.BubbleKey = p.Bubble; p.BubbleX = bx; p.BubbleY = by; p.BubbleShown = true;
                }
            }
            else if (p.BubbleShown)
            {
                p.BubbleWin.Draw(screenDC, memDC, bubbleHbm[p.BubbleKey], -32000, -32000);
                p.BubbleShown = false; p.BubbleTimer = 0;
            }
        }

        void Reset(Penguin p)
        {
            Detach(p);
            var sb = screenBounds[rnd.Next(screenBounds.Length)];
            p.X = sb.Left + W + rnd.Next(Math.Max(1, sb.Width - 2 * W));
            if (IsCore(p) || IsFrost(p))
            {   // drop in on your own family's side
                float lo, hi; Span(out lo, out hi);
                float third = (hi - lo) / 3, a = IsFrost(p) ? hi - third : lo, b = IsFrost(p) ? hi : lo + third;
                float x = a + W + (float)rnd.NextDouble() * Math.Max(1, b - a - 2 * W);
                foreach (var s2 in screenBounds) if (x >= s2.Left && x < s2.Right) { sb = s2; p.X = x; break; }
            }
            p.Y = sb.Top - 2;
            p.Dir = rnd.Next(2) == 0 ? 1 : -1;
            p.Speed = p.Me.SpeedMin + (float)rnd.NextDouble() * p.Me.SpeedRange;
            p.PetTicks = 0;
            p.Shooed = false;
            p.Returning = true;
            StartFalling(p, rnd.Next(100) < 60);   // most arrive by umbrella
        }

        // Leave whatever it was standing on and whatever game it was part of.
        void Detach(Penguin p)
        {
            p.Pest = false;
            p.Visits = null;
            if (p.Base != null) { if (p.Base.Rider == p) p.Base.Rider = null; p.Base = null; }
            p.Job = null;
        }

        void StartFalling(Penguin p, bool umbrella)
        {
            Detach(p);
            p.State = FALL; p.Vy = 0; p.Vx = 0; p.OnFloor = false; p.Surf = IntPtr.Zero;
            p.Umbrella = umbrella; p.Tick = 0; p.HopOff = 0; p.HopV = 0;
        }

        void Fling(Penguin p, int dx, int dy)
        {
            Detach(p);
            p.State = THROWN; p.Tick = 0; p.OnFloor = false; p.Surf = IntPtr.Zero;
            p.Vx = Math.Max(-25f, Math.Min(25f, dx * 1.5f)) + (float)(rnd.NextDouble() * 6 - 3);
            p.Vy = -5f - (float)rnd.NextDouble() * 4f + Math.Min(0, dy);
            p.Spin = true; p.AfterLand = FACEPLANT; p.Catcher = null;
            Say(p, BubbleArt.Bang, 50);                 // shaken off a window: "!"
        }

        void Shoo()
        {
            if (ticks < shooUntil) { shooUntil = ticks; return; }   // pressed again: come back now
            shooUntil = ticks + ShooTicks;
            foreach (var p in penguins)
            {
                if (p.State == OFF) continue;
                if (p.Win.Capture) p.Win.Capture = false;
                Detach(p);
                var sb = Zoom.Wld(Screen.FromPoint(new Point(Zoom.Scr((int)p.X), Zoom.Scr((int)p.Y))).Bounds);
                p.Dir = p.X < sb.Left + sb.Width / 2 ? -1 : 1;     // nearest side
                p.State = FLY; p.Tick = 0; p.FlyBaseY = p.Y - 10; p.Shooed = true;
                p.OnFloor = false; p.Surf = IntPtr.Zero; p.HopOff = p.HopV = 0;
            }
        }

        // ---------- mouse interaction ----------

        void Grab(Penguin p, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { OpenBook(p, 0); return; }     // right-click: the penguin book, open at this one
            if (e.Button != MouseButtons.Left || p.State == OFF) return;
            if (p.State == TUG && tug != null)
            {   // cheer this team on: a burst of pulling strength
                if (tug.Left.Contains(p)) tug.BoostL = 25; else tug.BoostR = 25;
                return;
            }
            Detach(p);
            var c = Zoom.CursorPos;
            p.GrabDx = c.X - p.X;
            p.GrabDy = c.Y - (p.Y + p.HopOff);
            p.Down = c; p.Moved = false;
            p.State = HELD; p.Tick = 0;
            Say(p, BubbleArt.Bang, 45);                 // "!"
            p.Vx = p.Vy = 0; p.HopOff = p.HopV = 0;
            p.Umbrella = false; p.OnFloor = false; p.Surf = IntPtr.Zero;
        }

        void Release(Penguin p)
        {
            if (p.State != HELD) return;
            var c = Zoom.CursorPos;
            if (Math.Abs(c.X - p.Down.X) + Math.Abs(c.Y - p.Down.Y) > 5) p.Moved = true;
            p.State = THROWN; p.Tick = 0; p.Catcher = null;
            if (!p.Moved)
            {   // a click: jump for joy, then wave
                p.Vx = 0; p.Vy = -6.5f; p.Spin = false; p.AfterLand = WAVE;
            }
            else
            {   // let go / flung: keep the drag velocity
                p.Vx = Math.Max(-35f, Math.Min(35f, p.Vx));
                p.Vy = Math.Max(-35f, Math.Min(35f, p.Vy));
                p.Spin = Math.Abs(p.Vx) + Math.Abs(p.Vy) > 4;
                p.AfterLand = p.Spin ? FACEPLANT : LOOK;    // flung: faceplant; gently dropped: look around
                if (p.Spin) OnFlung(p);
            }
        }

        // ---------- simulation ----------

        // Land on a window, the floor, or another penguin's head between y and ny.
        bool TryLand(Penguin p, float ny, int afterState, int afterTimer)
        {
            int x = (int)p.X, y0 = (int)p.Y, y1 = (int)ny;
            int land; bool floor; IntPtr surf;
            bool hit = FindLanding(x, y0, y1, out land, out floor, out surf);

            Penguin head = null;
            int best = hit ? land : int.MaxValue;
            foreach (var q in penguins)
            {
                if (q == p || q.Rider != null || q.Base == p || !CanCarry(q)) continue;
                int top = (int)(q.Y + q.HopOff) - HeadOf(q);
                if (Math.Abs(q.X - p.X) < 13 && top > y0 && top <= y1 && top < best) { best = top; head = q; }
            }

            if (head != null)
            {   // pile-up: stand on its head
                p.State = RIDE; p.Base = head; head.Rider = p;
                p.X = head.X; p.Y = best; p.Vx = p.Vy = 0; p.Tick = 0;
                p.Timer = 150 + rnd.Next(250); p.Umbrella = false; p.OnFloor = false; p.Surf = IntPtr.Zero;
                if (p.Returning) { p.Returning = false; Welcome(p); }
                return true;
            }
            if (!hit) return false;
            p.Y = land; p.OnFloor = floor; p.Surf = floor ? IntPtr.Zero : surf;
            p.Vx = p.Vy = 0; p.Tick = 0; p.Umbrella = false;
            p.State = afterState; p.Timer = afterTimer;
            EnsureTrack(p.Surf);
            if (p.Returning) { p.Returning = false; Welcome(p); }
            return true;
        }

        void StartBehaviour(Penguin p)
        {
            p.Tick = 0;
            if (idleMs > 90000 && rnd.Next(2) == 0 && !(p.OnFloor && Crowded(p)))
            {   // long idle: naps
                p.State = SLEEP; p.Timer = 300 + rnd.Next(300); Say(p, BubbleArt.Zzz, 70); return;
            }
            // pick by this penguin's weights: look, wave, sleep, slide, dance, hop, fly
            var w = p.Me.Weights;
            int total = 0; foreach (int v in w) total += v;
            int r = rnd.Next(total), pick = 0;
            while (pick < w.Length - 1 && r >= w[pick]) r -= w[pick++];
            if (p.Rider != null && (pick == 3 || pick == 6)) pick = 0;          // carrying someone: no slides or flights
            if ((pick <= 2 || pick == 4) && p.OnFloor && Crowded(p)) return;   // someone's standing right here: keep walking a bit
            if (IsFrost(p) && p.OnFloor && p.Rider == null && p.Base == null && !GroupDue() && ticks >= p.HabitNext)
            {   // habits of their own
                if (p.Name == "Bolt" && pick == 5 && rnd.Next(100) < 35) { StartHabit(p, WARMUP); return; }
                if (p.Name == "Pearl" && (pick == 0 || pick == 5) && rnd.Next(100) < 25) { StartHabit(p, ANGEL); return; }
                if (p.Name == "Mochi" && (pick == 0 || pick == 2) && rnd.Next(100) < 35) { StartHabit(p, FORAGE); return; }
                if (p.Name == "Bubbles" && (pick == 0 || pick == 5) && rnd.Next(100) < 30) { StartHabit(p, COURSE); return; }
                if (p.Name == "Juniper" && (pick == 0 || pick == 1) && ticks >= cocoaNext && rnd.Next(100) < 30) { StartHabit(p, COCOA); cocoaNext = ticks + 5400; return; }
            }
            if (p.Name == "Puddle" && IsCore(p) && pick == 3 && p.OnFloor && p.Rider == null && p.Base == null && ticks >= rinkNext && ticks >= p.HabitNext && !GroupDue() && rnd.Next(100) < 22)
            {   StartHabit(p, RINK); rinkNext = ticks + 9000; return; }   // (one rink every 5 min at most)
            switch (pick)
            {
                case 0:
                    if (p.Me.Accessory == Art.HardHat && p.Rider == null && rnd.Next(100) < 22) { p.State = REPAIR; p.FaceDir = p.Dir; }   // Wobble tinkers
                    else if ((IsCore(p) || IsFrost(p)) && rnd.Next(100) < 45) { p.State = IDLE; p.Timer = 100 + rnd.Next(60); }   // a signature idle
                    else { p.State = LOOK; p.Timer = 70 + rnd.Next(60); }
                    break;
                case 1: p.State = WAVE;  p.Timer = 50 + rnd.Next(40); break;
                case 2:
                    if (p.Name == "Pebble" && rnd.Next(3) == 0) { p.State = SLEEPWALK; p.Timer = 260 + rnd.Next(200); }   // off he wanders, fast asleep
                    else if (p.Name == "Pebble" && p.OnFloor && p.Rider == null && rnd.Next(100) < 60) { PillowTime(p); return; }   // the pillow ritual
                    else { p.State = SLEEP; p.Timer = 160 + rnd.Next(200); }
                    Say(p, BubbleArt.Zzz, 70);
                    break;
                case 3:
                    p.SlideV = p.Me.SlideMin + (float)rnd.NextDouble() * 2f;
                    if (p.Me.Accessory == Art.Goggles) { p.State = GOGGLE; p.Timer = 34; }             // Puddle: goggles down first
                    else { p.State = SLIDE; OnSlide(p); }
                    break;
                case 4:
                    if (p.Me.Leader && !music && rnd.Next(100) < 40) { p.State = LISTEN; p.Timer = 90 + rnd.Next(70); }   // Ziggy's own tunes
                    else p.State = DANCE;
                    if (p.State == DANCE) p.Timer = 80 + rnd.Next(60);
                    Say(p, p.State == LISTEN ? BubbleArt.Phones : BubbleArt.Note);
                    break;
                case 5: p.HopV = -3.4f; break;                                    // hop while walking
                default: p.State = FLY; p.OnFloor = false; p.Surf = IntPtr.Zero; p.FlyBaseY = p.Y; break;
            }
        }

        // Walking into the side of a window: maybe climb it.
        bool TryClimb(Penguin p, float nx)
        {
            if (p.ClimbCool > 0) return false;
            int y = (int)p.Y;
            for (int i = 0; i < wins.Count; i++)
            {
                if (wins[i].H == p.Surf) continue;
                var r = wins[i].R;
                int edge = p.Dir > 0 ? r.Left : r.Right;
                bool reaching = p.Dir > 0 ? (p.X + 10 <= edge && nx + 10 > edge) : (p.X - 10 >= edge && nx - 10 < edge);
                if (!reaching) continue;
                if (r.Top >= y - 24 || r.Bottom < y - 30) continue;           // must rise above and reach down to it
                if (Covered(i, edge + p.Dir * 2, y - 15)) continue;           // that side isn't visible here
                if (!Standable(i, edge + p.Dir * 17, r.Top)) continue;        // nowhere to stand at the top
                p.ClimbCool = 150;
                if (rnd.Next(100) >= p.Me.ClimbPct) { Puzzled(p); return false; }   // bumped into it: "?" and walk past
                p.State = CLIMB; p.Tick = 0; p.OnFloor = false; p.Surf = wins[i].H;
                p.X = edge - p.Dir * 11;
                EnsureTrack(p.Surf);
                return true;
            }
            return false;
        }

        // Move along the current surface. Turns at walls / screen edges, falls off ledges.
        void Move(Penguin p, float speed)
        {
            int y = (int)p.Y;
            float nx = p.X + p.Dir * speed;
            int ix = (int)nx;
            if (ix < virt.Left + 20 || ix >= virt.Right - 20) { p.Dir = -p.Dir; if (!Bonk(p)) Puzzled(p); return; }   // screen edge
            if (p.State == WALK && p.Job == null && TryClimb(p, nx)) return;
            if (p.OnFloor)
            {
                int f = FloorAt(ix);
                if (f == int.MinValue || f < y) { p.Dir = -p.Dir; if (!Bonk(p)) Puzzled(p); return; }  // gap or wall: "?" and turn
                p.X = nx;
                if (f > y) StartFalling(p, false);
            }
            else
            {
                p.X = nx;
                if (StillSupported(p)) return;
                IntPtr next = SupportAt(ix, y);                              // onto a neighbouring window?
                if (next != IntPtr.Zero) { p.Surf = next; EnsureTrack(next); }
                else StartFalling(p, false);                                 // off the edge: tumble
            }
        }

        void Step(Penguin p)
        {
            int x = (int)p.X, y = (int)p.Y;
            p.Tick++;
            p.PrevX = p.X;
            if (p.QCool > 0) p.QCool--;
            if (p.BumpCool > 0) p.BumpCool--;
            if (p.ClimbCool > 0) p.ClimbCool--;
            p.Tiptoe = false;
            if (p.Pillow && p.State != SLEEP) p.Pillow = false;
            if (p.CopyName != null && p.State != IDLE) p.CopyName = null;
            if (p.Hole != null && p.State != ICEFISH) CloseHole(p);              // called away: the hole freezes over

            switch (p.State)
            {
                case OFF:
                    if (ticks >= shooUntil) Reset(p);
                    return;

                case TUG:          // position is driven by the rope (UpdateTug)
                    return;

                case HELD:
                {   // dangle from the cursor; remember how fast it is moving for the throw
                    var c = Zoom.CursorPos;
                    float nx = c.X - p.GrabDx, ny = c.Y - p.GrabDy;
                    p.Vx = p.Vx * 0.4f + (nx - p.X) * 0.6f;
                    p.Vy = p.Vy * 0.4f + (ny - p.Y) * 0.6f;
                    p.X = nx; p.Y = ny;
                    if (Math.Abs(c.X - p.Down.X) + Math.Abs(c.Y - p.Down.Y) > 5) p.Moved = true;
                    return;
                }

                case THROWN:
                {
                    if (p.Spin && p.Catcher == null && p.Vy > -1 && p.Tick % 5 == 0) FindCatcher(p);
                    p.Vy = Math.Min(p.Vy + 0.4f, 16f);
                    p.Vx *= 0.985f;
                    float nx = p.X + p.Vx;
                    if (nx < virt.Left + 20) { nx = virt.Left + 20; p.Vx = -p.Vx * 0.6f; }   // bounce off screen sides
                    if (nx > virt.Right - 20) { nx = virt.Right - 20; p.Vx = -p.Vx * 0.6f; }
                    p.X = nx;
                    float ny = p.Y + p.Vy;
                    if (!(p.Vy > 0 && TryLand(p, ny, p.AfterLand, p.AfterLand == FACEPLANT ? 60 : 50))) p.Y = ny;
                    if (p.Y > virt.Bottom + 300) Reset(p);
                    return;
                }

                case FLY:
                    p.X += p.Dir * (p.Shooed ? 9f : 4.5f);
                    if (p.Tick < 60) p.FlyBaseY -= 2.5f;   // climb after take-off
                    p.Y = p.FlyBaseY + (float)Math.Sin(p.Tick * 0.07) * 14f;
                    if (p.X < virt.Left - W || p.X > virt.Right + W)
                    {
                        if (ticks < shooUntil) p.State = OFF;    // stay away until the shoo wears off
                        else Reset(p);
                    }
                    return;

                case FALL:
                {
                    if (p.Umbrella)
                    {
                        p.Vy = Math.Min(p.Vy + 0.04f, 1.1f);                         // drift down slowly
                        p.X += (float)Math.Sin(p.Tick * 0.035) * 0.7f;               // and sway
                        p.X = Math.Max(virt.Left + 20, Math.Min(virt.Right - 20, p.X));
                    }
                    else p.Vy = Math.Min(p.Vy + 0.12f, 3.5f);
                    float ny = p.Y + p.Vy;
                    // umbrella: land gently and look around; otherwise: faceplant
                    if (!TryLand(p, ny, p.Umbrella ? LOOK : FACEPLANT, p.Umbrella ? 40 : 60)) p.Y = ny;
                    if (p.Y > virt.Bottom + 200) Reset(p);
                    return;
                }

                case RIDE:
                {   // standing on another penguin's head
                    var b = p.Base;
                    if (b == null || !penguins.Contains(b) || b.Rider != p || !CanCarry(b)) { StartFalling(p, false); return; }
                    p.X = b.X; p.Y = b.Y + b.HopOff - HeadOf(b);
                    if (p.Pest && p.Timer == 50 && b.State != SHAKEOFF)
                    {   // the one underneath has had enough
                        b.State = SHAKEOFF; b.Timer = 50; b.Tick = 0; b.HopOff = 0; b.HopV = 0;
                        Say(b, BubbleArt.Grr, 50);
                        p.Timer = 1000;
                    }
                    if (--p.Timer <= 0)
                    {   // hop off sideways
                        Detach(p);
                        p.State = THROWN; p.Tick = 0; p.Spin = false; p.AfterLand = LOOK;
                        p.Vx = p.Dir * 2.5f; p.Vy = -4.5f;
                    }
                    return;
                }

                case SUMMON:
                {   // called to an activity: flap over in an arc and land on the spot
                    float k = Math.Min(1f, p.Tick / (float)Math.Max(1, p.Timer));
                    float arc = Math.Min(110f, 30f + Math.Abs(p.TargetX - p.HopFromX) * 0.15f);
                    p.X = p.HopFromX + (p.TargetX - p.HopFromX) * k;
                    p.Y = p.HopFromY + (p.SummonY - p.HopFromY) * k - (float)Math.Sin(k * Math.PI) * arc;
                    p.Dir = p.TargetX >= p.HopFromX ? 1 : -1;
                    if (k >= 1f)
                    {
                        var onto = p.SummonOnto;
                        p.SummonOnto = null;
                        if (onto != null && penguins.Contains(onto) && !onto.OnFloor && onto.Surf != IntPtr.Zero)
                        {   // touch down on the window beside them
                            p.Y = onto.Y; p.OnFloor = false; p.Surf = onto.Surf;
                        }
                        else
                        {
                            int f = FloorAt((int)p.X);
                            p.Y = f != int.MinValue ? f : p.SummonY;
                            p.OnFloor = true; p.Surf = IntPtr.Zero;
                        }
                        p.Dir = p.FaceDir; p.State = p.NextState; p.Tick = 0;
                    }
                    return;
                }

                case HOPUP:
                {   // tower: arc up onto the head of whoever is on top
                    var onto = p.HopOnto;
                    if (onto == null || !penguins.Contains(onto) || onto.Rider != null || !CanCarry(onto))
                    { p.HopOnto = null; StartFalling(p, false); return; }
                    float k = Math.Min(1f, p.Tick / 28f);
                    float tx = onto.X, ty = onto.Y + onto.HopOff - HeadOf(onto);
                    p.X = p.HopFromX + (tx - p.HopFromX) * k;
                    p.Y = p.HopFromY + (ty - p.HopFromY) * k - (float)Math.Sin(k * Math.PI) * 30f;
                    if (k >= 1f)
                    {
                        p.State = RIDE; p.Base = onto; onto.Rider = p; p.HopOnto = null;
                        p.Timer = p.RideFor > 0 ? p.RideFor : 1000000;   // piggyback ride, or until the tower comes down
                        p.RideFor = 0; p.Tick = 0;
                    }
                    return;
                }

                case CLIMB:
                {
                    Track t;
                    if (!tracks.TryGetValue(p.Surf, out t)) { StartFalling(p, false); return; }
                    var r = t.R;
                    int edge = p.Dir > 0 ? r.Left : r.Right;
                    p.X = edge - p.Dir * 11;
                    p.Y -= 2f;
                    if (p.Y - 36 > r.Bottom) { StartFalling(p, false); return; }   // the window moved away
                    if (p.Y <= r.Top)
                    {   // made it: step onto the top
                        p.Y = r.Top; p.X = edge + p.Dir * 17;
                        if (StillSupported(p)) { p.State = LOOK; p.Timer = 30; p.Tick = 0; p.ClimbCool = 150; }
                        else StartFalling(p, false);
                    }
                    return;
                }
            }

            // Standing on something still?
            if (p.OnFloor)
            {
                int f = FloorAt(x);
                if (f == int.MinValue || f > y) { StartFalling(p, false); return; }
                if (f < y) p.Y = y = f;
            }
            else if (!StillSupported(p)) { StartFalling(p, false); return; }

            // Petting: rest the cursor on a calm penguin for ~1.5 s and it leans into it.
            bool calm = (p.State == WALK && p.HopOff == 0) || p.State == LOOK || p.State == CURIOUS;
            if (p.Hovered && calm && p.Cooldown == 0 && p.Job == null && p.Rider == null)
            {
                if (++p.PetTicks >= 45) { p.State = PET; p.Tick = 0; p.Timer = 25; p.GlareUntil = 0; Say(p, BubbleArt.Heart, 50); return; }
            }
            else if (p.State != PET) p.PetTicks = 0;

            switch (p.State)
            {
                case RACE:         // driven by UpdateRace
                    return;
                case TEASE:        // tongue out... then both burst out laughing
                    if (--p.Timer <= 0) { p.State = DANCE; p.Timer = 35; p.Tick = 0; Say(p, BubbleArt.Note, 40); }
                    return;
                case GG:
                case PHOTO:
                    p.Dir = p.FaceDir;
                    if (p.HopV != 0 || p.HopOff != 0)
                    {
                        p.HopOff += p.HopV; p.HopV += 0.25f;
                        if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; }
                    }
                    return;
                case MEET:         // driven by UpdateMeetings
                    if (!(p.Job is Meeting)) { p.Job = null; p.Pose = 0; p.State = LOOK; p.Timer = 30; p.Tick = 0; return; }
                    if (p.HopV != 0 || p.HopOff != 0)
                    {
                        p.HopOff += p.HopV; p.HopV += 0.3f;
                        if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; }
                    }
                    return;
                case GIG:          // driven by UpdateGigs: walk / slide to wherever it says, hop when told
                {
                    if (!(p.Job is Gig)) { p.Job = null; p.Pose = 0; p.State = LOOK; p.Timer = 30; p.Tick = 0; return; }
                    float gx = p.TargetX - p.X;
                    if (Math.Abs(gx) > 1.5f)
                    {
                        int d = gx > 0 ? 1 : -1;
                        p.Dir = d;
                        Move(p, Math.Min(Math.Abs(gx), p.GigV > 0 ? p.GigV : 0.9f));
                        if (p.Dir != d) { p.TargetX = p.X; p.Dir = d; }          // a wall or a gap: stop here
                    }
                    else if (p.FaceDir != 0) p.Dir = p.FaceDir;
                    float ground = -p.GigLift;
                    if (p.HopV != 0 || p.HopOff != ground)
                    {
                        p.HopOff += p.HopV; p.HopV += 0.3f;
                        if (p.HopOff >= ground && p.HopV >= 0) { p.HopOff = ground; p.HopV = 0; }
                    }
                    return;
                }
                case HUDDLE:
                {   // shuffle to my spot in the cluster
                    if (p.Tick == 1) p.Shiver = 40 + rnd.Next(40);                  // just arrived out of the cold: brrr
                    float gx = p.TargetX - p.X;
                    if (Math.Abs(gx) > 1.5f) { p.Dir = gx > 0 ? 1 : -1; Move(p, Math.Min(Math.Abs(gx), 0.7f)); }
                    else { p.Dir = p.FaceDir; if (p.Shiver > 0) p.Shiver--; }
                    if (p.HopV != 0 || p.HopOff != 0)
                    {   // Pip popping up for a look / shaking off the snow
                        p.HopOff += p.HopV; p.HopV += 0.3f;
                        if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; }
                    }
                    var hn = p.Job as Huddle;
                    if (hn != null && hn.Napper == p && p.Tick % 120 == 60) Say(p, BubbleArt.Zzz, 60);
                    return;
                }
                case BED:
                    p.Dir = p.FaceDir;
                    if (p.Tick % 260 == 130 && rnd.Next(3) == 0) Say(p, BubbleArt.Zzz, 70);
                    return;
                case TUCK:         // Waddles tucks Pip in, then lies down too
                    p.Dir = p.FaceDir;
                    if (p.Tick == 1) { p.Timer = 90; Say(p, BubbleArt.Heart, 60); }
                    if (--p.Timer <= 0) { p.State = BED; p.Tick = 0; Say(p, BubbleArt.Zzz, 60); }
                    return;
                case GOGGLE:       // Puddle: goggles down... crouch... go!
                    if (p.Tick == 14) p.GogglesUntil = ticks + 400;
                    if (--p.Timer <= 0) { p.State = SLIDE; p.Tick = 0; OnSlide(p); }
                    return;
                case HATFIX:       // Wobble: hat's gone wonky... push it back on
                    if (p.Tick == 1) Say(p, BubbleArt.Question, 40);
                    if (p.Tick == 40) p.HatAskew = false;
                    if (p.Tick == 54) Say(p, BubbleArt.Note, 40);                       // there we go
                    if (p.Tick >= 72)
                    {   // ...and maybe fix the wall that did it
                        p.Tick = 0;
                        if (p.FixWall && p.Job == null && rnd.Next(100) < 60) { p.State = REPAIR; p.Dir = p.FaceDir; }
                        else p.State = WALK;
                        p.FixWall = false;
                    }
                    return;
                case SLEEPWALK:    // Pebble, fast asleep, shuffling along with his flippers out
                {
                    if (p.Tick % 110 == 30) Say(p, BubbleArt.Zzz, 60);
                    int dir0 = p.Dir;
                    Move(p, 0.55f);
                    if (p.State != SLEEPWALK) return;                                     // wandered off an edge
                    bool bumped = p.Dir != dir0;                                          // walked into a wall
                    if (!bumped)
                        foreach (var q in penguins)
                            if (q != p && Math.Abs(q.Y - p.Y) <= 1 && (q.X - p.X) * p.Dir > 0 && Math.Abs(q.X - p.X) < 22) { bumped = true; break; }
                    if (bumped) { p.State = LOOK; p.Timer = 60; p.Tick = 0; Say(p, BubbleArt.Bang, 45); return; }   // huh?! where am I?
                    if (--p.Timer <= 0) { p.State = SLEEP; p.Timer = 200; p.Tick = 0; }  // settles down for a proper nap
                    return;
                }
                case LISTEN:       // Ziggy, nodding along to his headphones
                    if (p.Tick % 70 == 35) Say(p, (p.Tick / 70) % 2 == 0 ? BubbleArt.Phones : BubbleArt.Note, 40);
                    if (--p.Timer <= 0) { p.State = WALK; p.Tick = 0; }
                    return;
                case IDLE:         // each one's own way of passing the time
                    if (p.Me.Small && p.CopyName == null && p.Tick % 20 == 1 && p.HopOff == 0) p.HopV = -2.6f;
                    if (p.HopV != 0 || p.HopOff != 0)
                    {
                        p.HopOff += p.HopV; p.HopV += 0.3f;
                        if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; }
                    }
                    if (IdleName(p) == "Waddles" && p.Tick % 60 == 10) Say(p, BubbleArt.Note, 40);   // humming
                    if (IdleName(p) == "Pebble" && p.Tick % 70 == 55) Say(p, BubbleArt.Bang, 22);    // ...jerks awake
                    if (IdleName(p) == "Bolt" && p.Tick % 18 == 1 && p.HopOff == 0) p.HopV = -2.4f;  // star jumps
                    if (IdleName(p) == "Mochi" && p.Tick == 2) Say(p, BubbleArt.Fish, 45);           // snack time
                    if (IdleName(p) == "Juniper" && p.Tick % 80 == 40) Say(p, BubbleArt.Heart, 35);
                    if (--p.Timer <= 0 && p.HopOff == 0)
                    {
                        p.Tick = 0;
                        if (p.Me.Accessory == Art.HardHat && rnd.Next(2) == 0)
                        { p.State = FACEPLANT; p.Timer = 45; Say(p, BubbleArt.Bang, 40); }       // wobbled right over
                        else p.State = WALK;
                    }
                    return;
                case PILLOW:       // Pebble: fluff, fluff... turn round, turn round again... and down he goes
                    p.Job = null;
                    if (p.Tick == 1)
                    {
                        p.Dir = p.FaceDir;
                        Say(p, BubbleArt.Pillow, 60);
                        var wd = Core("Waddles");
                        if (wd != null && wd != p && SameFloor(wd, p) && Math.Abs(wd.X - p.X) < 60 && wd.State != SLEEP) Say(wd, BubbleArt.Heart, 45);
                    }
                    if (p.Tick == 58 || p.Tick == 74) p.Dir = -p.Dir;
                    if (p.Tick >= 92) { p.State = SLEEP; p.Pillow = true; p.Timer = 300 + rnd.Next(250); p.Tick = 0; Say(p, BubbleArt.Zzz, 70); }
                    return;
                case WARMUP:       // Bolt: lunges, star jumps, a flex... and he's off like a shot
                {
                    p.Job = null;
                    int t = ++p.HabitT;
                    if (p.HabitPhase == 1) { CopyBolt(p, t); return; }
                    if (t == 60) Copycat(p);
                    if (t == 1) Say(p, BubbleArt.Bang, 40);
                    if (p.HopV != 0 || p.HopOff < 0) { p.HopOff += p.HopV; p.HopV += 0.3f; if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; } }
                    if (t >= 100 && t < 180 && t % 20 == 0 && p.HopOff == 0) p.HopV = -3.2f;              // star jumps
                    if (t == 186) { Say(p, BubbleArt.Star, 50); Feel(p, Art.Grin, 80); Witness(4, p.X); }
                    if (t > 250)
                    {   // sprint!
                        Move(p, p.Speed + 2.6f);
                        if (p.State != WARMUP) return;
                        if (t > 340) EndHabit(p);
                    }
                    return;
                }
                case ANGEL:        // Pearl: flops back in the snow, flap flap flap, up again... then a curtsy for you
                {
                    p.Job = null;
                    int t = ++p.HabitT;
                    if (p.HabitPhase == 1) { SecondAngel(p, t); return; }
                    if (t == 25) AngelCompany(p);
                    if (t == 1) Say(p, BubbleArt.Bang, 35);
                    if (t == 60) Say(p, BubbleArt.Hearts, 50);
                    if (t == 165)
                    {   // her angel stays printed in the snow for a while
                        int until = ticks + 1500;
                        Place(aAngel, PropArt.AngelW, PropArt.AngelH, p.X, (int)p.Y, null, delegate { return ticks < until; }, false, false, 90);
                    }
                    if (t == 185) { p.Dir = Zoom.CursorPos.X >= p.X ? 1 : -1; Say(p, BubbleArt.Heart, 45); Feel(p, Art.Happy, 70); }
                    if (t > 250) EndHabit(p);
                    return;
                }
                case FORAGE:       // Mochi: *sniff*... a snack, somewhere? Follow the nose, dig... a fish! Eat it, pat the tummy, nap.
                {
                    p.Job = null;
                    int t = ++p.HabitT;
                    switch (p.HabitPhase)
                    {
                        case 0:
                            if (t == 1) Say(p, BubbleArt.Question, 45);
                            if (t >= 70)
                            {   // that way!
                                var wa = WorkAreaAt(p.X);
                                int dir = rnd.Next(2) == 0 ? 1 : -1;
                                float to = p.X + dir * (60 + rnd.Next(110));
                                if (to < wa.Left + 40 || to > wa.Right - 40) to = p.X - dir * (60 + rnd.Next(110));
                                p.TargetX = Clamp(to, wa.Left + 40, wa.Right - 40);
                                p.HabitPhase = 1; p.HabitT = 0;
                                Say(p, BubbleArt.Fish, 40);
                            }
                            break;
                        case 1:
                            if (Math.Abs(p.TargetX - p.X) > 1.5f && t < 400)
                            {
                                p.Dir = p.TargetX >= p.X ? 1 : -1;
                                Move(p, Math.Min(0.9f, Math.Abs(p.TargetX - p.X)));
                                if (p.State != FORAGE) return;
                            }
                            else { p.HabitPhase = 2; p.HabitT = 0; }
                            break;
                        case 2:
                            if (t % 20 == 5) Flakes(p.X + p.Dir * 10, p.Y - 4, 2);
                            if (t >= 90)
                            {
                                p.HabitT = 0;
                                if (rnd.Next(100) < 65) { p.HabitPhase = 3; Say(p, BubbleArt.Fish, 50); Feel(p, Art.Bright, 90); FishCompany(p); }
                                else { p.HabitPhase = 7; Say(p, BubbleArt.Cloud, 50); }
                            }
                            break;
                        case 3: if (t >= 55) { p.HabitPhase = 4; p.HabitT = 0; } break;                    // look what I found!
                        case 4: if (t >= 140) { p.HabitPhase = 5; p.HabitT = 0; Say(p, BubbleArt.Heart, 45); Feel(p, Art.Blush, 120); Witness(7, p.X); } break;   // nom
                        case 5: if (t >= 90) { p.HabitPhase = 6; p.HabitT = 0; Say(p, BubbleArt.Zzz, 70); } break;   // pat pat
                        case 6: if (t >= 220) EndHabit(p); break;                                           // a food nap
                        case 8:                                                                             // company's coming
                        {
                            var bu = p.Buddy;
                            if (bu != null) p.Dir = bu.X >= p.X ? 1 : -1;
                            if (bu != null && bu.State == SHARE) { p.HabitPhase = 4; p.HabitT = 0; Say(p, BubbleArt.Heart, 45); Feel(p, Art.Soft, 150); }
                            else if (bu != null && bu.State == SNATCH) { p.HabitPhase = 9; p.HabitT = 0; Say(p, BubbleArt.Bang, 40); Feel(p, Art.Surprised, 50); }
                            else if (bu == null || bu.State != GOTO || t > 400) { p.HabitPhase = 4; p.HabitT = 0; }
                            break;
                        }
                        case 9:                                                                             // HEY! that was mine
                            if (t > 40 && t < 110 && p.Buddy != null)
                            {
                                p.Dir = p.Buddy.X >= p.X ? 1 : -1;
                                if (Math.Abs(p.Buddy.X - p.X) > 20) { Move(p, 1.1f); if (p.State != FORAGE) return; }
                            }
                            if (t == 50) Feel(p, Art.Grumpy, 200);
                            if (t == 115) Say(p, BubbleArt.Grr, 50);
                            if (t >= 170) { p.Buddy = null; EndHabit(p); }
                            break;
                        default: if (t >= 70) EndHabit(p); break;                                           // nothing there
                    }
                    return;
                }
                case RINK:         // Puddle: polishes a little patch of ice, skates on it, a spin, a bow... and the pose
                {
                    p.Job = null;
                    int t = ++p.HabitT;
                    float c = p.TargetX;
                    if (t == 1)
                    {
                        var wa = WorkAreaAt(p.X);
                        p.TargetX = c = Clamp(p.X, wa.Left + 60, wa.Right - 60);
                        Say(p, BubbleArt.Star, 40);
                    }
                    if (t < 150 || (t >= 170 && t < 330))
                    {   // back and forth across the patch: buffing it on her belly, then skating
                        if (p.X > c + 24) p.Dir = -1; else if (p.X < c - 24) p.Dir = 1;
                        Move(p, t < 150 ? 2.2f : 1.5f);
                        if (p.State != RINK) return;
                    }
                    if (t == 60)
                    {   // the patch is there now (not for long)
                        iceX = c; iceY = (int)p.Y; iceUntil = ticks + 900; iceSlipped = false;
                        int until = iceUntil;
                        Place(aIce, PropArt.IceW, PropArt.IceH, c, (int)p.Y + 2, null, delegate { return ticks < until; }, false, false, 90);
                    }
                    if (t == 155) { p.GogglesUntil = ticks + 220; Feel(p, Art.Determined, 170); }
                    if (t == 220) Witness(5, p.X);
                    if (t == 330) { Say(p, BubbleArt.Star, 40); Feel(p, Art.Grin, 90); }
                    if (t >= 330 && t < 372 && t % 4 == 0) p.Dir = -p.Dir;                        // spin!
                    if (t == 372) { p.Dir = Zoom.CursorPos.X >= p.X ? 1 : -1; Feel(p, Art.Happy, 80); }
                    if (t > 412) { EndHabit(p); if (p.State == WALK) ShowOff(p); }
                    return;
                }
                case COURSE:       // Bubbles: spyglass, map, "THAT way!"... the map was upside down. About turn.
                {
                    p.Job = null;
                    int t = ++p.HabitT;
                    if (p.HabitPhase == 1) { FirstMate(p, t); return; }
                    if (t == 1) Feel(p, Art.Determined, 150);
                    if (t == 75) p.Dir = -p.Dir;                                                    // ...and the other way
                    if (t == 40 || t == 110) Spot(p, t == 40 ? 2 : 4);
                    if (t == 160) Say(p, BubbleArt.Question, 45);
                    if (t == 230)
                    {   // that way! (whichever way there's more room)
                        var wa = WorkAreaAt(p.X);
                        p.Dir = p.X - wa.Left > wa.Right - p.X ? -1 : 1;
                        Say(p, BubbleArt.Bang, 40); Feel(p, Art.Determined, 260);
                    }
                    if (t == 236) FallIn(p);
                    if ((t >= 255 && t < 415) || (t >= 500 && t < 600))
                    {
                        Move(p, p.Speed + (t < 415 ? 0.5f : 0.9f));
                        if (p.State != COURSE) return;
                    }
                    if (t == 420) { Say(p, BubbleArt.Question, 50); Feel(p, Art.Worried, 70); Witness(1, p.X); }
                    if (t == 480) { Say(p, BubbleArt.Bang, 40); Feel(p, Art.Blush, 120); }          // ...oh. It was upside down.
                    if (t == 500) p.Dir = -p.Dir;                                                    // about turn!
                    if (t == 600) Feel(p, Art.Smug, 90);                                             // as planned, obviously
                    if (t > 645) EndHabit(p);
                    return;
                }
                case COCOA:        // Juniper: a pot of cocoa, mugs for whoever's near... (her guests: HabitPhase 1)
                {
                    p.Job = null;
                    int t = ++p.HabitT;
                    if (p.HabitPhase == 1) { CocoaGuest(p, t); return; }
                    if (t == 1)
                    {
                        Say(p, BubbleArt.Heart, 40); Feel(p, Art.Soft, 200);
                        cocoaLeft = 0;
                        var jp = p;
                        Place(aTray, PropArt.TrayW, PropArt.TrayH, p.X + p.Dir * 24, (int)p.Y, delegate { return Math.Max(0, Math.Min(4, cocoaLeft)); },
                              delegate { return jp.State == COCOA && jp.HabitPhase == 0; }, false, false, 30);
                    }
                    if (t >= 10 && t < 110 && t % 22 == 0 && cocoaLeft < 4) cocoaLeft++;              // pour, pour...
                    if (t % 18 == 0 && t < 400 && cocoaLeft > 0) SpawnFloaty(3, p.X + p.Dir * 24 + (float)(rnd.NextDouble() * 12 - 6), p.Y - 10, 0, -0.35f, 0, 45, 40);
                    if (t == 110)
                    {   // and one for each of you
                        cocoaLeft--;                                                                   // (hers)
                        int n = InviteCocoa(p);
                        Say(p, n > 0 ? BubbleArt.Hearts : BubbleArt.Note, 45);
                        if (n > 0) Witness(10, p.X);
                    }
                    if ((t > 300 && !penguins.Exists(q => q.State == COCOA && q.HabitPhase == 1 && q.Buddy == p)) || t > 800) { Feel(p, Art.Soft, 1500); EndHabit(p); }
                    return;
                }
                case SKETCH:       // Doodle: draws what she just saw... then holds it up for you
                {
                    p.Job = null;
                    int t = ++p.HabitT;
                    if (t == 1)
                    {
                        p.Dir = p.TargetX >= p.X ? 1 : -1;
                        Say(p, BubbleArt.Bang, 35); Feel(p, Art.Bright, 60);
                    }
                    if (t == 240)
                    {   // held up high for you to see
                        var dp = p; int pg = p.Timer;
                        Hold(p, aPage, PropArt.PageW, PropArt.PageH, 0, 50, delegate { return pg; }, delegate { return dp.State == SKETCH; });
                    }
                    if (t == 150) Feel(p, Art.Determined, 80);
                    if (t == 236) { Say(p, BubbleArt.Star, 45); Feel(p, Art.Smug, 160); }
                    if (t > 380)
                    {
                        sketchbook.Remove(p.Timer); sketchbook.Insert(0, p.Timer);
                        if (sketchbook.Count > 6) sketchbook.RemoveAt(6);
                        EndHabit(p);
                    }
                    return;
                }
                case SHARE:        // came for Mochi's fish: sit down beside her, half each
                {
                    p.Job = null;
                    int t = ++p.HabitT;
                    if (t == 1) { Say(p, BubbleArt.Hearts, 45); Feel(p, Art.Happy, 200); }
                    if (t == 150) Say(p, BubbleArt.Heart, 40);
                    if (t > 170) EndHabit(p);
                    return;
                }
                case SNATCH:       // Ziggy: grabs Mochi's fish, belly-slides off with it, eats it somewhere smug
                {
                    p.Job = null;
                    int t = ++p.HabitT;
                    if (t == 1) { Say(p, BubbleArt.Star, 45); Feel(p, Art.Smug, 300); Nudge(1); }
                    if (p.HabitPhase == 0 && t == 24) Witness(2, p.X);
                    if (p.HabitPhase == 0 && t == 24 && p.Buddy != null) { p.Dir = p.Buddy.X >= p.X ? -1 : 1; p.SlideV = 4.2f; }
                    if (p.HabitPhase == 0 && t > 24 && p.SlideV > 0)
                    {
                        Move(p, p.SlideV);
                        if (p.State != SNATCH) return;
                        p.SlideV -= 0.05f;
                        if (p.SlideV < 0.5f) { p.SlideV = 0; p.HabitPhase = 1; p.HabitT = 0; }
                    }
                    if (p.HabitPhase == 1 && t >= 130) { p.Buddy = null; EndHabit(p); }
                    return;
                }
                case GRUMP:        // Pebble, not a morning penguin: a big yawn, then a slow, grumpy shuffle
                    if (p.Tick > 40) { Move(p, 0.5f); if (p.State != GRUMP) return; }
                    if (p.Tick % 100 == 70) Say(p, BubbleArt.Cloud, 45);
                    if (--p.Timer <= 0) { p.State = WALK; p.Tick = 0; }
                    return;
                case SCARF:        // Waddles wraps her scarf round Pip (or Pip hands it back)
                {
                    var o = p.Job as Penguin;
                    p.Dir = p.FaceDir;
                    if (p.Tick == 1)
                    {
                        if (o == null || Math.Abs(o.X - p.X) > 60 || Math.Abs(o.Y - p.Y) > 1 || o.Job != null || !(o.State == HOLD || o.State == LOOK || o.State == WALK))
                        { p.Job = null; p.State = LOOK; p.Timer = 30; p.Tick = 0; Puzzled(p); return; }
                        o.State = HOLD; o.Tick = 0; o.Timer = 85; o.Buddy = null; o.HoldPet = true; o.FaceDir = o.Dir = p.X >= o.X ? 1 : -1;
                    }
                    if (p.Tick == 45) { scarfOnPip = !scarfOnPip; scarfSince = ticks; Say(p, BubbleArt.Heart, 50); if (o != null) Say(o, BubbleArt.Hearts, 55); }
                    if (p.Tick >= 75) { p.Job = null; p.State = WALK; p.Tick = 0; p.BumpCool = 200; }
                    return;
                }
                case HOLD:         // waiting for someone who's on the way over
                    p.Dir = p.FaceDir;
                    if (p.Buddy != null && p.Tick % 20 == 0) p.FaceDir = p.Buddy.X >= p.X ? 1 : -1;
                    if (--p.Timer <= 0)
                    {
                        p.Buddy = null; p.HoldPet = false; p.Tick = 0;
                        if (p.Visits != null) { NextVisit(p); return; }
                        p.State = WALK;
                    }
                    return;
                case VISIT:        // Waddles arrives: a high five, a hug for her best friend, a fond look at a sleeper
                {
                    var q = p.Job as Penguin;
                    p.Job = null; p.Tick = 0;
                    if (q == null || Math.Abs(q.X - p.X) > 70 || Math.Abs(q.Y - p.Y) > 1 || q.Job != null) { NextVisit(p); return; }
                    if (q.State == SLEEP)
                    {   // shh
                        p.State = HOLD; p.FaceDir = p.Dir = q.X >= p.X ? 1 : -1; p.Timer = 45; p.HoldPet = false; p.Buddy = null;
                        Say(p, BubbleArt.Heart, 40);
                        return;
                    }
                    if (!(q.State == HOLD || q.State == WALK || q.State == LOOK || q.State == IDLE)) { NextVisit(p); return; }
                    q.Buddy = null; q.HoldPet = false;
                    if (Friends(p, q) && !q.Me.Small)
                    {   // best friends: a flipper-bump and hearts
                        foreach (var r in new[] { p, q })
                        {
                            var other = r == p ? q : p;
                            r.State = SHAKEHANDS; r.Tick = 0; r.Timer = 60; r.Dir = other.X >= r.X ? 1 : -1;
                        }
                    }
                    else HighFive(p, q);
                    return;
                }
                case REPAIR:       // Wobble and his wrench: clank, clank... (and now and then, ow)
                    p.Dir = p.FaceDir; p.Job = null;
                    if (p.Tick == 1)
                    {
                        p.Timer = 110 + rnd.Next(60); Say(p, BubbleArt.Wrench, 50);
                        var wk = p;
                        if (p.OnFloor) Place(aTools, PropArt.ToolW, PropArt.ToolH, p.X - p.FaceDir * 18, (int)p.Y, null,
                                             delegate { return wk.State == REPAIR || (wk.State == DAZED && wk.Job == null); }, false, p.FaceDir < 0);
                    }
                    if (p.Tick == 60 && rnd.Next(4) == 0)
                    { p.State = DAZED; p.Timer = 50; p.Tick = 0; if (p.Me.Accessory == Art.HardHat) p.HatAskew = true; Say(p, BubbleArt.Bang, 40); return; }   // whacked himself
                    if (--p.Timer <= 0) { p.State = WALK; p.Tick = 0; p.Dir = -p.Dir; Say(p, BubbleArt.Note, 40); }   // good as new
                    return;
                case SHOWOFF:      // Puddle: a twirl... and ta-da!
                    if (p.Tick == 34) Say(p, BubbleArt.Star, 50);
                    if (--p.Timer <= 0) { p.State = WALK; p.Tick = 0; p.Dir = p.FaceDir; }
                    return;
                case CLAP:         // Wobble cheering on his hero
                    p.Dir = p.FaceDir;
                    if (p.Tick % 22 == 5 && p.HopOff == 0) p.HopV = -2.8f;
                    if (p.HopV != 0 || p.HopOff != 0)
                    {
                        p.HopOff += p.HopV; p.HopV += 0.3f;
                        if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; }
                    }
                    if (p.Tick == 36) Say(p, BubbleArt.Heart, 45);
                    if (--p.Timer <= 0 && p.HopOff == 0) { p.State = WALK; p.Tick = 0; }
                    return;
                case ATTN:         // standing to attention for Ziggy
                    if (inspect == null || p.Job != inspect) { p.Job = null; p.Attn = 0; p.State = WALK; p.Tick = 0; return; }
                    p.Dir = p.FaceDir;
                    if (p.HopV != 0 || p.HopOff != 0)
                    {
                        p.HopOff += p.HopV; p.HopV += 0.3f;
                        if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; }
                    }
                    return;
                case INSPECT:      // Ziggy, moved along the line by UpdateInspect
                    if (inspect == null || p.Job != inspect) { p.Job = null; p.Attn = 0; p.State = WALK; p.Tick = 0; }
                    return;
                case CHECKPIP:     // Ziggy checks on his little brother: a pat on the head (or he keeps watch, if Pip's asleep)
                {
                    var pip = p.Job as Penguin;
                    p.Dir = p.FaceDir;
                    if (p.Tick == 1)
                    {
                        if (pip == null || Math.Abs(pip.X - p.X) > 60 || Math.Abs(pip.Y - p.Y) > 1 || pip.Job != null)
                        { p.Job = null; p.State = LOOK; p.Timer = 30; p.Tick = 0; Puzzled(p); return; }
                        if (pip.State == SLEEP) { p.State = GUARD; p.Tick = 0; Say(p, BubbleArt.Heart, 50); return; }   // fast asleep: keep watch
                        pip.State = HOLD; pip.Tick = 0; pip.Timer = 80; pip.Buddy = null; pip.HoldPet = true; pip.FaceDir = pip.Dir = p.X >= pip.X ? 1 : -1;
                    }
                    if (p.Tick == 28 && pip != null) Say(pip, BubbleArt.Heart, 50);
                    if (p.Tick >= 64)
                    {
                        p.Job = null; p.State = WALK; p.Tick = 0;
                        Say(p, BubbleArt.Note, 40);
                        if (pip != null && pip.State == HOLD) { pip.State = LOOK; pip.Timer = 20; pip.HoldPet = false; }
                        if (rnd.Next(100) < 40) TryPiggyback();                  // hop on!
                    }
                    return;
                }
                case SNEAK:        // Pip tiptoes up behind Ziggy... BOO!
                {
                    var z = p.Job as Penguin;
                    if (z == null || z.Job != null || Math.Abs(z.Y - p.Y) > 1 || z.State != LISTEN)
                    { p.Job = null; p.Attn = 0; p.Timer = 30; p.State = LOOK; p.Tick = 0; Puzzled(p); return; }
                    int side = p.X < z.X ? -1 : 1;
                    if (p.Timer > 0)
                    {   // frozen mid-step, all innocent... and he goes back to his music
                        if (--p.Timer == 0) z.Dir = -side;
                        return;
                    }
                    float gx = z.X + side * 18 - p.X;
                    if (Math.Abs(gx) > 2)
                    {
                        if (p.Attn < 1 && Math.Abs(gx) < 220 && Math.Abs(gx) > 60 && rnd.Next(80) == 0)
                        {   // Ziggy glances round: freeze!
                            p.Attn++; p.Timer = 45; z.Dir = side;
                            Say(z, BubbleArt.Question, 35); Say(p, BubbleArt.Note, 35);
                            return;
                        }
                        p.Dir = gx > 0 ? 1 : -1;
                        Move(p, 0.8f);
                        return;
                    }
                    p.Job = null; p.Attn = 0; p.Tick = 0;
                    p.State = DANCE; p.Timer = 70; p.Dir = -side; Say(p, BubbleArt.Bang, 40);   // BOO!
                    z.State = STARTLE; z.Tick = 0; z.Timer = 75; z.HopV = -5.5f; z.Dir = side; Say(z, BubbleArt.Bang, 45);
                    return;
                }
                case HUG:          // cuddled in: swaying together, squeezing tight now and then
                {
                    p.Dir = p.FaceDir;
                    var h = p.Job as Hug;
                    if (h == null || (h != hug && h != fHug)) { p.Job = null; p.State = LOOK; p.Timer = 30; p.Tick = 0; p.HopOff = 0; p.HopV = 0; return; }
                    if (p.Tick == 1) p.HopV = -2.6f;                                          // a hop into the hug
                    if (p.Me.Small && p.Tick % 55 == 30 && p.HopOff == 0) p.HopV = -3.4f;      // Pip, bouncing to see over everyone
                    if (p.HopV != 0 || p.HopOff != 0)
                    {
                        p.HopOff += p.HopV; p.HopV += 0.3f;
                        if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; }
                    }
                    if (p.HopOff == 0) p.X = p.TargetX + p.FaceDir * (h.Squeeze > 0 ? 4f : 0f);  // squeeze in tight
                    if (p.HugNap && p.Tick % 120 == 60) Say(p, BubbleArt.Zzz, 55);
                    return;
                }
                case ICEFISH:      // chip a hole, sit, wait... a bite!
                    p.Dir = p.FaceDir;
                    p.FishT++;
                    switch (p.FishPhase)
                    {
                        case 0:    // chipping the hole
                            if (p.FishT == 1) Say(p, BubbleArt.Fish, 50);
                            if (p.FishT >= 45) { p.FishPhase = 1; p.FishT = 0; }
                            break;
                        case 1:    // waiting...
                        {
                            if (p.Name == "Pebble" && !p.FishNap && p.FishT == 100 && rnd.Next(100) < 60) { p.FishNap = true; Say(p, BubbleArt.Zzz, 60); }
                            if (p.FishNap && p.FishT % 160 == 0) Say(p, BubbleArt.Zzz, 60);
                            if (p.Me.Leader && p.FishT == 150) Say(p, BubbleArt.Grr, 40);            // come ON
                            int odds = p.Me.SlideMin >= 7f ? 110 : 240;                               // Puddle's a natural
                            if (p.FishT > 80 && rnd.Next(odds) == 0)
                            {
                                p.FishPhase = 2; p.FishT = 0;
                                Say(p, BubbleArt.Bang, 35);
                                if (p.FishNap) { p.FishNap = false; }                                   // jolted awake
                            }
                            else if (--p.Timer <= 0) { EndFishing(p, p.Catches > 0); return; }
                            break;
                        }
                        case 2:    // a bite: tug, tug!
                            if (p.FishT == 20 && p.Me.Accessory == Art.HardHat && rnd.Next(100) < 35)
                            {   // it's a big one... and it pulls Wobble flat on his face
                                EndFishing(p, false);
                                p.State = FACEPLANT; p.Timer = 50; p.Tick = 0;
                                Say(p, BubbleArt.Bang, 40);
                                return;
                            }
                            if (p.FishT >= 36)
                            {
                                p.FishT = 0;
                                if (rnd.Next(100) < 62)
                                {   // got one!
                                    p.FishPhase = 3; p.Catches++;
                                    Say(p, p.Name == "Waddles" ? BubbleArt.Hearts : BubbleArt.Heart, 50);
                                    foreach (var q in penguins)
                                        if (q.State == FISHWATCH && q.Job == p) { q.HopV = -3.6f; Say(q, BubbleArt.Bang, 35); }   // yay!
                                }
                                else if (p.Me.Leader) { Say(p, BubbleArt.Grr, 45); EndFishing(p, false); return; }   // Ziggy gives up
                                else { p.FishPhase = 1; Say(p, BubbleArt.Question, 40); }                        // it got away
                            }
                            break;
                        case 3:    // hold it up... then eat it
                            if (p.FishT >= 115)
                            {
                                p.FishPhase = 1; p.FishT = 0;
                                if (p.Catches >= 2) { EndFishing(p, true); return; }
                            }
                            break;
                    }
                    return;
                case FISHWATCH:    // sat beside the one fishing, watching the hole
                {
                    var f = p.Job as Penguin;
                    if (f == null || f.State != ICEFISH) { p.Job = null; p.State = WALK; p.Tick = 0; p.HopOff = 0; p.HopV = 0; return; }
                    p.Dir = p.FaceDir;
                    if (p.HopV != 0 || p.HopOff != 0)
                    {
                        p.HopOff += p.HopV; p.HopV += 0.3f;
                        if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; }
                    }
                    return;
                }
                case STARTLE:      // Ziggy jumps out of his skin... then laughs it off
                    if (p.HopV != 0 || p.HopOff != 0)
                    {
                        p.HopOff += p.HopV; p.HopV += 0.35f;
                        if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; }
                    }
                    if (p.Tick == 40) Say(p, BubbleArt.Note, 40);
                    if (--p.Timer <= 0 && p.HopOff == 0) { p.State = DANCE; p.Timer = 40; p.Tick = 0; }
                    return;
                case GROOVE:       // dancing to your music (hops come from the beat)
                    if (!music) { p.State = LOOK; p.Timer = 30; p.Tick = 0; p.HopOff = 0; p.HopV = 0; return; }
                    if (p.HopV != 0 || p.HopOff != 0)
                    {
                        p.HopOff += p.HopV; p.HopV += 0.45f;
                        if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; }
                    }
                    return;
                case POSE:         // say cheese!
                    if (p.Me.Small && p.Tick == 4) p.HopV = -4f;
                    if (p.HopV != 0 || p.HopOff != 0)
                    {
                        p.HopOff += p.HopV; p.HopV += 0.3f;
                        if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; }
                    }
                    if (--p.Timer <= 0 && p.HopOff == 0) { p.State = LOOK; p.Timer = 20; p.Tick = 0; }
                    return;
                case PEEK:         // what's this new window?
                    p.Dir = p.FaceDir;
                    if (p.Tick == 1) { p.Timer = 85; Say(p, BubbleArt.Question, 45); }
                    if (p.Tick == 50) Say(p, rnd.Next(2) == 0 ? BubbleArt.Bang : BubbleArt.Heart, 40);
                    if (--p.Timer <= 0) { p.Job = null; p.State = LOOK; p.Timer = 30; p.Tick = 0; }
                    return;
                case MOVIE:
                    p.Dir = p.FaceDir;
                    if (p.HopV != 0 || p.HopOff != 0)
                    {
                        p.HopOff += p.HopV; p.HopV += 0.3f;
                        if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; }
                    }
                    return;
                case DINE:         // driven by UpdateDinner
                case COOK:
                    p.Dir = p.FaceDir;
                    return;
                case BEDGUARD:     // Ziggy keeps watch for a while... then dozes off too
                    if (p.Tick == 1) p.Timer = 330;
                    if (p.Tick % 60 == 0) p.Dir = -p.Dir;
                    if (--p.Timer <= 0) { p.State = BED; p.Tick = 0; Say(p, BubbleArt.Zzz, 60); }
                    return;
                case GUARD:
                {   // stand by sleeping Pip, keeping a lookout
                    var pip = p.Job as Penguin;
                    if (pip == null || pip.State != SLEEP) { p.Job = null; p.State = LOOK; p.Timer = 30; p.Tick = 0; return; }
                    if (p.Tick % 60 == 0) p.Dir = -p.Dir;
                    return;
                }
                case JEALOUS:
                {   // glare at the one getting all the attention
                    var c = p.Job as Penguin;
                    if (c == null || c.State != PET) { p.Job = null; Sulk(p, c != null && c.X >= p.X ? -1 : 1, c); return; }
                    p.Dir = c.X >= p.X ? 1 : -1;
                    if (p.Tick % 70 == 0) Say(p, BubbleArt.Grr, 45);
                    if (p.Tick % 90 == 45 && Math.Abs(c.X - p.X) > 16) p.X += p.Dir * 8;   // squeeze in closer
                    return;
                }
                case CHEER:
                {   // hop and wave for a friend in the race
                    var rc = race;
                    if (rc == null || p.Job != rc) { p.Job = null; p.State = LOOK; p.Timer = 30; p.HopOff = 0; p.HopV = 0; return; }
                    var who = Math.Abs(rc.A.X - p.X) < Math.Abs(rc.B.X - p.X) ? rc.A : rc.B;
                    p.Dir = who.X >= p.X ? 1 : -1;
                    if (p.HopV == 0 && p.HopOff == 0 && rnd.Next(25) == 0) p.HopV = -3f;
                    if (p.HopV != 0 || p.HopOff != 0)
                    {
                        p.HopOff += p.HopV; p.HopV += 0.25f;
                        if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; }
                    }
                    return;
                }
                case STARE:
                {   // eyes locked... whoever blinks first loses
                    var o = p.Buddy;
                    if (o == null || (o.State != STARE && o.State != BLINK && o.State != SULK))
                    { p.Buddy = null; p.State = WALK; p.Tick = 0; p.BumpCool = 200; return; }
                    p.Dir = o.X >= p.X ? 1 : -1;
                    if (--p.Timer <= 0)
                    {
                        p.Buddy = null; p.Tick = 0;
                        if (o.State == STARE) { p.State = BLINK; p.Timer = 18; p.MakeUpWith = o; }     // blinked!
                        else { p.State = DANCE; p.Timer = 50; Say(p, BubbleArt.Note); p.BumpCool = 200; }
                    }
                    return;
                }
                case BLINK:
                    if (--p.Timer <= 0) { Sulk(p, -p.Dir, p.MakeUpWith); p.BumpCool = 200; }
                    return;
                case SULK:
                    Move(p, 0.55f);
                    if (p.State == SULK && --p.Timer <= 0)
                    {
                        p.Tick = 0;
                        var w = p.MakeUpWith;
                        p.MakeUpWith = null;
                        if (w != null && penguins.Contains(w) && Free(w) && Math.Abs(w.Y - p.Y) <= 1 && Math.Abs(w.X - p.X) < 700)
                        {   // the other one comes over to make up; wait for them
                            int side = w.X < p.X ? -1 : 1;
                            SendTo(w, p, p.X + side * 28, -side, MAKEUP);
                            PeaceFlag(w);
                            p.State = LOOK; p.Timer = 260; p.Dir = side;
                        }
                        else p.State = WALK;
                    }
                    return;
                case MAKEUP:
                {   // arrived next to the sulker: flipper-bump, all forgiven
                    var o = p.Job as Penguin;
                    p.Job = null; p.Tick = 0;
                    if (o != null && Math.Abs(o.X - p.X) < 70 && (o.State == LOOK || o.State == WALK || o.State == SULK))
                    {
                        foreach (var q in new[] { p, o })
                        {
                            var other = q == p ? o : p;
                            q.State = SHAKEHANDS; q.Tick = 0; q.Timer = 60; q.Dir = other.X >= q.X ? 1 : -1;
                        }
                        MakeTruce(p, o, 1500);
                    }
                    else { p.State = LOOK; p.Timer = 30; }
                    return;
                }
                case AMBUSH:
                {   // wind up... and lob it
                    var t = p.Target;
                    if (t != null) p.Dir = t.X >= p.X ? 1 : -1;
                    if (--p.ThrowAnim == 8 && t != null && penguins.Contains(t)) ThrowAt(p, t);
                    if (p.ThrowAnim <= 0) { p.Target = null; p.State = WALK; p.Tick = 0; }
                    return;
                }
                case SHAKEOFF:
                    if (--p.Timer <= 0)
                    {   // shake the pest off
                        var r = p.Rider;
                        if (r != null)
                        {
                            Detach(r);
                            r.State = THROWN; r.Tick = 0; r.Spin = false; r.AfterLand = LOOK; r.Catcher = null;
                            r.Vx = (rnd.Next(2) == 0 ? 1 : -1) * 3.5f; r.Vy = -4.5f;
                            r.OnFloor = false; r.Surf = IntPtr.Zero;
                            Say(r, BubbleArt.Note, 40);                        // wheee, giggling
                        }
                        p.State = WALK; p.Tick = 0; p.BumpCool = 200;
                    }
                    return;
                case SHAKEHANDS:
                    if (p.Tick == 30) Say(p, BubbleArt.Heart, 40);
                    if (--p.Timer <= 0)
                    {
                        if (p.Visits != null) { NextVisit(p); return; }
                        p.State = WALK; p.Tick = 0; p.Dir = -p.Dir; p.BumpCool = 300;
                    }
                    return;
                case HIFIVE:
                {   // face each other, jump and slap flippers, then go separate ways
                    p.Dir = p.FaceDir;
                    if (p.Tick == 12) p.HopV = -3.4f;
                    if (p.HopV != 0 || p.HopOff != 0)
                    {
                        p.HopOff += p.HopV; p.HopV += 0.25f;
                        if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; }
                    }
                    if (--p.Timer <= 0 && p.HopOff == 0)
                    {
                        if (p.Visits != null) { NextVisit(p); return; }              // Waddles: on to the next one
                        p.State = WALK; p.Tick = 0; p.Dir = p.NextDir; p.BumpCool = 200;
                    }
                    return;
                }
                case TOGETHER:
                {   // keep step just behind a friend
                    var bud = p.Buddy;
                    if (bud == null || --p.Timer <= 0 || !penguins.Contains(bud) || bud.Job != null || bud.OnFloor != p.OnFloor
                        || bud.Surf != p.Surf || Math.Abs(bud.Y - p.Y) > 1 || !StandsOnSurface(bud))
                    { p.Buddy = null; p.State = WALK; p.Tick = 0; p.BumpCool = 200; return; }
                    p.TargetX = bud.X - bud.Dir * 24;
                    float gx = p.TargetX - p.X;
                    if (Math.Abs(gx) < 2.5f) { p.Dir = bud.Dir; return; }
                    p.Dir = gx > 0 ? 1 : -1;
                    Move(p, Math.Min(Math.Abs(gx), bud.Speed + 1f));
                    return;
                }
                case NAPWITH:
                {   // arrived beside a sleeping friend: lie down too
                    var q = p.Job as Penguin;
                    p.Job = null; p.Tick = 0;
                    if (q != null && q.State == SLEEP)
                    {
                        p.State = SLEEP; p.Timer = Math.Max(q.Timer, 120) + 60;
                        p.Dir = q.X >= p.X ? 1 : -1;
                        Say(p, BubbleArt.Zzz, 70);
                    }
                    else { p.State = LOOK; p.Timer = 30; }
                    return;
                }
                case CATCH:
                {   // run under a flung friend
                    var w = p.CatchWho;
                    if (w == null || w.State != THROWN)
                    {
                        if (w != null && w.Base == p)
                        {   // caught!
                            Say(p, BubbleArt.Heart, 55); Say(w, BubbleArt.Heart, 55);
                            w.Timer = 45; w.Spin = false;
                        }
                        if (w != null) w.Catcher = null;
                        p.CatchWho = null; p.State = LOOK; p.Timer = 40; p.Tick = 0;
                        return;
                    }
                    float gx = (w.X + w.Vx * 6) - p.X;
                    if (Math.Abs(gx) > 2) { p.Dir = gx > 0 ? 1 : -1; Move(p, Math.Min(Math.Abs(gx), 4.5f)); }
                    return;
                }
                case HELP:
                {   // arrived next to Pip: help it up
                    var pip = p.Job as Penguin;
                    p.Job = null; p.Tick = 0;
                    if (pip != null && (pip.State == FACEPLANT || pip.State == DAZED))
                    {
                        pip.State = LOOK; pip.Timer = 45; pip.Tick = 0; pip.Dir = p.X > pip.X ? 1 : -1;
                        Say(pip, BubbleArt.Heart, 55); Say(p, BubbleArt.Heart, 55);
                        p.State = WAVE; p.Timer = 45;
                    }
                    else if (pip != null && Math.Abs(pip.X - p.X) < 70 && (pip.State == WALK || pip.State == LOOK))
                    {   // already up: a comforting hug anyway
                        pip.State = LOOK; pip.Timer = 40; pip.Tick = 0; pip.Dir = p.X > pip.X ? 1 : -1;
                        Say(pip, BubbleArt.Heart, 55); Say(p, BubbleArt.Heart, 55);
                        p.State = WAVE; p.Timer = 40;
                    }
                    else { p.State = LOOK; p.Timer = 30; }
                    if (pip != null) pip.HelpedBy = null;
                    return;
                }
                case FOLLOW:
                {   // keep my place in Ziggy's line
                    var pr = p.Job as Parade;
                    if (pr == null || (pr != parade && pr != fParade)) { p.Job = null; p.State = WALK; p.Tick = 0; return; }
                    int place = pr.Line.IndexOf(p) + 1;
                    var lead = pr.Leader;
                    bool airborne = p.HopV != 0 || p.HopOff != 0;
                    if (airborne)
                    {   // leapfrogging
                        p.HopOff += p.HopV; p.HopV += 0.22f;
                        if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; }
                    }
                    float gap = 31, speed = 2.8f;
                    if (pr.Stunt == 1) speed = 4.5f;                                    // keep up with the slide
                    if (pr.Stunt == 2 && pr.Jumper != null && pr.LeapT < RoomLen)
                    {   // making room at the front (and the jumper gets ready)
                        p.Dir = lead.Dir;
                        return;
                    }
                    if (pr.Stunt == 3)
                    {   // hurrying along... then piling into the one in front
                        if (p.PileAt > 0) return;
                        speed = 3.6f;
                        if (pr.StuntT >= RushLen)
                        {
                            gap = 15;
                            float tx = lead.X - lead.Dir * gap * place;
                            if (Math.Abs(tx - p.X) < 3 || pr.StuntT > RushLen + 25 + place * 8)
                            {
                                p.PileAt = pr.StuntT;
                                Say(p, BubbleArt.Bang, 30);
                                return;
                            }
                        }
                    }
                    if (airborne) speed = 5.5f;
                    p.TargetX = lead.X - lead.Dir * gap * place;
                    float gx = p.TargetX - p.X;
                    if (pr.Stunt == 2 && !airborne && (gx > 0 ? 1 : -1) != lead.Dir && Math.Abs(gx) >= 2.5f)
                    { p.Dir = lead.Dir; return; }                                       // let the line catch up; never walk backwards
                    if (Math.Abs(gx) < 0.5f) { p.Dir = lead.Dir; return; }                // keep pace smoothly, no stop-start
                    p.Dir = gx > 0 ? 1 : -1;
                    Move(p, Math.Min(Math.Abs(gx), speed));
                    return;
                }
                case PET:
                {
                    p.Dir = Zoom.CursorPos.X >= p.X ? 1 : -1;               // lean toward the hand
                    if (p.Hovered) p.Timer = 25;                              // keep going while the cursor stays
                    else if (--p.Timer <= 0) { p.State = WALK; p.Tick = 0; p.Cooldown = 120; p.PetTicks = 0; return; }
                    if (p.Tick % p.Me.PetHearts == 0) Say(p, BubbleArt.Heart, 45);
                    p.PetTotal++;
                    if (p.Tick == 45 && hug == null) Jealous(p);
                    if (p.Tick == 90 && p.OnFloor && !GroupBusy() && ticks >= shooUntil) StartHug(p);   // everyone wants in
                    if (p.Me.PetLimit > 0 && p.Tick >= p.Me.PetLimit && (hug == null || hug.Center != p))
                    {   // Pebble dozes off; Ziggy gets fidgety and dances away
                        p.PetTicks = 0; p.Tick = 0; p.Cooldown = 200;
                        if (p.Me.PetEnd == SLEEP) { p.State = SLEEP; p.Timer = 250 + rnd.Next(200); Say(p, BubbleArt.Zzz, 70); }
                        else if (p.Me.PetEnd == LOOK) { p.State = LOOK; p.Timer = 70; Say(p, BubbleArt.Grr, 45); }   // Doodle: hmph (she liked it)
                        else if (p.Me.PetEnd == WALK) { p.State = WALK; Say(p, BubbleArt.Bang, 40); }               // Bubbles: back to duty
                        else { p.State = DANCE; p.Timer = 70; Say(p, BubbleArt.Note); }
                    }
                    return;
                }
                case LOOK:
                case WAVE:
                case SLEEP:
                case DANCE:
                    if (--p.Timer <= 0)
                    {
                        p.Tick = 0;
                        if (p.PendingSlide) { p.PendingSlide = false; p.State = SLIDE; p.Dir = p.SlideDir; p.SlideV = 5.5f; return; }
                        if (p.State == SLEEP && p.Name == "Pebble" && rnd.Next(100) < 55)
                        { p.State = GRUMP; p.Timer = 200 + rnd.Next(80); Say(p, BubbleArt.Cloud, 60); return; }   // not a morning penguin
                        p.State = WALK; if (rnd.Next(3) == 0) p.Dir = -p.Dir;
                    }
                    return;
                case FACEPLANT:    // beak in the ground, feet wiggling...
                    if (p.Tick == 1 && IsCore(p)) CallForHelp(p);
                    if (p.Tick == 1 && p.Me.Accessory == Art.HardHat) p.HatAskew = true;
                    if (p.Me.Small && p.HelpedBy != null && p.HelpedBy.Job == p && p.Tick < 450) p.Timer = Math.Max(p.Timer, 2);   // Pip stays down until help comes
                    if (--p.Timer <= 0) { p.State = DAZED; p.Timer = 55; p.Tick = 0; p.HelpedBy = null; }
                    return;
                case DAZED:        // ...then up again, seeing stars
                    if (--p.Timer <= 0)
                    {
                        p.Tick = 0;
                        if (p.LaughNext) { p.LaughNext = false; p.State = DANCE; p.Timer = 40; Say(p, BubbleArt.Note, 40); }   // laughs it off
                        else if (p.HatAskew && p.Job == null) p.State = HATFIX;                  // Wobble sorts his hat out
                        else p.State = WALK;
                    }
                    return;
                case ADMIRE:       // step back and admire the snowman, then celebrate
                    if (--p.Timer <= 0) { p.State = DANCE; p.Timer = 70; p.Tick = 0; Say(p, BubbleArt.Note); }
                    return;
                case YAWN:
                    if (--p.Timer <= 0)
                    {
                        p.Tick = 0;
                        if (p.WaveAfter) { p.WaveAfter = false; p.State = WAVE; p.Timer = 60; p.Dir = Zoom.CursorPos.X >= p.X ? 1 : -1; Say(p, BubbleArt.Heart, 50); }
                        else if (rnd.Next(100) < 40) { p.State = SLEEP; p.Timer = 200 + rnd.Next(250); Say(p, BubbleArt.Zzz, 70); }
                        else p.State = WALK;
                    }
                    return;
                case WATCH:        // typing along with you
                    p.Dir = p.WatchX >= p.X ? 1 : -1;
                    if (p.HopV != 0 || p.HopOff != 0)
                    {
                        p.HopOff += p.HopV; p.HopV += 0.25f;
                        if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; }
                    }
                    if (p.ShakeTimer > 0) p.ShakeTimer--;
                    if (--p.Timer <= 0 && p.HopOff == 0) { p.State = WALK; p.Tick = 0; p.Cooldown = 60; }
                    return;
                case SWAY:
                    if (--p.Timer <= 0) { p.State = WALK; p.Tick = 0; p.Cooldown = 60; }
                    return;
                case READY:        // waiting at the rope
                case BUILD:        // patting snow
                case FIGHT:        // snowball fight (driven by UpdateFight)
                case PARTY:        // dancing (driven by UpdateParty)
                    p.Dir = p.FaceDir;
                    return;
                case GOTO:
                {   // walk to a spot for a snowman / tug of war
                    float gx = p.TargetX - p.X;
                    if (Math.Abs(gx) < 2.5f)
                    {
                        p.X = p.TargetX; p.Dir = p.FaceDir; p.State = p.NextState; p.Tick = 0;
                        return;
                    }
                    p.Dir = gx > 0 ? 1 : -1;
                    Move(p, Math.Min(p.Job is Tower && p.Rider != null ? ((Tower)p.Job).Pace : p.Speed + (p.NextState == HUG ? 2.2f : 0.6f) + (p.Name == "Puddle" && IsCore(p) && Math.Abs(gx) > 220 && p.Rider == null ? 1.6f : 0), Math.Abs(gx)));   // (carefully, with a tower on top)   // hurrying to a hug
                    if (p.State == GOTO && --p.Timer <= 0)
                    {   // couldn't get there: both families fly the rest of the way, others give up
                        if (IsCore(p) || IsFrost(p)) Summon(p);
                        else { p.Job = null; p.State = WALK; }
                    }
                    return;
                }
                case GREET:
                    if (--p.Timer <= 0)
                    {
                        p.Dir = p.NextDir; p.Tick = 0; p.BumpCool = 150;
                        if (p.NextSlide) { p.State = SLIDE; p.SlideV = 5.5f; }
                        else p.State = WALK;
                    }
                    return;
                case SLIDE:
                    Move(p, p.SlideV);
                    p.SlideV -= 0.06f;
                    if (p.State == SLIDE && p.SlideV < 0.6f)
                    {
                        if (p.SlideFail) { p.SlideFail = false; p.State = FACEPLANT; p.Timer = 50; p.Tick = 0; Say(p, BubbleArt.Bang, 40); }   // whoops
                        else if (p.Me.SlideMin >= 7f && p.Job == null && p.OnFloor && rnd.Next(100) < 40) ShowOff(p);   // ta-da!
                        else { p.State = LOOK; p.Timer = 20; }
                        if (p.GogglesUntil > ticks + 60) p.GogglesUntil = ticks + 60;          // goggles back up in a moment
                    }
                    return;
                case CURIOUS:
                {   // watch the cursor; wave when it comes close
                    var c = Zoom.CursorPos;
                    float dx = c.X - p.X, dy = c.Y - (p.Y - 24);
                    double dist = Math.Sqrt(dx * dx + dy * dy);
                    p.Dir = dx >= 0 ? 1 : -1;
                    p.Near = dist < 50;
                    if (p.Name == "Waddles" && p.Job == null && p.Rider == null && !p.Near && p.Tick > 15 && p.Tick < 300 && Math.Abs(dx) > 32)
                    {   // Waddles toddles after your cursor for a few steps
                        if (p.Tick == 16) Say(p, BubbleArt.Hearts, 45);
                        Move(p, 1.5f);
                        if (p.State != CURIOUS) return;
                    }
                    if (dist > 160 || --p.Timer <= 0) { p.State = WALK; p.Tick = 0; p.Cooldown = 200; }
                    return;
                }
            }

            // Walking (maybe mid-hop)
            if (p.Cooldown > 0) p.Cooldown--;
            var prj = p.Job as Parade;
            if (prj != null && (prj == parade || prj == fParade))
            {   // leading the parade: a steady march, no distractions
                var pr = prj;
                if (pr.Stunt == 3) { if (pr.StuntT < RushLen) Move(p, 3.2f); return; }   // faster, faster... stop!
                Move(p, pr.Stunt == 1 && pr.StuntT < SlideLen ? 3.6f : 1.7f);
                return;
            }
            if (p.HopV != 0 || p.HopOff != 0)
            {
                p.HopOff += p.HopV; p.HopV += 0.22f;
                if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; }
            }
            else
            {
                var c = Zoom.CursorPos;
                float dx = c.X - p.X, dy = c.Y - (p.Y - 24);
                if (dx * dx + dy * dy < 80 * 80) p.NearTicks++; else p.NearTicks = 0;
                if (p.Cooldown == 0 && p.NearTicks >= (p == favourite ? Math.Min(8, p.Me.CuriousTicks) : p.Me.CuriousTicks))
                {   // the cursor lingered nearby (~0.5 s): stop and look at it
                    p.NearTicks = 0;
                    p.State = CURIOUS; p.Timer = 300; p.Tick = 0; p.Near = false;
                    if (p.GlareUntil > ticks) Say(p, BubbleArt.Grr, 60);
                    return;
                }
                if (follow)
                {
                    if (Math.Abs(dx) > 25) p.Dir = dx > 0 ? 1 : -1;
                    else { p.State = LOOK; p.Timer = 20; return; }      // arrived under the cursor
                }
                else if (rnd.Next(700) == 0) p.Dir = -p.Dir;
                if (!follow) HomeSide(p);
                if (!follow && p.Tick % 45 == 20 && rnd.Next(3) == 0 && TryNapWith(p)) return;
                if (p.Tick % 30 == 5) WakeRival(p);
                if (!follow && p == favourite && p.Tick % 90 == 45)
                {   // your favourite likes to stay near you
                    float fx = Zoom.CursorPos.X - p.X;
                    if (Math.Abs(fx) > 40 && Math.Abs(fx) < 900) p.Dir = fx > 0 ? 1 : -1;
                }
                if (!follow && p.Me.TagAlong && p.Tick % 30 == 0)
                {   // little brother: hurry after the nearest big sibling, and sometimes copy them
                    var big = NearestSibling(p);
                    if (big != null)
                    {
                        float gap = big.X - p.X;
                        if (Math.Abs(gap) > 90) p.Dir = gap > 0 ? 1 : -1;
                        else if (Math.Abs(gap) < 60 && rnd.Next(3) == 0 && CopyOf(p, big)) return;
                    }
                }
                if (idleMs > 30000 && rnd.Next(500) == 0)
                {   // you've been away a while: yawn
                    p.State = YAWN; p.Timer = 55; p.Tick = 0;
                    Say(p, BubbleArt.Zzz, 55);
                    return;
                }
                if (p.Me.TripOdds > 0 && rnd.Next(p.Me.TripOdds) == 0)
                {   // tripped over nothing at all
                    p.State = FACEPLANT; p.Timer = 50; p.Tick = 0;
                    Say(p, BubbleArt.Bang, 45);
                    return;
                }
                if (rnd.Next(follow ? 900 : p.Me.Restless) == 0) { StartBehaviour(p); return; }
            }
            float sp = p.Speed;
            if (p.Me.Small && p.Job == null && SleeperNear(p)) { p.Tiptoe = true; sp = 0.8f; }   // shh: tiptoe past whoever's asleep
            Move(p, sp);
        }

        // The closest other core penguin on the same surface (for Pip to tag along after).
        Penguin NearestSibling(Penguin p)
        {
            Penguin best = null;
            float bestD = 700;
            foreach (var q in penguins)
            {
                if (q == p || !(IsFrost(p) ? IsFrost(q) : IsCore(q)) || q.Job != null || q.OnFloor != p.OnFloor || q.Surf != p.Surf || Math.Abs(q.Y - p.Y) > 1) continue;
                float d = Math.Abs(q.X - p.X);
                if (d < bestD) { bestD = d; best = q; }
            }
            return best;
        }

        // Do whatever the big sibling is doing.
        bool CopyOf(Penguin p, Penguin big)
        {
            p.Tick = 0;
            switch (big.State)
            {
                case SLEEP: p.State = SLEEP; p.Timer = 150 + rnd.Next(100); Say(p, BubbleArt.Zzz, 60); return true;
                case DANCE: p.State = DANCE; p.Timer = 80; Say(p, BubbleArt.Note); return true;
                case WAVE: case GREET: p.State = WAVE; p.Timer = 50; return true;
                case LOOK: case CURIOUS: p.State = LOOK; p.Timer = 50; p.Dir = big.Dir; return true;
                case SLIDE: p.State = SLIDE; p.Dir = big.Dir; p.SlideV = Math.Max(4f, big.SlideV); return true;
                case IDLE: p.State = IDLE; p.Timer = 90 + rnd.Next(40); p.CopyName = big.CopyName ?? big.Name; return true;   // the same little habit
                case LISTEN: p.State = IDLE; p.Timer = 90; p.CopyName = big.Name; return true;                                // nodding along too
                case SLEEPWALK: p.State = SLEEPWALK; p.Timer = 160; Say(p, BubbleArt.Zzz, 60); return true;
                case GRUMP: p.State = GRUMP; p.Timer = 150; Say(p, BubbleArt.Cloud, 50); return true;
                case REPAIR: p.State = REPAIR; p.FaceDir = p.Dir = big.Dir; return true;
                case SHOWOFF: p.State = SHOWOFF; p.Timer = 95; p.FaceDir = p.Dir; return true;
                case HATFIX: case GOGGLE: p.State = HATFIX; return true;                                                    // straightens his propeller
                case PILLOW: p.State = PILLOW; p.FaceDir = p.Dir; return true;
            }
            return false;
        }

        // ---- rivals

        void RivalMeet(Penguin a, Penguin b)
        {
            if (IsFrost(a) != IsFrost(b)) Nudge(2);           // Ziggy and Bubbles at it again
            if (!a.OnFloor && a.Surf != IntPtr.Zero && rnd.Next(2) == 0) { LedgeShove(a, b); return; }   // up on a window: shove!
            int r = rnd.Next(100);
            if (r < 30 && StartRace(a, b)) return;
            if (r < 55) { Stare(a, b); return; }
            if (r < 70) { HeadHop(a, b); return; }
            if (r < 75) { MakeUp(a, b); return; }
            Tease(a, b);
        }

        // Sticking their tongues out at each other... then both crack up.
        void Tease(Penguin a, Penguin b)
        {
            foreach (var p in new[] { a, b })
            {
                var o = p == a ? b : a;
                p.State = TEASE; p.Tick = 0; p.Timer = 45; p.BumpCool = 250;
                p.Dir = o.X >= p.X ? 1 : -1;
            }
        }

        // Walk off slowly in a huff... until the other one comes over to make up.
        void Sulk(Penguin p, int dir, Penguin makeUpWith = null)
        {
            p.State = SULK; p.Tick = 0; p.Timer = 140; p.Dir = dir; p.Buddy = null;
            p.MakeUpWith = makeUpWith;
            Say(p, BubbleArt.Grr, 60);
        }

        bool StartRace(Penguin a, Penguin b)
        {
            if (GroupBusy() || !a.OnFloor || !b.OnFloor || ticks < shooUntil) return false;
            float mid = (a.X + b.X) / 2;
            var wa = WorkAreaAt(mid);
            int dir = (wa.Right - mid) > (mid - wa.Left) ? 1 : -1;               // toward the farther edge
            float room = dir > 0 ? wa.Right - 60 - mid : mid - (wa.Left + 60);
            if (room < 160) return false;
            var rc = new Race { A = a, B = b, Dir = dir, Timer = 45, Finish = mid + dir * Math.Min(420f, room) };
            a.X = mid - 9; b.X = mid + 9;                                          // side by side on the start line
            foreach (var p in new[] { a, b })
            {
                p.Job = rc; p.State = RACE; p.Tick = 0; p.Dir = dir; p.HopOff = 0; p.HopV = 0;
                Say(p, BubbleArt.Bang, 45);
            }
            foreach (var q in penguins)
            {   // friends of either racer come to cheer
                if (q == a || q == b || !Available(q) || Math.Abs(q.Y - a.Y) > 1 || Math.Abs(q.X - mid) > 600) continue;
                if (!Friends(q, a) && !Friends(q, b)) continue;
                q.Job = rc; q.State = CHEER; q.Tick = 0;
                rc.Fans.Add(q);
            }
            race = rc;
            var tape = Place(aRibbon, PropArt.RibbonW, PropArt.RibbonH, rc.Finish + dir * 4, (int)a.Y, delegate { return race == rc ? 0 : 1; },
                             delegate { return race == rc; }, false, dir < 0, 120);       // snaps, and hangs about a moment
            tape.Tag = rc;
            return true;
        }

        void UpdateRace()
        {
            var rc = race;
            if (rc == null) return;
            if (rc.A.Job != rc || rc.B.Job != rc) { EndRace(null); return; }
            rc.Fans.RemoveAll(q => q.Job != rc);
            if (ticks % 40 == 0 && rc.Fans.Count > 0) Say(rc.Fans[rnd.Next(rc.Fans.Count)], BubbleArt.Note, 35);
            if (rc.Phase == 0) { if (--rc.Timer <= 0) { rc.Phase = 1; rc.Timer = 600; } return; }   // ready... set...
            foreach (var p in new[] { rc.A, rc.B })
            {
                if (p.State != RACE) { EndRace(null); return; }
                float v = (p.Me.SlideMin >= 7f ? 4.4f : 3.0f + p.Speed * 0.45f) + (float)rnd.NextDouble() * 1.4f;   // Puddle slides
                Move(p, v);
                if (p.State != RACE || p.Dir != rc.Dir) { EndRace(null); return; }       // ran into something
                if ((p.X - rc.Finish) * rc.Dir >= 0) { EndRace(p); return; }
            }
            if (--rc.Timer <= 0) EndRace(null);
        }

        void EndRace(Penguin winner)
        {
            var rc = race;
            if (rc == null) return;
            race = null;
            var all = new List<Penguin>(rc.Fans) { rc.A, rc.B };
            foreach (var p in all)
            {
                if (p.Job != rc) continue;
                p.Job = null; p.Tick = 0; p.HopOff = 0; p.HopV = 0;
                p.State = LOOK; p.Timer = 40;
            }
            if (winner == null) return;
            var loser = winner == rc.A ? rc.B : rc.A;
            if (winner.State == LOOK) { winner.State = DANCE; winner.Timer = 80; Say(winner, BubbleArt.Note); }
            if (loser.State == LOOK) Sulk(loser, -rc.Dir, winner);
            foreach (var q in rc.Fans)
                if (q.State == LOOK && Friends(q, winner)) { q.State = DANCE; q.Timer = 50; Say(q, BubbleArt.Note, 45); }
        }

        void Stare(Penguin a, Penguin b)
        {
            int t = 70 + rnd.Next(110);
            var loser = rnd.Next(2) == 0 ? a : b;
            foreach (var p in new[] { a, b })
            {
                var o = p == a ? b : a;
                p.State = STARE; p.Tick = 0; p.Buddy = o;
                p.Timer = p == loser ? t : t + 18;
                p.Dir = o.X >= p.X ? 1 : -1;
            }
            Say(a, BubbleArt.Bang, 40);
        }

        void HeadHop(Penguin a, Penguin b)
        {
            var hopper = rnd.Next(2) == 0 ? a : b;
            var under = hopper == a ? b : a;
            if (under.Rider != null || hopper.Rider != null) { Tease(a, b); return; }
            under.State = LOOK; under.Timer = 200; under.Tick = 0;
            Say(under, BubbleArt.Bang, 40);
            hopper.State = HOPUP; hopper.Tick = 0; hopper.HopOnto = under;
            hopper.HopFromX = hopper.X; hopper.HopFromY = hopper.Y;
            hopper.OnFloor = false; hopper.Surf = IntPtr.Zero;
            hopper.RideFor = 90; hopper.Pest = true;
        }

        void LedgeShove(Penguin a, Penguin b)
        {
            var shover = rnd.Next(2) == 0 ? a : b;
            var victim = shover == a ? b : a;
            int dir = victim.X >= shover.X ? 1 : -1;
            float vx = 3.2f;
            Track tr;
            if (tracks.TryGetValue(victim.Surf, out tr))
            {   // enough of a push to go over the edge
                float edge = dir > 0 ? tr.R.Right : tr.R.Left;
                vx = Math.Min(12f, Math.Max(3.2f, (Math.Abs(edge - victim.X) + 24) / 18f));
            }
            Detach(victim);
            victim.State = THROWN; victim.Tick = 0; victim.Spin = true; victim.AfterLand = FACEPLANT;
            victim.Vx = dir * vx; victim.Vy = -3.5f; victim.OnFloor = false; victim.Surf = IntPtr.Zero; victim.Catcher = null;
            Say(victim, BubbleArt.Bang, 45);
            shover.State = LOOK; shover.Timer = 45; shover.Tick = 0; shover.Dir = dir;
            Say(shover, BubbleArt.Bang, 45);                                     // oops!
        }

        // A reluctant flipper-shake: they leave each other alone for a while.
        void MakeUp(Penguin a, Penguin b)
        {
            foreach (var p in new[] { a, b })
            {
                var o = p == a ? b : a;
                p.State = SHAKEHANDS; p.Tick = 0; p.Timer = 60;
                p.Dir = o.X >= p.X ? 1 : -1;
            }
            Say(a, BubbleArt.Question, 30);
            PeaceFlag(a);
            MakeTruce(a, b, 3000);
        }

        // Out of nowhere, a rival lobs a snowball.
        void TryAmbush()
        {
            foreach (var a in penguins)
            {
                if (!(IsCore(a) || IsFrost(a)) || !Available(a)) continue;
                foreach (var b in penguins)
                {
                    if (b == a || !Rivals(a, b) || !b.OnFloor || b.Job != null || b.Base != null || Math.Abs(b.Y - a.Y) > 1 || !StandsOnSurface(b)) continue;
                    float d = Math.Abs(b.X - a.X);
                    if (d < 120 || d > 420) continue;
                    a.State = AMBUSH; a.Tick = 0; a.ThrowAnim = 22; a.Target = b;
                    a.Dir = b.X >= a.X ? 1 : -1;
                    return;
                }
            }
        }

        void ThrowAt(Penguin p, Penguin t)
        {
            const float T = 38f, grav = 0.25f;
            var b = new Snowball { X = p.X + p.Dir * 12, Y = p.Y - 38, Target = t, From = p };
            float tx = t.X + rnd.Next(-16, 17), ty = t.Y - 22;
            b.Vx = (tx - b.X) / T;
            b.Vy = (ty - b.Y) / T - 0.5f * grav * T;
            b.Win = new SpriteWindow(SnowArt.BallSize, SnowArt.BallSize, true);
            b.Win.Show();
            strays.Add(b);
        }

        void UpdateStrays()
        {
            for (int i = strays.Count - 1; i >= 0; i--)
            {
                var b = strays[i];
                b.Vy += 0.25f; b.X += b.Vx; b.Y += b.Vy;
                var t = b.Target;
                bool gone = false;
                if (t != null && penguins.Contains(t) && StandsOnSurface(t) && Math.Abs(b.X - t.X) <= 13 && Math.Abs(b.Y - (t.Y - 22)) <= 18)
                {   // splat!
                    if (t.Job == null && t.Base == null && t.Rider == null) { t.State = DAZED; t.Timer = 45; t.Tick = 0; t.LaughNext = true; }
                    Say(t, BubbleArt.Bang, 45);
                    var thrower = b.From;
                    if (thrower != null && (thrower.State == WALK || thrower.State == LOOK) && thrower.Job == null)
                    { thrower.State = DANCE; thrower.Timer = 40; thrower.Tick = 0; Say(thrower, BubbleArt.Note, 40); }   // got you!
                    gone = true;
                    if (!GroupBusy() && !StillBusy() && rnd.Next(4) == 0) StartFight();                 // it's on!
                }
                int floor = FloorAt((int)b.X);
                if (!gone && ((floor != int.MinValue && b.Y > floor) || b.Y > virt.Bottom || b.X < virt.Left || b.X > virt.Right))
                {
                    gone = true;
                    if (t != null && penguins.Contains(t)) Say(t, BubbleArt.Question, 40);   // missed: "huh?"
                }
                if (gone) { b.Win.Close(); strays.RemoveAt(i); continue; }
                b.Win.Draw(screenDC, memDC, ballHbm, (int)b.X - SnowArt.BallSize / 2, (int)b.Y - SnowArt.BallSize / 2);
            }
        }

        void ClearStrays()
        {
            foreach (var b in strays) b.Win.Close();
            strays.Clear();
        }

        // Walking right past a sleeping rival might wake it - grumpily.
        void WakeRival(Penguin p)
        {
            foreach (var q in penguins)
            {
                if (q.State != SLEEP || !Rivals(p, q) || q.OnFloor != p.OnFloor || q.Surf != p.Surf || Math.Abs(q.Y - p.Y) > 1) continue;
                if (Math.Abs(q.X - p.X) > 36 || rnd.Next(3) != 0) continue;
                Sulk(q, q.X >= p.X ? 1 : -1, p);
                return;
            }
        }

        // ---- friends

        void HighFive(Penguin a, Penguin b)
        {
            foreach (var p in new[] { a, b })
            {
                var other = p == a ? b : a;
                p.State = HIFIVE; p.Tick = 0; p.Timer = 42; p.HopOff = 0; p.HopV = 0;
                p.Dir = p.FaceDir = other.X >= p.X ? 1 : -1;
                p.NextDir = -p.Dir;                                              // then off on their way
            }
            Say(a, BubbleArt.Bang, 40);
        }

        void WalkTogether(Penguin a, Penguin b)
        {
            b.State = TOGETHER; b.Tick = 0; b.Timer = 300 + rnd.Next(300); b.Buddy = a;
            a.BumpCool = b.BumpCool = 400;
            Say(a, BubbleArt.Heart, 50); Say(b, BubbleArt.Heart, 50);
        }

        // A friend dozing nearby on the same floor? Go and nap beside it.
        bool TryNapWith(Penguin p)
        {
            if (!p.OnFloor || !IsCore(p)) return false;
            foreach (var q in penguins)
            {
                if (q == p || q.State != SLEEP || !q.OnFloor || Math.Abs(q.Y - p.Y) > 1 || ticks < q.NapUntil) continue;
                if (!Friends(p, q) || Math.Abs(q.X - p.X) > 300) continue;
                int side = p.X < q.X ? -1 : 1;
                q.NapUntil = ticks + 600;
                SendTo(p, q, q.X + side * 26, -side, NAPWITH);
                Say(p, BubbleArt.Heart, 45);
                return true;
            }
            return false;
        }

        // Someone started a belly-slide: their biggest fan tries it too (and usually botches it).
        void OnSlide(Penguin p)
        {
            foreach (var q in penguins)
            {
                if (!Family.Admires(q.Name, p.Name) || !Available(q) || Math.Abs(q.Y - p.Y) > 1 || Math.Abs(q.X - p.X) > 300) continue;
                q.State = LOOK; q.Timer = 25; q.Tick = 0; q.Dir = p.X >= q.X ? 1 : -1;
                q.PendingSlide = true; q.SlideDir = p.Dir; q.SlideFail = rnd.Next(10) < 6;
            }
        }

        // A flung penguin is coming down: a friend standing below runs to catch it.
        void FindCatcher(Penguin w)
        {
            foreach (var q in penguins)
            {
                if (q == w || !Friends(q, w) || !Available(q) || q.Y < w.Y + 40 || Math.Abs(q.X - w.X) > 260) continue;
                q.State = CATCH; q.Tick = 0; q.CatchWho = w; w.Catcher = q;
                Say(q, BubbleArt.Bang, 35);
                return;
            }
        }

        // Two walking penguins that meet face each other and wave, then part ways or slide off together.
        void CheckBumps()
        {
            for (int i = 0; i < penguins.Count; i++)
            {
                var a = penguins[i];
                if (a.State != WALK || a.BumpCool > 0 || a.HopOff != 0 || a.Job != null) continue;
                for (int j = i + 1; j < penguins.Count; j++)
                {
                    var b = penguins[j];
                    if (b.State != WALK || b.BumpCool > 0 || b.HopOff != 0 || b.Job != null) continue;
                    if (a.OnFloor != b.OnFloor || a.Surf != b.Surf || Math.Abs(a.Y - b.Y) > 1) continue;
                    float gap = b.X - a.X;
                    int range = Math.Max(a.Me.GreetRange, b.Me.GreetRange);           // the friendly ones say hi from further off
                    if (Math.Abs(gap) > range || gap * a.Dir <= 0 || -gap * b.Dir <= 0) continue;   // not approaching
                    if (Math.Abs(gap) < Gap(a, b)) continue;                          // already passing through each other: no stopping on top of them

                    if (Friends(a, b))
                    {
                        int r = rnd.Next(100);
                        if (r < 30) { HighFive(a, b); break; }
                        if (r < 60) { WalkTogether(a, b); break; }
                    }
                    if (Family.SoftRivals(a.Name, b.Name)) { SoftMeet(a, b); break; }
                    if (Rivals(a, b)) { RivalMeet(a, b); break; }
                    bool together = Friends(a, b) || rnd.Next(100) < 30;      // friends always slide off as a pair
                    int slideDir = rnd.Next(2) == 0 ? 1 : -1;
                    foreach (var p in new[] { a, b })
                    {
                        var other = p == a ? b : a;
                        p.State = GREET; p.Tick = 0; p.Timer = 45 + rnd.Next(15);
                        Say(p, BubbleArt.Heart, 55);
                        p.Dir = other.X >= p.X ? 1 : -1;                          // face each other
                        p.NextSlide = together;
                        p.NextDir = together ? slideDir : -p.Dir;                // ...then turn away
                    }
                    break;
                }
            }
        }

        // Which picture to show, and which way it faces.
        int FrameFor(Penguin p, out int drawDir)
        {
            drawDir = p.Dir;
            var pz = p.Job as Parade;
            if (pz != null && pz.Stunt != 0 && p.Job == pz && (p.State == FOLLOW || (p.State == WALK && p == pz.Leader)))
            {
                int t = pz.StuntT, place = p == pz.Leader ? 0 : pz.Line.IndexOf(p) + 1;
                switch (pz.Stunt)
                {
                    case 1:
                        if (t < place * 6) return (p.Tick / 4) % 2 == 0 ? Art.WalkA : Art.WalkB;       // hurrying...
                        if (t < SlideLen + place * 6) return (ticks / 5) % 2 == 0 ? Art.Slide : Art.SlideB;   // ...wheee
                        return Art.ArmsUp;                                                              // pop back up
                    case 2:
                        if (p.HopOff < 0) return Art.Leap;
                        if (pz.Jumper != null && pz.LeapT < RoomLen)
                        {
                            if (p == pz.Jumper && pz.LeapT >= RoomLen - 8) return Art.ArmsUp;              // ready... set...
                            return Art.Stand;                                                              // making room
                        }
                        break;
                    default:
                        if (place == 0)
                        {
                            if (t < RushLen) return (p.Tick / 4) % 2 == 0 ? Art.WalkA : Art.WalkB;       // hurrying
                            if (t >= RushLen + 25 && t < PileLen - 20)
                            {   // Ziggy turns round to look... and laughs
                                drawDir = -p.Dir;
                                return t < RushLen + 45 ? Art.Stand : (t / 8) % 2 == 0 ? Art.PetA : Art.Stand;
                            }
                            return Art.Stand;
                        }
                        if (p.PileAt > 0)
                        {
                            if (t >= PileLen - 35) return (t / 9) % 2 == 0 ? Art.DazedA : Art.DazedB; // up again, seeing stars
                            return (t / 7) % 2 == 0 ? Art.PlantA : Art.PlantB;                       // splat
                        }
                        if (Math.Abs(p.X - p.PrevX) >= 0.3f) return (p.Tick / 4) % 2 == 0 ? Art.WalkA : Art.WalkB;
                        break;
                }
            }
            if (StandsOnSurface(p) && p.State != CLIMB && p.State != SLIDE && p.State != FACEPLANT && WindowMoving(p.Surf))
                return Art.ArmsUp;                                   // holding on while the window moves
            switch (p.State)
            {
                case FALL:
                    if (p.Umbrella) return Art.Umbrella;
                    return (p.Tick / 5) % 2 == 0 ? Art.DiveA : Art.DiveB;     // nose-dive
                case FACEPLANT: return (p.Tick / 7) % 2 == 0 ? Art.PlantA : Art.PlantB;
                case DAZED: return (p.Tick / 9) % 2 == 0 ? Art.DazedA : Art.DazedB;
                case FLY: return (p.Tick / 8) % 2 == 0 ? Art.FlyA : Art.FlyB;
                case LOOK:
                    if ((p.Tick / 22) % 2 == 1) drawDir = -p.Dir;
                    return Art.Stand;
                case WAVE:
                case GREET: return (p.Tick / 7) % 2 == 0 ? Art.WaveA : Art.WaveB;
                case SLEEP:
                    if (p.Pillow) return (p.Tick / 35) % 2 == 0 ? Art.PillowA : Art.PillowB;   // curled up on the pillow
                    return (p.Tick / 35) % 2 == 0 ? Art.SleepA : Art.SleepB;
                case SLIDE: return (p.Tick / 5) % 2 == 0 ? Art.Slide : Art.SlideB;
                case DANCE:
                    if ((p.Tick / 16) % 2 == 1) drawDir = -p.Dir;
                    return (p.Tick / 8) % 2 == 0 ? Art.ArmsUp : Art.WaveA;
                case HELD: return (p.Tick / 5) % 2 == 0 ? Art.ArmsUp : Art.FlyB;    // flailing
                case THROWN: return p.Spin ? Tumble(p.Tick / 4) : Art.ArmsUp;
                case CURIOUS:
                    if (Math.Abs(p.X - p.PrevX) > 0.3f) return (p.Tick / 7) % 2 == 0 ? Art.WalkA : Art.WalkB;   // Waddles, following you
                    if (p.GlareUntil > ticks)
                    {   // you flung my friend: "no, no, no"
                        if (p.Near) { drawDir = 1; return (p.Tick / 4) % 2 == 0 ? Art.ShakeL : Art.ShakeR; }
                        return Art.Stand;
                    }
                    if (p.Near) return (p.Tick / 7) % 2 == 0 ? Art.WaveA : Art.WaveB;
                    return Art.Stand;
                case RIDE:
                    if ((p.Tick / 50) % 3 == 2) return (p.Tick / 7) % 2 == 0 ? Art.WaveA : Art.WaveB;
                    return Art.Stand;
                case CLIMB: return (p.Tick / 8) % 2 == 0 ? Art.ClimbA : Art.ClimbB;
                case OFF: return Art.Stand;
                case PET: return (p.Tick / 14) % 2 == 0 ? Art.PetA : Art.PetB;    // nuzzling the cursor
                case HOPUP: return Art.ArmsUp;
                case HUG:
                {
                    var h = p.Job as Hug;
                    if (p.HopOff < 0) return Art.ArmsUp;
                    if (h == null) return Art.HugA;
                    if (h.Squeeze > 0)
                        return p.Wobbly ? ((p.Tick / 4) % 2 == 0 ? Art.BalanceA : Art.BalanceB) : Art.HugSqueeze;   // whoa / squeeeeze
                    if (p.HugNap) return Art.HugSleep;
                    if (p.Me.Leader && h.T % 300 >= 150 && h.T % 300 < 180)
                    { drawDir = 1; return (p.Tick / 4) % 2 == 0 ? Art.ShakeL : Art.ShakeR; }               // ok, ok... (he stays)
                    return (ticks / 20) % 2 == 0 ? Art.HugA : Art.HugB;                                     // swaying together
                }
                case HIFIVE: return p.HopOff < 0 ? Art.WaveA : Art.Stand;              // flipper up for the slap
                case TOGETHER:
                    if (Math.Abs(p.TargetX - p.X) < 2.5f) return Art.Stand;
                    return (p.Tick / 8) % 2 == 0 ? Art.WalkA : Art.WalkB;
                case NAPWITH: return Art.Stand;
                case CATCH: return (p.Tick / 4) % 2 == 0 ? Art.WalkA : Art.ArmsUp;     // running, arms out
                case RACE:
                    if (race == null || race.Phase == 0) return Art.Stand;            // on your marks...
                    if (p.Me.SlideMin >= 7f) return (p.Tick / 5) % 2 == 0 ? Art.Slide : Art.SlideB;   // Puddle races on her belly
                    return (p.Tick / 3) % 2 == 0 ? Art.WalkA : Art.WalkB;               // flat out
                case CHEER: return p.HopOff < 0 ? Art.ArmsUp : (p.Tick / 7) % 2 == 0 ? Art.WaveA : Art.WaveB;
                case STARE: return Art.Stand;
                case BLINK: return Art.Blink;
                case SULK: return (p.Tick / 14) % 2 == 0 ? Art.WalkA : Art.WalkB;
                case AMBUSH:
                    if (p.ThrowAnim > 8) return (p.ThrowAnim > 15) ? Art.BuildA : Art.WaveB;   // scoop, wind up...
                    return Art.FlyA;                                                    // ...throw
                case SHAKEOFF:
                    drawDir = 1;
                    return (p.Tick / 4) % 2 == 0 ? Art.ShakeL : Art.ShakeR;
                case SHAKEHANDS: return p.Tick < 30 ? Art.Stand : Art.WaveB;
                case GUARD: return Art.Stand;
                case TEASE: return Art.Tease;
                case MAKEUP: return Art.Stand;
                case GG:
                    if (p.HopOff < 0) return gg != null && gg.Phase == 2 ? Art.ArmsUp : Art.WaveA;   // high five down the line / all cheer
                    return Art.Stand;
                case MEET: return MeetFrame(p);
                case GIG: return GigFrame(p, ref drawDir);
                case HUDDLE:
                {
                    var hd = p.Job as Huddle;
                    if (Math.Abs(p.TargetX - p.X) > 1.5f) return (p.Tick / 12) % 2 == 0 ? Art.WalkA : Art.WalkB;   // shuffling
                    if (hd != null && hd.ShakeOff > 0)
                        return p.HopOff < 0 ? Art.ArmsUp : (hd.ShakeOff / 4) % 2 == 0 ? Art.ShakeL : Art.ShakeR;   // shaking off the snow
                    if (p.HopOff < 0) return Art.ArmsUp;                                // Pip popping up in the middle
                    if (p.Shiver > 0) return (p.Tick / 3) % 2 == 0 ? Art.ShiverA : Art.ShiverB;
                    if (hd != null && hd.Napper == p) return Art.Doze;
                    double sway = Math.Sin(ticks * 0.06);                              // everyone sways together
                    if (Math.Abs(sway) < 0.35) return Art.SnugM;
                    return (sway > 0) == (p.Dir == 1) ? Art.SnugB : Art.SnugA;
                }
                case PHOTO:
                {
                    var ph = p.Job as Photo;
                    if (ph != null && p == ph.Snapper) return ph.Phase >= 3 ? Art.ArmsUp : Art.Stand;   // behind the camera
                    if (ph == null || ph.Phase < 2) return Art.Stand;
                    if (ph.Phase == 2 && ph.PebbleNaps && p.Name == "Pebble") return Art.SleepA;   // asleep in the photo
                    return ph.Phase == 2 ? Art.WaveA : ((p.Tick / 7) % 2 == 0 ? Art.WaveA : Art.WaveB);
                }
                case BED: return (p.Tick / 35) % 2 == 0 ? Art.SleepA : Art.SleepB;
                case TUCK: return (p.Tick / 14) % 2 == 0 ? Art.PetA : Art.PetB;
                case BEDGUARD: return Art.Stand;
                case GOGGLE: return p.Tick < 16 ? Art.Adjust : Art.Crouch;
                case HATFIX: return p.Tick >= 25 && p.Tick < 48 ? Art.Adjust : Art.Stand;
                case SLEEPWALK: return (p.Tick / 12) % 2 == 0 ? Art.SleepWalkA : Art.SleepWalkB;
                case LISTEN:
                {
                    int k = (p.Tick / 9) % 4;
                    return k == 1 || k == 3 ? Art.SitNod : Art.Sit;               // sat down, nodding along
                }
                case IDLE: return IdleFrame(p);
                case WARMUP:
                {
                    int t = p.HabitT;
                    if (p.HabitPhase == 1)
                    {   // Pip, copying
                        if (t < 15) return Art.Stand;
                        if (t < 100) return p.HopOff < 0 ? Art.ArmsUp : Art.Stand;
                        if (t < 150) return Art.Flex;
                        if (t < 190) return (t / 3) % 2 == 0 ? Art.WalkA : Art.WalkB;
                        return (t / 40) % 2 == 0 ? Art.Sit : Art.SitNod;
                    }
                    if (t < 100) return (t / 22) % 2 == 0 ? Art.LungeA : Art.LungeB;
                    if (t < 180) return p.HopOff < 0 ? Art.ArmsUp : Art.Stand;
                    if (t <= 250) return Art.Flex;
                    return (t / 3) % 2 == 0 ? Art.WalkA : Art.WalkB;
                }
                case ANGEL:
                {
                    int t = p.HabitT;
                    if (p.HabitPhase == 1)
                    {   // the second angel: flapping fast and out of time, and stuck for a moment now and then
                        if (t < 12 || t >= 130) return Art.Stand;
                        if ((t / 25) % 3 == 2) return Art.AngelB;
                        return (t / 5) % 2 == 0 ? Art.AngelA : Art.AngelB;
                    }
                    if (t < 20) return Art.Stand;
                    if (t < 165) return t < 28 ? Art.AngelB : (t / 9) % 2 == 0 ? Art.AngelA : Art.AngelB;
                    if (t < 185) return Art.Stand;
                    if (t < 240) return Art.Curtsy;
                    return Art.Stand;
                }
                case FORAGE:
                {
                    int t = p.HabitT;
                    switch (p.HabitPhase)
                    {
                        case 0: return (t / 12) % 2 == 0 ? Art.SniffA : Art.SniffB;
                        case 1: return (p.Tick / 8) % 2 == 0 ? Art.WalkA : Art.WalkB;
                        case 2: return (t / 6) % 2 == 0 ? Art.DigA : Art.DigB;
                        case 3: return Art.FishCatch;
                        case 4: return (t / 14) % 2 == 0 ? Art.SitEatA : Art.SitEatB;
                        case 5: return (t / 15) % 2 == 0 ? Art.BellyA : Art.BellyB;
                        case 6: return (t / 45) % 2 == 0 ? Art.SitSleepA : Art.SitSleepB;
                        case 8: return Art.FishCatch;
                        case 9: return t < 40 ? Art.Stand : t < 110 && Math.Abs(p.X - p.PrevX) > 0.2f ? ((t / 10) % 2 == 0 ? Art.GrumpA : Art.GrumpB) : Art.Grump;
                        default: return Art.Grump;
                    }
                }
                case RINK:
                {
                    int t = p.HabitT;
                    if (t < 150) return (t / 6) % 2 == 0 ? Art.Slide : Art.SlideB;                     // buffing it, on her belly
                    if (t < 170) return Art.Stand;
                    if (t < 330) return (t / 20) % 2 == 0 ? Art.SkateA : Art.SkateB;                   // glide... glide...
                    if (t < 372) return (t / 4) % 2 == 0 ? Art.SkateSpin : Art.Back;
                    return Art.SkateBow;
                }
                case COURSE:
                {
                    int t = p.HabitT;
                    if (p.HabitPhase == 1)
                    {   // Bolt, marching behind
                        var cap = p.Buddy;
                        if (Math.Abs(p.X - p.PrevX) > 0.2f) return (ticks / 8) % 2 == 0 ? Art.WalkA : Art.WalkB;
                        if (cap != null && cap.HabitT >= 600) return Art.Salute;
                        return Art.Attention;
                    }
                    if (t < 150)
                    {
                        if (((p.Timer & 2) != 0 && t >= 40 && t < 80) || ((p.Timer & 4) != 0 && t >= 110 && t < 150)) return Art.Salute;   // oh, hello!
                        return (t / 30) % 2 == 0 ? Art.ScopeA : Art.ScopeB;
                    }
                    if (t < 230) return Art.MapA;
                    if (t < 255) return Art.PointWay;
                    if (t < 415) return (ticks / 8) % 2 == 0 ? Art.WalkA : Art.WalkB;
                    if (t < 480) return Art.MapB;
                    if (t < 500) return Art.MapA;
                    if (t < 600) return (ticks / 7) % 2 == 0 ? Art.WalkA : Art.WalkB;
                    return Art.Salute;
                }
                case COCOA:
                {
                    int t = p.HabitT;
                    if (p.HabitPhase == 1)
                    {   // a guest
                        if (Math.Abs(p.X - p.PrevX) > 0.2f) return (ticks / 8) % 2 == 0 ? Art.WalkA : Art.WalkB;
                        if (t < 30) return Art.Stand;
                        if (p.Name == "Mochi" && t >= 330 && t < 370) return Art.MugGive;              // holding out the empty mug
                        return t % 80 < 26 ? Art.Sip : Art.MugHold;
                    }
                    if (t < 10) return Art.Stand;
                    if (t < 110) return (t / 22) % 2 == 0 ? Art.PourA : Art.PourB;
                    foreach (var q in penguins)
                        if (q.State == COCOA && q.HabitPhase == 1 && q.Buddy == p && q.HabitT > 0 && q.HabitT < 30) return Art.MugGive;   // here you go
                    return t % 90 < 28 ? Art.Sip : Art.MugHold;
                }
                case SKETCH:
                {
                    int t = p.HabitT;
                    if (t < 10) return Art.Stand;
                    if (t < 230) return (t / 9) % 2 == 0 ? Art.DrawA : Art.DrawB;
                    if (t < 240) return Art.Stand;
                    return Art.ShowPage;
                }
                case SHARE: return p.HabitT < 150 ? ((p.HabitT / 14) % 2 == 0 ? Art.SitEatA : Art.SitEatB) : Art.Stand;
                case SNATCH:
                    if (p.HabitPhase == 1) return (p.HabitT / 14) % 2 == 0 ? Art.SitEatA : Art.SitEatB;   // all his
                    if (p.HabitT <= 24) return Art.FishCatch;                                          // got it!
                    return (p.HabitT / 6) % 2 == 0 ? Art.Slide : Art.SlideB;                           // wheee
                case PILLOW:
                    if (p.Tick < 56) return (p.Tick / 9) % 2 == 0 ? Art.FluffA : Art.FluffB;
                    if ((p.Tick >= 58 && p.Tick < 66) || (p.Tick >= 74 && p.Tick < 82)) return Art.Back;   // turning round
                    return Art.Stand;
                case GRUMP:
                    if (p.Tick <= 40) return p.Tick < 18 ? Art.YawnA : Art.YawnB;
                    if (Math.Abs(p.X - p.PrevX) < 0.2f) return Art.Grump;
                    return (p.Tick / 12) % 2 == 0 ? Art.GrumpA : Art.GrumpB;
                case SCARF: return p.Tick < 45 ? ((p.Tick / 7) % 2 == 0 ? Art.TypeA : Art.TypeB) : Art.Stand;
                case VISIT: return Art.Stand;
                case HOLD:
                    if (p.HoldPet) return (p.Tick / 14) % 2 == 0 ? Art.PetA : Art.PetB;
                    if (p.Buddy != null && Math.Abs(p.Buddy.X - p.X) < 80) return (p.Tick / 7) % 2 == 0 ? Art.WaveA : Art.WaveB;   // here they come!
                    return Art.Stand;
                case REPAIR: return (p.Tick / 6) % 2 == 0 ? Art.RepairA : Art.RepairB;
                case SHOWOFF:
                    if (p.Tick < 32)
                    {   // twirl: side, front, other side, back...
                        int k = (p.Tick / 4) % 4;
                        if (k == 1) return Art.Attention;
                        if (k == 3) return Art.Back;
                        if (k == 2) drawDir = -p.Dir;
                        return Art.Stand;
                    }
                    return Art.PoseB;                                                  // ta-da!
                case CLAP: return p.HopOff < 0 ? Art.ArmsUp : (p.Tick / 6) % 2 == 0 ? Art.WaveA : Art.WaveB;
                case ATTN:
                    switch (p.Attn)
                    {
                        case 1: return Art.Salute;
                        case 2: return Art.Doze;
                        case 3: return Art.PoseB;
                        case 4: return (p.Tick / 7) % 2 == 0 ? Art.WaveA : Art.WaveB;
                    }
                    return Art.Attention;
                case INSPECT:
                    if (Math.Abs(p.X - p.PrevX) > 0.3f) return (p.Tick / 7) % 2 == 0 ? Art.WalkA : Art.WalkB;
                    return p.Attn == 1 ? Art.Salute : Art.Stand;
                case CHECKPIP: return p.Tick < 64 ? ((p.Tick / 10) % 2 == 0 ? Art.PatA : Art.PatB) : Art.Stand;
                case SNEAK:
                    if (p.Timer > 0) return Art.Attention;                             // who, me?
                    return (p.Tick / 9) % 2 == 0 ? Art.TiptoeA : Art.TiptoeB;
                case ICEFISH:
                    switch (p.FishPhase)
                    {
                        case 0: return (p.FishT / 9) % 2 == 0 ? Art.BuildA : Art.BuildB;          // chipping at the ice
                        case 2: return (p.FishT / 4) % 2 == 0 ? Art.FishTug : Art.FishA;          // tug, tug!
                        case 3: if (p.FishT < 45) return Art.FishCatch;                            // look at this one!
                                return (p.FishT % 32) < 22 ? Art.SitEatA : Art.SitEatB;            // nom
                    }
                    if (p.FishNap) return Art.FishSleep;
                    return (p.FishT / 40) % 3 == 2 ? Art.FishB : Art.FishA;
                case FISHWATCH:
                {
                    if (p.HopOff < 0) return Art.ArmsUp;
                    var f = p.Job as Penguin;
                    if (f != null && f.FishNap) return (p.Tick / 35) % 2 == 0 ? Art.SitSleepA : Art.SitSleepB;   // dozing off too
                    if (f != null && f.FishPhase == 2) return Art.Sit;                                          // ooh!
                    return (p.Tick / 9) % 4 == 1 ? Art.SitNod : (p.Tick % 150 < 8 ? Art.SitBlink : Art.Sit);
                }
                case STARTLE:
                    if (p.HopOff < 0) return Art.ArmsUp;
                    return p.Tick < 40 ? Art.Stand : (p.Tick / 8) % 2 == 0 ? Art.PetA : Art.Stand;   // ...and laughs
                case GROOVE:
                    if (p == dj)
                    {   // Ziggy: on the decks... then a guitar solo
                        if ((grooveBeat / 16) % 2 == 1) return grooveBeat % 2 == 0 ? Art.GuitarA : Art.GuitarB;
                        return grooveBeat % 2 == 0 ? Art.TypeA : Art.TypeB;
                    }
                    if (p.Name == "Pebble") return grooveBeat % 2 == 0 ? Art.SwayL : Art.SwayR;     // a sleepy sway
                    if ((grooveBeat / 4) % 2 == 1) drawDir = -p.Dir;
                    switch ((grooveBeat + p.Name.Length) % 4) { case 0: case 2: return Art.ArmsUp; case 1: return Art.WaveA; default: return Art.WaveB; }
                case POSE: return p.PoseKind == 0 ? Art.PoseA : Art.PoseB;
                case PEEK: return p.Tick < 50 ? Art.Stand : (p.Tick / 7) % 2 == 0 ? Art.WaveA : Art.WaveB;
                case MOVIE:
                {
                    if (p.Dozing) return (p.Tick / 35) % 2 == 0 ? Art.SitSleepA : Art.SitSleepB;
                    if (p.HopOff < 0) return Art.ArmsUp;                                            // jumps up at the good bits
                    int ph = (p.Tick + p.Name.Length * 37) % 260;                                   // a fish now and then
                    if (ph < 70) return (ph % 32) < 22 ? Art.SitEatA : Art.SitEatB;
                    return ph % 120 < 8 ? Art.SitBlink : Art.Sit;
                }
                case DINE:
                case COOK:
                    if (p.Juggle > 0) return (p.Juggle / 6) % 2 == 0 ? Art.JuggleA : Art.JuggleB;   // whoa, whoa... got it
                    if (p.ThrowAnim > 0) return p.ThrowAnim > 8 ? Art.BuildA : Art.FlyA;    // scoop from the bucket... toss
                    if (p.State == DINE)
                    {   // sat at the table
                        if (p.Dozing) return (p.Tick / 35) % 2 == 0 ? Art.SitSleepA : Art.SitSleepB;
                        if (p.Fish > 0) return (p.EatT % 32) < 22 ? Art.SitEatA : Art.SitEatB;
                        if (p.Job is Dinner && ((Dinner)p.Job).Phase >= 2) return (p.Tick / 80) % 3 == 0 ? Art.Sit : Art.SitBlink;
                        return Art.Sit;
                    }
                    if (p.Dozing) return (p.Tick / 35) % 2 == 0 ? Art.SleepA : Art.SleepB;  // nodded off at the table
                    if (p.Fish > 0) return (p.EatT % 32) < 22 ? Art.EatA : Art.EatB;        // nom... gulp
                    if (p.Job is Dinner && ((Dinner)p.Job).Phase >= 2) return (p.Tick / 80) % 3 == 0 ? Art.Stand : Art.Blink;   // full and happy
                    return Art.Stand;
                case JEALOUS:
                    if ((p.Tick / 35) % 3 == 2) { drawDir = 1; return (p.Tick / 4) % 2 == 0 ? Art.ShakeL : Art.ShakeR; }   // stomp-stomp
                    return Art.Stand;
                case HELP: return Art.Stand;
                case SUMMON: return (p.Tick / 5) % 2 == 0 ? Art.FlyA : Art.FlyB;
                case FIGHT:
                    if (p.HitTimer > 0) return (p.HitTimer / 9) % 2 == 0 ? Art.DazedA : Art.DazedB;   // got one in the face
                    if (p.ThrowAnim > 8) return Art.WaveB;                                         // wind up...
                    if (p.ThrowAnim > 0) return Art.FlyA;                                          // ...and throw
                    if (p.ThrowCool < 30) return (p.Tick / 8) % 2 == 0 ? Art.BuildA : Art.BuildB;  // scooping up snow
                    return Art.Stand;
                case PARTY:
                {
                    if (party != null && p == party.Dj) return (ticks / 5) % 2 == 0 ? Art.TypeA : Art.TypeB;   // on the decks
                    if (p.Pose == 1) return p.Name == "Doodle" || p.Name == "Bubbles" ? Art.Tease : Art.Stand;   // sitting this round out
                    int beat = ticks / 10;                                   // everyone on the same beat
                    if ((beat / 4) % 2 == 1) drawDir = -p.Dir;
                    switch (beat % 4) { case 0: case 2: return Art.ArmsUp; case 1: return Art.WaveA; default: return Art.WaveB; }
                }
                case FOLLOW:
                    if (Math.Abs(p.X - p.PrevX) < 0.3f) return Art.Stand;        // not moving: wait in line
                    return (p.Tick / 7) % 2 == 0 ? Art.WalkA : Art.WalkB;
                case GOTO:
                    if (p.NextState == HUG) return (p.Tick / 5) % 2 == 0 ? Art.HugRunA : Art.HugRunB;   // flippers wide open!
                    return (p.Tick / 7) % 2 == 0 ? Art.WalkA : Art.WalkB;
                case READY:
                case ADMIRE: return Art.Stand;
                case WATCH:
                    if (p.ShakeTimer > 0)
                    {   // "no no no": body still, face turning left and right
                        drawDir = 1;
                        return (p.ShakeTimer / 4) % 2 == 0 ? Art.ShakeL : Art.ShakeR;
                    }
                    if (p.HopOff < 0) return Art.ArmsUp;
                    return p.TypeFrame == 0 ? Art.TypeA : Art.TypeB;
                case BUILD: return (p.Tick / 10) % 2 == 0 ? Art.BuildA : Art.BuildB;
                case TUG:
                {
                    bool straining = tug != null && (tug.Left.Contains(p) ? tug.BoostL > 0 : tug.BoostR > 0);
                    return (p.Tick / (straining ? 4 : 9)) % 2 == 0 ? Art.PullA : Art.PullB;
                }
                case YAWN: return p.Tick < 22 ? Art.YawnA : Art.YawnB;
                case SWAY:
                {   // lean the same way as the waving cursor
                    drawDir = 1;
                    float lean = (Zoom.CursorPos.X - swayCenter) / Math.Max(20f, swayAmp);
                    if (lean < -0.35f) return Art.SwayL;
                    if (lean > 0.35f) return Art.SwayR;
                    return Art.ArmsUp;
                }
            }
            if (p.HopOff < 0) return Art.ArmsUp;
            if (p.Tiptoe) return (p.Tick / 9) % 2 == 0 ? Art.TiptoeA : Art.TiptoeB;
            return (p.Tick / 8) % 2 == 0 ? Art.WalkA : Art.WalkB;
        }

        // ---------- group activities ----------

        bool Available(Penguin p)
        {
            return p.OnFloor && (p.State == WALK || p.State == LOOK) && p.HopOff == 0
                && p.Job == null && p.Base == null && p.Rider == null;
        }

        // Up to `max` free penguins on the same stretch of floor, nearest to a random leader first.
        static bool Friends(Penguin a, Penguin b) { return Family.AreFriends(a.Name, b.Name); }
        bool Rivals(Penguin a, Penguin b) { return Family.AreRivals(a.Name, b.Name) && !Truce(a, b); }

        // making up: a rival pair that has made up leaves each other alone for a while
        readonly Dictionary<string, int> truceUntil = new Dictionary<string, int>();
        static string PairKey(Penguin a, Penguin b) { return string.CompareOrdinal(a.Name, b.Name) < 0 ? a.Name + "|" + b.Name : b.Name + "|" + a.Name; }
        bool Truce(Penguin a, Penguin b) { int t; return truceUntil.TryGetValue(PairKey(a, b), out t) && ticks < t; }
        void MakeTruce(Penguin a, Penguin b, int len) { truceUntil[PairKey(a, b)] = ticks + len; }

        // Split a group into two balanced teams: friends together, rivals apart.
        static void SplitTeams(List<Penguin> group, List<Penguin> left, List<Penguin> right)
        {
            int cap = (group.Count + 1) / 2;
            foreach (var p in group)
            {
                int sl = 0, sr = 0;
                foreach (var q in left) sl += Pull(p, q);
                foreach (var q in right) sr += Pull(p, q);
                bool toLeft;
                if (left.Count >= cap) toLeft = false;
                else if (right.Count >= cap) toLeft = true;
                else if (sl != sr) toLeft = sl > sr;
                else toLeft = left.Count <= right.Count;
                (toLeft ? left : right).Add(p);
            }
        }
        static int Pull(Penguin a, Penguin b)
        {
            if (Family.AreFriends(a.Name, b.Name)) return 2;
            if (Family.AreRivals(a.Name, b.Name)) return -3;
            return 0;
        }

        // Somewhere to stand that isn't busy (for helpers and comforters).
        static bool Free(Penguin p)
        {
            return p.OnFloor && p.Job == null && p.Base == null && p.Rider == null && p.HopOff == 0
                && (p.State == WALK || p.State == LOOK || p.State == WAVE || p.State == DANCE);
        }

        static int HeadOf(Penguin p) { return p.Me.Small ? (int)Math.Round(Art.HeadH * Art.SmallScale) : Art.HeadH; }


        // ---------------------------------------------------------------- the book's buttons: do it, now
        Func<bool> forceTry;
        Func<string> forceFail;
        string forceName, forceMsg;
        bool forceOk;
        int forceUntil, forceSeq;
        readonly object fetchJob = new object();    // brought over for a button: waiting in place

        // Stop everything that's going on: every activity, get-together, errand and nap.
        void ClearStage()
        {
            if (ticks < shooUntil) shooUntil = ticks;                // come back out
            EndFight(null); EndTowers(); EndParty(); EndHug(); EndRace(null); ClearStrays(); EndGoodGame(); ggPending = null;
            EndHuddle(); EndPhoto(); EndBedtime(false); EndDinner(); EndMovie(); EndInspect(); EndTug(null); EndParade(false);
            if (snow != null && snow.Stage < 4 && !snow.Melting) RemoveSnowman();
            FrostSide(delegate { EndHug(); EndHuddle(); EndPhoto(); EndBedtime(false); EndDinner(); EndParade(false); });
            foreach (var m in meetings.ToArray()) EndMeeting(m);
            EndGigs();
            judgeAt = 0;
            foreach (var p in penguins)
            {
                if (p.State == HELD || p.State == OFF || p.State == THROWN || p.State == FALL) continue;
                if (p.Hole != null || p.State == ICEFISH) EndFishing(p, false);
                bool riding = p.Base != null;
                Detach(p);
                if (p.Rider != null && p.Rider.Base == p) p.Rider.Base = null;
                p.Rider = null;
                p.HopOnto = null; p.Target = null; p.MakeUpWith = null; p.Buddy = null; p.CatchWho = null; p.Catcher = null; p.HelpedBy = null;
                p.HoldPet = false; p.Shiver = 0; p.Pose = 0; p.Attn = 0; p.Dozing = false; p.HugNap = false; p.Wobbly = false;
                p.PendingSlide = false; p.SlideFail = false; p.Tiptoe = false; p.Pillow = false; p.FishNap = false;
                p.HopOff = 0; p.HopV = 0; p.Tick = 0;
                if (riding || (!p.OnFloor && !StandsOnSurface(p) && p.State != FLY && p.State != CLIMB)) { StartFalling(p, false); continue; }
                if (p.State != WALK && p.State != FLY && p.State != CLIMB && p.State != SLIDE) { p.State = LOOK; p.Timer = 40; }
            }
        }

        // Do this now: clear the stage, bring whoever's needed over, and keep trying for a few seconds.
        void Force(string name, Action prep, Func<bool> attempt, Func<string> fail)
        {
            ReleaseFetched();
            ClearStage();
            if (prep != null) prep();
            forceName = name; forceTry = attempt; forceFail = fail; forceUntil = ticks + 450;
            ForceStep();
        }

        void ForceStep()
        {
            if (forceTry == null) return;
            bool waiting = penguins.Exists(q => q.Job == fetchJob && (q.State == GOTO || q.State == SUMMON || q.State == FLY || q.State == FALL || q.State == CLIMB));
            if (!waiting)
            {
                foreach (var q in penguins) if (q.Job == fetchJob) { q.Job = null; q.State = LOOK; q.Timer = 60; q.Tick = 0; }
                if (forceTry()) { ForceDone(true, "Started: " + forceName); return; }
            }
            if (ticks >= forceUntil) ForceDone(false, forceFail != null ? forceFail() : "Couldn't get " + forceName + " going.");
        }

        void ForceDone(bool ok, string msg)
        {
            forceTry = null; forceOk = ok; forceMsg = msg; forceSeq++;
            ReleaseFetched();
        }

        void ReleaseFetched()
        {
            foreach (var q in penguins) if (q.Job == fetchJob) { q.Job = null; q.State = LOOK; q.Timer = 30; q.Tick = 0; }
        }

        bool Did(Action a) { string b = Snapshot(); a(); return Snapshot() != b; }

        // Bring a penguin over (walking, or flying if it has to) to wait at x on the floor.
        void Fetch(Penguin p, float x)
        {
            if (p == null || p.State == HELD || p.State == OFF) return;
            var wa = WorkAreaAt(x);
            SendTo(p, fetchJob, Clamp(x, wa.Left + 30, wa.Right - 30), p.Dir, LOOK);
            if (p.State == GOTO && Math.Abs(p.TargetX - p.X) > 140) Summon(p);     // a long way: fly over, it's urgent
        }

        void ToFloor(Penguin p) { if (p != null && !p.OnFloor) Fetch(p, p.X); }

        // ...to somewhere between minOk and maxOk from `a` on its floor (d from it, whichever side has room), unless it's there already.
        void FetchNear(Penguin p, Penguin a, float d, float maxOk, float minOk = 0)
        {
            if (p == null || a == null) return;
            ToFloor(a);
            float dx = Math.Abs(p.X - a.X);
            if (a.OnFloor && SameFloor(p, a) && dx >= minOk && dx <= maxOk) return;
            var wa = WorkAreaAt(a.X);
            int side = p.X >= a.X ? 1 : -1;
            if (a.X + side * d > wa.Right - 40 || a.X + side * d < wa.Left + 40) side = -side;
            Fetch(p, a.X + side * d);
        }

        // Gather the family around someone (for an inspection, the rounds...).
        void Gather(Penguin a, float within, float margin)
        {
            if (a == null) return;
            ToFloor(a);
            var wa = WorkAreaAt(a.X);
            float ax = Clamp(a.X, wa.Left + margin, wa.Right - margin);
            if (Math.Abs(ax - a.X) > 1) Fetch(a, ax);
            int i = 0;
            foreach (var q in penguins)
            {
                if (q == a || !IsCore(q)) continue;
                if (!(q.OnFloor && a.OnFloor && SameFloor(q, a) && Math.Abs(q.X - ax) < within)) Fetch(q, ax + (i % 2 == 0 ? -1 : 1) * (90 + 40 * (i / 2)));
                i++;
            }
        }

        // ---------------------------------------------------------------- the Floppers' own family time
        static bool IsHead(Penguin q) { return q.Me.Leader || q.Name == "Bubbles"; }
        static bool IsMum(Penguin q) { return q.Name == "Waddles" || q.Name == "Juniper"; }

        void SwapFrost()
        {
            var a = huddle; huddle = fHuddle; fHuddle = a;
            var b = photo; photo = fPhoto; fPhoto = b;
            var c = bedtime; bedtime = fBedtime; fBedtime = c;
            var d = dinner; dinner = fDinner; fDinner = d;
            var e = hug; hug = fHug; fHug = e;
            var f = parade; parade = fParade; fParade = f;
        }

        // Run family-activity code for the Floppers' side instead of the family's.
        void FrostSide(Action a)
        {
            SwapFrost(); frostTurn = true;
            try { a(); }
            finally { frostTurn = false; SwapFrost(); }
        }


        // ================================================================ the cycle
        // Things take turns: pair time (a few two-penguin get-togethers, several at once), then a family event
        // (each family does one of its own at home, at the same time), pair time again, then something for both
        // families together. Each category comes out of its own list, and nothing in a list comes round again until
        // everything in it has had its turn. Something that can't happen right now waits at the front of the line.
        class PairEv { public string Name, Who; public Func<bool> Can; public Action Prep; public Func<bool> Go; public int Copies = 1; public bool Gated, Frost; public List<PairEv> Subs; }   // Frost: needs the Floppers on
        readonly List<PairEv> pairEvents = new List<PairEv>();
        readonly List<PairEv> pairList = new List<PairEv>();
        readonly List<int> famList = new List<int>(), froList = new List<int>(), bothList = new List<int>();
        readonly Dictionary<object, int> notBefore = new Dictionary<object, int>();   // couldn't get going: not again for a bit
        int cyclePhase, phaseAt, phasePairs, famPick = -1, froPick = -1, bothPick = -1, froRetryUntil;
        bool phaseLive;
        int jointForce;                           // 1: the neighbours come along; -1: each family on its own; 0: the feud decides
        PairEv pending, lastPair; int pendingUntil;
        static readonly object pairJob = new object();   // brought over for a pair event
        const int PairWindow = 1650, PairMax = 2, RestTicks = 600;
        static readonly string[] PhaseNames = { "pair time", "a family event", "pair time", "both families together" };
        static readonly int[] FamKinds = { 0, 3, 4, 5, 6, 8, 9, 10, 11, 12, 13, 14, 15, 30 };
        static readonly int[] FroKinds = { 0, 1, 2, 3, 4, 5, 16, 17, 18, 19, 20, 21 };
        static readonly int[] BothKinds = { 101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116 };
        public static string BothName(int k)
        {
            switch (k)
            {
                case 101: return "Tug of war"; case 102: return "Snowball fight"; case 103: return "Tower race"; case 104: return "Dance-off";
                case 105: return "Big huddle"; case 106: return "Big group hug"; case 107: return "Everyone's photo"; case 108: return "Dinner together";
                case 109: return "Truce picnic"; case 110: return "Snowman build-off"; case 111: return "Slide relay"; case 112: return "Fort siege";
                case 113: return "Fishing contest"; case 114: return "Talent show"; case 115: return "Giant tower"; case 116: return "Flipmas";
            }
            return "?";
        }

        static void Shuffle<T>(List<T> l, Random r) { for (int i = l.Count - 1; i > 0; i--) { int j = r.Next(i + 1); T t = l[i]; l[i] = l[j]; l[j] = t; } }

        // Refill a list (shuffled; the end of the list is next) once it's empty.
        void Refill(List<int> l, int[] kinds, int last, Func<int, bool> possible = null)
        {
            if (l.Count > 0 && (possible == null || l.Exists(k => possible(k)))) return;
            l.Clear();                                           // (what was left can't happen at the moment: it sits this round out)
            foreach (var k in kinds) if (possible == null || possible(k)) l.Add(k);
            if (l.Count == 0) return;
            Shuffle(l, rnd);
            if (l[l.Count - 1] == last && l.Count > 1) l.Reverse();
        }

        // Bring p over next to `to` (d away), for a pair event.
        void Bring(Penguin p, Penguin to, float d, float okMin, float okMax)
        {
            if (p == null || to == null || !Available(p) || !Available(to)) return;
            float dist = Math.Abs(p.X - to.X);
            if (Math.Abs(p.Y - to.Y) <= 1 && p.OnFloor == to.OnFloor && dist >= okMin && dist <= okMax) return;
            var wa = WorkAreaAt(to.X);
            int side = p.X < to.X ? -1 : 1;
            if (to.X + side * d < wa.Left + 30 || to.X + side * d > wa.Right - 30) side = -side;
            SendTo(p, pairJob, Clamp(to.X + side * d, wa.Left + 30, wa.Right - 30), -side, LOOK);
            if (p.State == GOTO && (Math.Abs(p.TargetX - p.X) > 400 || !p.OnFloor || !to.OnFloor || Math.Abs(p.Y - to.Y) > 1)) Summon(p);
        }

        PairEv Pair(string name, string who, Func<bool> can, Action prep, Func<bool> go)
        {
            var e = new PairEv { Name = name, Who = who, Can = can, Prep = prep, Go = go };
            pairEvents.Add(e);
            return e;
        }

        static PairEv Sub(string name, string who, Func<bool> can, Action prep, Func<bool> go)
        {
            return new PairEv { Name = name, Who = who, Can = can, Prep = prep, Go = go };
        }

        // One slot in the list shared by a few related events: each time, the next in line that can happen right now.
        PairEv Bundle(string name, string who, int copies, params PairEv[] subs)
        {
            var line = new List<PairEv>(subs);
            PairEv chosen = null;
            var e = Pair(name, who, delegate { return line.Exists(x => x.Can()); },
                delegate
                {
                    chosen = line.Find(x => x.Can());
                    if (chosen == null) return;
                    line.Remove(chosen); line.Add(chosen);             // to the back of the line
                    if (chosen.Prep != null) chosen.Prep();
                },
                delegate { return chosen != null && chosen.Go(); });
            e.Copies = copies;
            e.Subs = line;
            return e;
        }

        bool Free2(string a, string b) { var x = Core(a); var y = Core(b); return x != null && y != null && Available(x) && Available(y) && x.Rider == null && y.Rider == null; }

        void InitPairs()
        {
            // across the fence
            Func<int, Func<bool>> meetCan = delegate (int k)
            {
                return delegate
                {
                    if (!frostOn || meetings.Exists(m => m.Kind == k)) return false;
                    if (k >= MeetCute && k <= Balcony && meetings.Exists(m => m.Kind >= MeetCute && m.Kind <= Balcony)) return false;
                    if (k == MeetCute ? romance != 0 : k > MeetCute && romance == 0) return false;
                    if (k != Balcony && meetings.FindAll(m => m.Spot >= 0).Count >= 3) return false;
                    return Free2(MeetPairs[k][0], MeetPairs[k][1]) || (k == Balcony && Core("Pearl") != null && OnBalcony(Core("Pearl")) && Core("Pip") != null && Available(Core("Pip")));
                };
            };
            Func<int, Func<bool>> meetGo = delegate (int k) { return delegate { TryMeeting(k); return meetings.Exists(m => m.Kind == k); }; };
            foreach (var k in new[] { LeadersMeet, RaceMeet, SnackMeet, ArtMeet, TeaMeet, MeetCute, DateMeet, Balcony })
            {
                int kk = k;
                var e = Pair(char.ToUpper(MeetNames[k][0]) + MeetNames[k].Substring(1), MeetPairs[k][0] + " & " + MeetPairs[k][1], meetCan(kk),
                             delegate { ToFloor(Core(MeetPairs[kk][0])); if (kk != Balcony) ToFloor(Core(MeetPairs[kk][1])); }, meetGo(kk));
                e.Frost = true;
                if (k == DateMeet) e.Copies = 2;          // the story moves along
                if (k >= MeetCute) e.Gated = true;        // only when the story's there (or Pearl's up on a window)
            }
            // the family's own. Pip's habits share three slots (two with Ziggy, one with Waddles), taking turns,
            // so he isn't in half of everything.
            Func<bool> zp = delegate { return Leader() != null && Little() != null && Free2(Leader().Name, Little().Name); };
            Bundle("Ziggy & Pip", "a check-in, a sneak-up, a piggyback or a slide lesson, in turn", 2,
                Sub("Checking on Pip", "Ziggy → Pip", zp, delegate { Bring(Little(), Leader(), 320, 210, 950); }, TryCheckPip),
                Sub("Sneaking up", "Pip → Ziggy", zp, delegate { Bring(Little(), Leader(), 250, 60, 430); }, TrySneak),
                Sub("Piggyback", "Pip on Ziggy", zp, delegate { Bring(Little(), Leader(), 70, 0, 150); }, TryPiggyback),
                Sub("Slide lesson", "Ziggy → Pip", zp, delegate { Bring(Little(), Leader(), 70, 0, 140); }, TrySlideLesson));
            Bundle("Waddles & Pip", "the scarf or Pip's own parade, in turn", 1,
                Sub("Lending the scarf", "Waddles → Pip", delegate { return !scarfOnPip && Little() != null && Free2("Waddles", Little().Name); },
                    delegate { scarfSince = -100000; Bring(Little(), Core("Waddles"), 220, 0, 580); }, delegate { return Did(TryScarf); }),
                Sub("Pip's own parade", "Pip (+ Waddles)", delegate { return !music && Little() != null && Available(Little()) && parade == null; },
                    null, delegate { return Did(TryPipParade); }));
            var snowball = Pair("Sneak snowball", "two rivals", delegate { return frostOn; },
                 delegate
                 {
                     foreach (var pr in Family.RivalPairs)
                     {
                         var x = Core(pr[0]); var y = Core(pr[1]);
                         if (x != null && y != null && Rivals(x, y) && Available(x) && Available(y)) { Bring(y, x, 260, 130, 400); break; }
                     }
                 },
                 delegate { TryAmbush(); return penguins.Exists(q => q.State == AMBUSH); });
            snowball.Frost = true;
            // pairs at home: the family's, then the Floppers'
            Func<int, Func<bool>> duoCan = delegate (int k)
            {
                return delegate
                {
                    return !meetings.Exists(m => m.Kind == k) && (frostOn || Array.IndexOf(FrostNames, MeetPairs[k][0]) < 0)
                        && DuoFree(Core(MeetPairs[k][0])) && DuoFree(Core(MeetPairs[k][1]));
                };
            };
            foreach (var row in new[] {
                new object[] { "Wobble's ramp", "Wobble → Puddle", RampDuo }, new object[] { "A fish for Pebble", "Waddles → Pebble", FishDuo },
                new object[] { "Race you, Ziggy", "Puddle vs Ziggy", ZigRace }, new object[] { "Toolbox nap", "Pebble on Wobble's toolbox", ToolNap },
                new object[] { "Salute lesson", "Bubbles → Pearl", SaluteDuo }, new object[] { "A scarf for Bubbles", "Juniper → Bubbles", KnitDuo },
                new object[] { "Push-up contest", "Bolt vs Bubbles", PushDuo }, new object[] { "Snack heist", "Mochi → Juniper", SnackDuo },
                new object[] { "Sketching Mochi", "Doodle → Mochi", SketchDuo } })
            {
                int kk = (int)row[2];
                var de = Pair((string)row[0], (string)row[1], duoCan(kk), delegate { ToFloor(Core(MeetPairs[kk][0])); ToFloor(Core(MeetPairs[kk][1])); },
                     delegate { return StartDuo(kk); });
                de.Frost = kk >= SaluteDuo;
            }
            Pair("Doodle's painting", "Doodle, on her own", duoCan(DrawSolo), delegate { ToFloor(Core("Doodle")); },
                 delegate { return StartDuo(DrawSolo); }).Frost = true;
            Pair("Turbo piggyback", "Pearl on Bolt", delegate { return frostOn && Free2("Bolt", "Pearl"); },
                 delegate { Bring(Core("Pearl"), Core("Bolt"), 70, 0, 150); }, TryTurbo).Frost = true;
        }

        void RefillPairs()
        {
            if (pairEvents.Count == 0) InitPairs();
            pairList.Clear();
            foreach (var e in pairEvents) if (frostOn || !e.Frost) for (int i = 0; i < e.Copies; i++) pairList.Add(e);
            Shuffle(pairList, rnd);
            if (pairList.Count > 1 && pairList[pairList.Count - 1] == lastPair) pairList.Reverse();
        }

        bool Ready(object key) { int t; return !notBefore.TryGetValue(key, out t) || ticks >= t; }

        // Two-penguin things that are going on right now
        int PairsRunning()
        {
            int n = meetings.FindAll(m => m.Kind != Judge && m.Kind != Picnic).Count + (race != null ? 1 : 0) + (parade != null && parade.Kid ? 1 : 0);
            foreach (var q in penguins)
                if (q.State == CHECKPIP || q.State == SNEAK || q.State == HOPUP || q.State == RIDE || q.State == AMBUSH || q.State == SCARF || q.PendingSlide) n++;
            return n;
        }

        void NextPair()
        {
            if (pairList.Count == 0 || pairList.TrueForAll(e => (e.Gated && !e.Can()) || (e.Frost && !frostOn))) RefillPairs();   // a new round (what's left can't happen yet)
            for (int i = pairList.Count - 1; i >= 0; i--)
            {
                var e = pairList[i];
                if (!Ready(e) || !e.Can()) continue;
                pairList.RemoveAt(i);
                pending = e; pendingUntil = ticks + 420;
                if (e.Prep != null) e.Prep();
                return;
            }
        }

        void StepPending()
        {
            bool walking = penguins.Exists(q => q.Job == pairJob && (q.State == GOTO || q.State == SUMMON || q.State == FLY || q.State == FALL || q.State == CLIMB));
            if (!walking)
            {
                foreach (var q in penguins) if (q.Job == pairJob) { q.Job = null; q.State = LOOK; q.Timer = 60; q.Tick = 0; }
                if (pending.Go()) { lastPair = pending; pending = null; phasePairs++; return; }
            }
            if (ticks >= pendingUntil)
            {   // didn't work out: it's first in line next time, after a little while
                pairList.Add(pending); notBefore[pending] = ticks + 1500; pending = null;
                foreach (var q in penguins) if (q.Job == pairJob) { q.Job = null; q.State = LOOK; q.Timer = 30; q.Tick = 0; }
            }
        }

        void NextPhase()
        {
            cyclePhase = (cyclePhase + 1) % 4; phaseAt = ticks; phasePairs = 0; phaseLive = false; jointForce = 0;
            famPick = froPick = bothPick = -1;
        }

        // A family event: each family picks one of its own, and they both get going at once (at home).
        bool StartFam(int k)
        {
            jointForce = -1;
            switch (k)
            {
                case 0: if (snow != null) return false; StartSnowman(); break;
                case 3: StartSoloTower(); break;
                case 4: StartHuddle(); break;
                case 5: StartPhoto(); break;
                case 6: StartDinner(); break;
                case 8: StartParade(); break;
                case 9: StartGroupHug(); break;
                case 30: return TryInspect();
                default: StartGig(k); break;
            }
            return GroupBusy();
        }

        bool StartFro(int k)
        {
            bool ok = false;
            jointForce = -1;
            twinStart = true;
            try
            {
                FrostSide(delegate
                {
                    switch (k)
                    {
                        case 0: StartHuddle(); break;
                        case 1: StartPhoto(); break;
                        case 2: StartDinner(); break;
                        case 3: StartSoloTower(); break;
                        case 4: StartGroupHug(); break;
                        case 5: StartParade(); break;
                        default: StartGig(k); break;
                    }
                });
            }
            finally { twinStart = false; }
            ok = TwinOn();
            if (ok) twinOf = null;
            return ok;
        }

        // Take the next one in the list that can get going (trying a few); it leaves the list once it's started.
        int TakeTurn(List<int> l, int[] kinds, Func<int, bool> start)
        {
            Refill(l, kinds, -1, l == bothList ? (Func<int, bool>)CanBoth : null);
            if (l.Count == 0) return -1;
            for (int i = l.Count - 1, tries = 0; i >= 0 && tries < 4; i--)
            {
                int k = l[i];
                if (!Ready(k + (l == froList ? 1000 : 0))) continue;
                tries++;
                if (start(k)) { l.RemoveAt(i); return k; }
                notBefore[k + (l == froList ? 1000 : 0)] = ticks + 900;
            }
            return -1;
        }

        bool CanBoth(int k)
        {
            if (k == 116) return true;                     // Flipmas: the Waddlers have it on their own if the Floppers are off
            if (k == 109) return frostOn && romance > 0 && dates >= 4;
            if (k >= 110) return frostOn;
            return true;
        }

        bool StartBoth(int k)
        {
            if (!CanBoth(k)) return false;
            bool joint = (k >= 105 && k <= 108) || k == 115;
            jointForce = joint ? 1 : 0;
            switch (k)
            {
                case 101: StartTug(true); break;
                case 102: StartFight(true); break;
                case 103: StartTower(true); break;
                case 115: StartJointTower(); break;
                case 104: StartParty(true); break;
                case 105: StartHuddle(); break;
                case 106: StartGroupHug(); break;
                case 107: StartPhoto(); break;
                case 108: StartDinner(); break;
                case 109: TryMeeting(Picnic); return meetings.Exists(m => m.Kind == Picnic);
                case 116: return StartFlipmas();
                case 110: case 111: case 112: case 113: case 114: return StartBothGig(k - 110 + 22);
            }
            bool ok = GroupBusy();
            if (ok && joint && frostOn && feud >= 40)
            {   // together, grudgingly
                var z = Core("Ziggy"); var b = Core("Bubbles");
                if (z != null) Say(z, BubbleArt.Grr, 50);
                if (b != null) Say(b, BubbleArt.Grr, 50);
            }
            return ok;
        }

        void UpdateCycle()
        {
            if (pairEvents.Count == 0) InitPairs();
            int t = ticks - phaseAt;
            bool blocked = forceTry != null || ticks < shooUntil || movie != null || (cyclePhase % 2 == 0 ? inspect != null : music && t < RestTicks + 2000);   // (music: they groove a while first)
            if (pending != null && ticks % 5 == 0) StepPending();
            if (cyclePhase % 2 == 0)
            {   // pair time (paused while something bigger's on: bedtime, dinner at six, a button in the book)
                bool bigOn = GroupBusy() && !(race != null || (parade != null && parade.Kid));
                if (bigOn || blocked) { phaseAt++; return; }
                if (t < PairWindow)
                {
                    if (pending == null && t > 90 && ticks % 25 == 0 && PairsRunning() < PairMax) NextPair();
                }
                else if (pending == null && (PairsRunning() == 0 || t > PairWindow + 900)) NextPhase();
                return;
            }
            if (!phaseLive)
            {   // a breather first, then the event
                if (blocked || GroupBusy() || ((PairsRunning() > 0 || StillBusy()) && t < RestTicks + 3000) || t < RestTicks || ticks % 50 != 0) return;   // everyone finishes first
                if (cyclePhase == 1)
                {
                    famPick = TakeTurn(famList, FamKinds, StartFam);
                    if (frostOn) { froPick = TakeTurn(froList, FroKinds, StartFro); froRetryUntil = ticks + 600; }
                    phaseLive = famPick >= 0 || froPick >= 0;
                }
                else
                {
                    bothPick = TakeTurn(bothList, BothKinds, StartBoth);
                    phaseLive = bothPick >= 0;
                }
                if (!phaseLive && t > RestTicks + 1800) NextPhase();      // nothing could get going: move along
                return;
            }
            if (cyclePhase == 1 && frostOn && froPick < 0 && ticks < froRetryUntil && ticks % 50 == 25)
                froPick = TakeTurn(froList, FroKinds, StartFro);           // the Floppers weren't ready: try again
            if (cyclePhase == 1 && famPick < 0 && froPick >= 0 && ticks < froRetryUntil && ticks % 50 == 0)
                famPick = TakeTurn(famList, FamKinds, StartFam);
            if (!GroupBusy() && inspect == null && !meetings.Exists(m => m.Kind == Picnic)) { lastBusy = ticks; NextPhase(); }
        }

        public string CycleNow()
        {
            string ph = PhaseNames[cyclePhase];
            if (cyclePhase % 2 == 0)
            {
                int left = Math.Max(0, PairWindow - (ticks - phaseAt));
                return ph + (left > 0 ? " (" + (left / 33) + " s left)" : " (finishing up)") + (pending != null ? " · getting " + pending.Name + " going" : "");
            }
            if (!phaseLive) return ph + " (in a moment)";
            if (cyclePhase == 1) return ph + ": " + (famPick >= 0 ? FamName(famPick) : "—") + (frostOn ? " / " + (froPick >= 0 ? FroName(froPick) : "—") : "");
            return ph + ": " + BothName(bothPick);
        }

        public static string FamName(int k)
        {
            switch (k)
            {
                case 0: return "Build a snowman"; case 3: return "Penguin tower"; case 4: return "Family huddle"; case 5: return "Family photo"; case 6: return "Family dinner";
                case 8: return "Follow Ziggy"; case 9: return "Group hug"; case 30: return "Troop inspection";
                case 10: return "Pebble's storytime"; case 11: return "Waddles' sing-along"; case 12: return "Wobble's snow fort";
                case 13: return "Puddle's slide train"; case 14: return "Ziggy's concert"; case 15: return "Pip's copycat";
            }
            return "?";
        }
        public static string FroName(int k)
        {
            switch (k)
            {
                case 0: return "Huddle"; case 1: return "Photo"; case 2: return "Dinner"; case 3: return "Tower"; case 4: return "Hug"; case 5: return "Follow Bubbles";
                case 16: return "Bubbles' drill"; case 17: return "Juniper's knitting circle"; case 18: return "Bolt's workout";
                case 19: return "Doodle's portrait"; case 20: return "Mochi's taste test"; case 21: return "Pearl's hide and seek";
            }
            return "?";
        }

        bool TwinOn() { return fHuddle != null || fPhoto != null || fBedtime != null || fDinner != null || fHug != null || fParade != null || gigs.Exists(g => g.Frost) || towers.Exists(t => t.Frost); }

        // Which family-only activity is the family doing right now? (-1 none or the Floppers are in it, -2 a game without them)
        int FamilyActivity(out object what)
        {
            what = null;
            int frostIn = 0;
            foreach (var q in penguins) if (IsFrost(q) && q.Job != null && !(q.Job is Penguin) && !(q.Job is Meeting)) frostIn++;
            if (frostIn >= 2) return -1;
            if (huddle != null) { what = huddle; return 0; }
            if (photo != null) { what = photo; return 1; }
            if (dinner != null) { what = dinner; return 2; }
            if (bedtime != null) { what = bedtime; return 3; }
            if (hug != null && hug.Auto) { what = hug; return 4; }
            if (parade != null && !parade.Kid) { what = parade; return 5; }
            foreach (var gz in gigs) if (!gz.Frost) { what = gz; return -2; }       // someone's show: the Floppers do their own thing
            if (snow != null && snow.Stage < 4 && !snow.Melting) { what = snow; return -2; }
            if (tug != null) { what = tug; return -2; }
            if (fight != null) { what = fight; return -2; }
            if (towers.Count > 0) { what = towers[0]; return -2; }
            if (party != null) { what = party; return -2; }
            return -1;
        }

        void TryTwin()
        {
            object what;
            int kind = FamilyActivity(out what);
            if (kind == -1 || what == twinOf) return;
            if (kind != 3 && !(kind == 2 && !(phaseLive && cyclePhase == 1))) return;    // (the cycle picks their own family events)
            if (kind == -2)
            {   // their own pick, while the family plays a game without them: each in turn
                if (frostBag.Count == 0)
                {
                    frostBag.AddRange(new[] { 0, 1, 4, 5, 16, 17, 18, 19, 20, 21 });   // their family time, and each one's own
                    for (int i = frostBag.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); int t = frostBag[i]; frostBag[i] = frostBag[j]; frostBag[j] = t; }
                    if (frostBag[frostBag.Count - 1] == lastFrostPick) frostBag.Reverse();
                }
                kind = frostBag[frostBag.Count - 1];
            }
            bool idleBed = bedtime != null && bedtime.Idle;
            twinStart = true;
            try
            {
                FrostSide(delegate
                {
                    switch (kind)
                    {
                        case 0: StartHuddle(); break;
                        case 1: StartPhoto(); break;
                        case 2: StartDinner(); break;
                        case 3: StartBedtime(idleBed); break;
                        case 4: StartGroupHug(); break;
                        case 16: case 17: case 18: case 19: case 20: case 21: StartGig(kind); break;
                        default: StartParade(); break;
                    }
                });
            }
            finally { twinStart = false; }
            if (TwinOn())
            {
                twinOf = what;
                if (frostBag.Count > 0 && frostBag[frostBag.Count - 1] == kind) { frostBag.RemoveAt(frostBag.Count - 1); lastFrostPick = kind; }
            }
            else
            {
                twinCool = ticks + 150;                 // not enough of them free: try again in a moment
                if (kind >= FrostGigFirst && frostBag.Count > 1 && frostBag[frostBag.Count - 1] == kind)
                {   // the host's busy: someone else's turn first
                    frostBag.RemoveAt(frostBag.Count - 1); frostBag.Insert(0, kind);
                }
            }
        }

        // A family doing something on its own does it at home: the family in the left third of the screen,
        // the Floppers in the right third (the middle third is shared ground). Both together: wherever it was.
        float TurfX(float x, float half, List<Penguin> crew)
        {
            if (!frostOn || crew == null || crew.Count == 0) return x;
            bool fro = crew.Exists(IsFrost), fam = crew.Exists(q => !IsFrost(q));
            if (fro && fam) return x;
            float lo, hi; Span(out lo, out hi);
            float third = (hi - lo) / 3;
            float c = fro ? hi - third / 2 : lo + third / 2;
            float min = (fro ? lo + third : lo) + half + 20, max = (fro ? hi : hi - third) - half - 20;   // still within its own two-thirds
            return min > max ? (lo + hi) / 2 : Clamp(c, min, max);
        }


        // ---------------------------------------------------------------- personal space
        // Walking past each other is fine; standing still on top of each other isn't. Whoever's just idling
        // (and got there last) wanders off a few steps. Penguins in the same activity are spaced by its own layout.
        static bool Moving(int s)
        {
            switch (s)
            {
                case FALL: case WALK: case FLY: case SLIDE: case HELD: case THROWN: case CLIMB: case OFF: case GOTO: case FOLLOW:
                case RACE: case CATCH: case SLEEPWALK: case SNEAK: case TOGETHER: case HOPUP: case RIDE: case SUMMON: case TUG:
                    return true;
            }
            return false;
        }

        static bool StandingStill(Penguin p)
        {
            return p.OnFloor && p.Base == null && p.Rider == null && p.HopOff == 0 && !Moving(p.State);
        }

        // Just idling about on its own: free to shuffle along.
        static bool Idling(Penguin p)
        {
            if (p.Job != null || p.Visits != null) return false;
            switch (p.State)
            {
                case LOOK: case WAVE: case SLEEP: case DANCE: case IDLE: case LISTEN: case GROOVE: case CURIOUS: case YAWN:
                case REPAIR: case GOGGLE: case HATFIX: case SHOWOFF: case POSE: case BLINK:
                    return true;
            }
            return false;
        }

        static float BodyW(Penguin p) { return p.Me.Small ? 19f : 23f; }
        static float Gap(Penguin a, Penguin b) { return (BodyW(a) + BodyW(b)) / 2 + 3; }

        // Together on purpose: the same activity, or one visiting / hugging / helping / teasing the other.
        static bool Together(Penguin a, Penguin b)
        {
            return a.Job == b || b.Job == a || (a.Job != null && a.Job == b.Job) || a.Buddy == b || b.Buddy == a
                || a.Target == b || b.Target == a || a.MakeUpWith == b || b.MakeUpWith == a || a.HelpedBy == b || b.HelpedBy == a
                || a.CatchWho == b || b.CatchWho == a || a.HopOnto == b || b.HopOnto == a;
        }

        bool Crowded(Penguin p)
        {
            foreach (var q in penguins)
                if (q != p && SameFloor(p, q) && StandingStill(q) && Math.Abs(q.X - p.X) < Gap(p, q) && !Together(p, q)) return true;
            return false;
        }

        void PersonalSpace()
        {
            for (int i = 0; i < penguins.Count; i++)
            {
                var p = penguins[i];
                if (!StandingStill(p)) continue;
                for (int j = i + 1; j < penguins.Count; j++)
                {
                    var q = penguins[j];
                    if (!StandingStill(q) || !SameFloor(p, q) || Math.Abs(q.X - p.X) >= Gap(p, q) - 2 || Together(p, q)) continue;
                    if (ticks < treeUntil && p.State == SLEEP && q.State == SLEEP) continue;   // snuggled up asleep round the Flipmas tree: leave them be
                    bool mp = Idling(p), mq = Idling(q);
                    if (!mp && !mq) continue;                            // two activities' own spots: their layouts keep them apart
                    var m = mp && mq ? (p.Tick <= q.Tick ? p : q) : mp ? p : q;   // the newcomer moves
                    var o = m == p ? q : p;
                    int dir = m.X > o.X ? 1 : m.X < o.X ? -1 : (rnd.Next(2) == 0 ? 1 : -1);
                    var wa = WorkAreaAt(m.X);
                    if (m.X + dir * 40 > wa.Right - 10 || m.X + dir * 40 < wa.Left + 10) dir = -dir;   // no room that way
                    m.State = WALK; m.Tick = 0; m.Dir = dir; m.Cooldown = Math.Max(m.Cooldown, 45); m.Timer = 0;
                    return;                                              // one at a time
                }
            }
        }

        static bool IsCore(Penguin p) { return Array.IndexOf(CoreNames, p.Name) >= 0; }
        static bool IsFrost(Penguin p) { return Array.IndexOf(FrostNames, p.Name) >= 0; }
        int OwnCount() { int n = 0; foreach (var q in penguins) if (!IsFrost(q)) n++; return n; }

        // The whole desktop, left to right: the family lives in the left third, the Floppers in the right,
        // and the middle is shared ground.
        void Span(out float lo, out float hi)
        {
            lo = float.MaxValue; hi = float.MinValue;
            foreach (var wa in workAreas) { lo = Math.Min(lo, wa.Left); hi = Math.Max(hi, wa.Right); }
        }

        // Wandering about: don't stray too far into the other family's side.
        void HomeSide(Penguin p)
        {
            bool frost = IsFrost(p);
            if (p.Job != null || (!frost && !IsCore(p))) return;
            float lo, hi; Span(out lo, out hi);
            float third = (hi - lo) / 3;
            if (!frost && p.Dir == 1 && p.X > hi - third) p.Dir = -1;
            else if (frost && p.Dir == -1 && p.X < lo + third) p.Dir = 1;
        }

        static bool LoadFrostOn()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(SettingsKey))
                    return k == null || !(k.GetValue("Frostbites") is int) || (int)k.GetValue("Frostbites") != 0;
            }
            catch { return true; }
        }

        static int LoadFeud()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(SettingsKey))
                {
                    object v = k == null ? null : k.GetValue("Feud");
                    return v is int ? Math.Max(0, Math.Min(100, (int)v)) : 70;
                }
            }
            catch { return 70; }
        }

        void SaveFeud()
        {
            if (feud == savedFeud) return;
            savedFeud = feud;
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(SettingsKey)) k.SetValue("Feud", feud); }
            catch { }
        }

        void Nudge(int d) { feud = Math.Max(0, Math.Min(100, feud + d)); }

        static int LoadInt(string name, int dflt)
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(SettingsKey))
                {
                    object v = k == null ? null : k.GetValue(name);
                    return v is int ? (int)v : dflt;
                }
            }
            catch { return dflt; }
        }

        void SaveRomance()
        {
            if (romance == savedRomance && dates == savedDates) return;
            savedRomance = romance; savedDates = dates;
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(SettingsKey))
                { k.SetValue("Romance", romance); k.SetValue("Dates", dates); }
            }
            catch { }
        }

        string FeudWord()
        {
            return feud >= 70 ? "feuding" : feud >= 40 ? "frosty" : feud >= 15 ? "thawing" : "friends";
        }

        static void SaveFrostOn(bool on)
        {
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(SettingsKey)) k.SetValue("Frostbites", on ? 1 : 0); }
            catch { }
        }

        // A core penguin can be called away from anything except being held or shooed.
        static bool InHabit(Penguin p) { return p.State == WARMUP || p.State == ANGEL || p.State == FORAGE || p.State == SHARE || p.State == SNATCH || p.State == RINK || p.State == COURSE || p.State == COCOA || p.State == SKETCH; }   // left to finish it
        bool Recruitable(Penguin p) { return (frostTurn ? IsFrost(p) : IsCore(p)) && p.State != HELD && p.State != OFF && !InHabit(p) && (Interruptible(p.Job) || p.Job is Inspection); }   // errands (helping, guarding...) give way to activities
        // what a penguin can be called away from for something bigger: an errand, being fetched for a pair event, or a pair scene
        // (the scene ends itself once one of its pair has gone). Not the truce picnic.
        static bool Interruptible(object job) { return job == null || job is Penguin || job == pairJob || (job is Meeting && ((Meeting)job).Kind != Picnic); }

        // The group for an activity: all of the core five, wherever they are, plus free extras
        // standing nearby on the same floor, up to `max`. group[0] is the one in charge.
        bool pickingFamily;
        List<Penguin> PickGroup(int max, Penguin lead = null, bool neighbours = false)
        {
            if ((neighbours || jointForce > 0) && Friendly() && !frostTurn && !pickingFamily)
            {   // the neighbours come too
                List<Penguin> g;
                pickingFamily = true;
                try { g = PickGroup(max, lead); } finally { pickingFamily = false; }
                if (g == null) return null;
                foreach (var q in penguins) if (JoinableFrost(q) && !g.Contains(q)) g.Add(q);
                return g;
            }
            var core = penguins.FindAll(Recruitable);
            var free = frostTurn ? new List<Penguin>() : penguins.FindAll(q => Available(q) && !IsCore(q) && !IsFrost(q));
            if (lead == null)
                lead = core.Find(q => IsHead(q) && Available(q)) ?? core.Find(Available)        // Ziggy (or Bubbles) takes charge when free
                    ?? core.Find(IsHead) ?? (core.Count > 0 ? core[0] : null)
                    ?? (free.Count > 0 ? free[rnd.Next(free.Count)] : null);
            if (lead == null) return null;
            int fy = FloorAt((int)lead.X);
            if (fy == int.MinValue) fy = (int)lead.Y;
            var group = new List<Penguin>(core);
            group.Remove(lead);
            var extras = free.FindAll(q => q != lead && (int)q.Y == fy && Math.Abs(q.X - lead.X) < 900);
            extras.Sort((a, b) => Math.Abs(a.X - lead.X).CompareTo(Math.Abs(b.X - lead.X)));
            int room = Math.Max(0, max - group.Count - 1);
            if (extras.Count > room) extras.RemoveRange(room, extras.Count - room);
            group.AddRange(extras);
            group.Sort((a, b) => Math.Abs(a.X - lead.X).CompareTo(Math.Abs(b.X - lead.X)));
            group.Insert(0, lead);
            return group.Count >= 2 ? group : null;
        }

        Rectangle WorkAreaAt(float x)
        {
            foreach (var wa in workAreas) if (x >= wa.Left && x < wa.Right) return wa;
            return workAreas[0];
        }

        // Send a penguin to its spot for an activity: walk there along the floor if it can,
        // otherwise (on a window, in the air, another floor, busy riding...) fly straight over.
        void SendTo(Penguin p, object job, float x, int face, int then)
        {
            if (p.Base != null) { if (p.Base.Rider == p) p.Base.Rider = null; p.Base = null; }
            if (!(job is Penguin)) p.Visits = null;
            p.Job = job; p.Tick = 0; p.HopOff = 0; p.HopV = 0;
            p.TargetX = x; p.FaceDir = face; p.NextState = then;
            int fy = FloorAt((int)x);
            bool walk = p.OnFloor && StandsOnSurface(p) && p.State != CLIMB && fy != int.MinValue && Math.Abs(fy - (int)p.Y) <= 1;
            if (walk) { p.State = GOTO; p.Timer = IsCore(p) || IsFrost(p) ? 160 : 900; }   // family running late fly the rest of the way after ~5 s
            else Summon(p);
        }

        void Summon(Penguin p)
        {
            if (p.Base != null) { if (p.Base.Rider == p) p.Base.Rider = null; p.Base = null; }
            int fy = FloorAt((int)p.TargetX);
            p.SummonY = fy != int.MinValue ? fy : p.Y;
            p.HopFromX = p.X; p.HopFromY = p.Y;
            float dist = Math.Abs(p.TargetX - p.X) + Math.Abs(p.SummonY - p.Y);
            p.Timer = (int)Clamp(dist / 9f, 30, 130);
            p.State = SUMMON; p.Tick = 0;
            p.OnFloor = false; p.Surf = IntPtr.Zero; p.Umbrella = false; p.Spin = false; p.HopOff = 0; p.HopV = 0;
            Say(p, BubbleArt.Bang, 40);                                       // "coming!"
        }

        bool GroupBusy()
        {
            if (twinStart) return false;
            return TwinOn() || (snow != null && snow.Stage < 4 && !snow.Melting)    // a finished snowman is just decoration
                || tug != null || parade != null || fight != null || towers.Count > 0 || party != null || hug != null || race != null
                || gg != null || huddle != null || photo != null || bedtime != null || dinner != null || movie != null
                || meetings.Exists(m => m.Kind == Picnic) || gigs.Count > 0;
        }

        static float Clamp(float v, float lo, float hi) { return Math.Max(lo, Math.Min(hi, v)); }

        // ---- snowball fight

        void StartFight(bool asked = false)
        {
            if (GroupBusy() || ticks < shooUntil) return;
            List<Penguin> fam, fro;
            if (CanVersus() && (asked || rnd.Next(4) != 0) && PickVersus(6, out fam, out fro))
            {   // each family throws from its own side
                float vc = MiddleSpot(310);
                var vf = new Fight { Timer = 900, Versus = true };
                vf.Left.AddRange(fam); vf.Right.AddRange(fro);
                foreach (var team in new[] { vf.Left, vf.Right })
                {
                    int side = team == vf.Left ? -1 : 1;
                    for (int i = 0; i < team.Count; i++)
                    {
                        var p = team[i];
                        p.ThrowCool = 30 + rnd.Next(60); p.ThrowAnim = 0; p.HitTimer = 0;
                        SendTo(p, vf, vc + side * (90 + i * 36), -side, FIGHT);
                    }
                }
                Say(fam[0], BubbleArt.Bang, 50); Say(fro[0], BubbleArt.Bang, 50);
                fight = vf;
                return;
            }
            var group = PickGroup(8);
            if (group == null) return;
            var wa = WorkAreaAt(group[0].X);
            float c = TurfX(Clamp(group[0].X, wa.Left + 230, wa.Right - 230), 230, group);
            var f = new Fight { Timer = 900 };
            SplitTeams(group, f.Left, f.Right);                                  // friends together, rivals face off
            foreach (var team in new[] { f.Left, f.Right })
            {
                int side = team == f.Left ? -1 : 1;
                for (int i = 0; i < team.Count; i++)
                {
                    var p = team[i];
                    p.ThrowCool = 30 + rnd.Next(60); p.ThrowAnim = 0; p.HitTimer = 0;
                    SendTo(p, f, c + side * (90 + i * 36), -side, FIGHT);
                }
            }
            fight = f;
        }

        void Throw(Fight f, Penguin p, bool fromLeft)
        {
            if (p.Me.Accessory == Art.HardHat && rnd.Next(4) == 0) { p.HitTimer = 36; Say(p, BubbleArt.Bang, 40); return; }   // Wobble fumbles it: right on his own head
            var targets = (fromLeft ? f.Right : f.Left).FindAll(q => q.State == FIGHT || q.State == GOTO);
            if (targets.Count == 0) return;
            var grudges = targets.FindAll(q => Rivals(p, q));
            var t = grudges.Count > 0 && rnd.Next(10) < 7 ? grudges[rnd.Next(grudges.Count)] : targets[rnd.Next(targets.Count)];   // rivals first
            const float T = 38f, grav = 0.25f;
            var b = new Snowball { X = p.X + p.Dir * 12, Y = p.Y - 38, FromLeft = fromLeft };
            float tx = t.X + rnd.Next(-14, 15), ty = t.Y - 22;              // not everyone's a good shot
            b.Vx = (tx - b.X) / T;
            b.Vy = (ty - b.Y) / T - 0.5f * grav * T;
            b.Win = new SpriteWindow(SnowArt.BallSize, SnowArt.BallSize, true);
            b.Win.Show();
            f.Balls.Add(b);
        }

        void UpdateFight()
        {
            var f = fight;
            if (f == null) return;
            f.Left.RemoveAll(q => q.Job != f);
            f.Right.RemoveAll(q => q.Job != f);
            if (f.Left.Count == 0 || f.Right.Count == 0) { EndFight(null); return; }

            bool started = false;
            foreach (var team in new[] { f.Left, f.Right })
                foreach (var p in team)
                {
                    if (p.State != FIGHT) continue;
                    started = true;
                    if (p.HitTimer > 0) { p.HitTimer--; continue; }
                    if (p.ThrowAnim > 0) { if (--p.ThrowAnim == 8) Throw(f, p, team == f.Left); continue; }
                    if (--p.ThrowCool <= 0) { p.ThrowAnim = 16; p.ThrowCool = 45 + rnd.Next(70); }
                }

            for (int i = f.Balls.Count - 1; i >= 0; i--)
            {
                var b = f.Balls[i];
                b.Vy += 0.25f; b.X += b.Vx; b.Y += b.Vy;
                bool gone = false;
                foreach (var t in b.FromLeft ? f.Right : f.Left)
                {
                    if (t.State != FIGHT || Math.Abs(b.X - t.X) > 13 || Math.Abs(b.Y - (t.Y - 22)) > 18) continue;
                    t.HitTimer = 36; t.ThrowAnim = 0;                         // splat!
                    Say(t, BubbleArt.Bang, 40);
                    if (b.FromLeft) f.HitsL++; else f.HitsR++;
                    gone = true;
                    break;
                }
                int floor = FloorAt((int)b.X);
                if (!gone && ((floor != int.MinValue && b.Y > floor) || b.Y > virt.Bottom || b.X < virt.Left || b.X > virt.Right)) gone = true;
                if (gone) { b.Win.Close(); f.Balls.RemoveAt(i); continue; }
                b.Win.Draw(screenDC, memDC, ballHbm, (int)b.X - SnowArt.BallSize / 2, (int)b.Y - SnowArt.BallSize / 2);
            }

            if (started && --f.Timer <= 0)
            {
                QueueGoodGame(f.All());
                EndFight(f.HitsL > f.HitsR ? f.Left : f.HitsR > f.HitsL ? f.Right : null);
            }
        }

        void EndFight(List<Penguin> winners)
        {
            var f = fight;
            if (f == null) return;
            fight = null;
            foreach (var b in f.Balls) b.Win.Close();
            foreach (var p in f.All())
            {
                if (p.Job != f) continue;
                p.Job = null; p.Tick = 0; p.HitTimer = 0; p.ThrowAnim = 0;
                if (winners == null) { p.State = LOOK; p.Timer = 40; }
                else if (winners.Contains(p)) { p.State = DANCE; p.Timer = 90; Say(p, BubbleArt.Note); }
                else { p.State = DAZED; p.Timer = 60; }                       // snowed under
            }
            if (winners != null) foreach (var p in f.All()) if (!winners.Contains(p) && IsCore(p)) CallForHelp(p);
            if (f.Versus) Nudge(-2);
        }

        // ---- penguin tower

        void StartTower(bool asked = false)
        {
            if (GroupBusy() || ticks < shooUntil) return;
            List<Penguin> fam, fro;
            if (CanVersus() && (asked || rnd.Next(4) != 0) && PickVersus(6, out fam, out fro) && fam.Count >= 3 && fro.Count >= 3)
            {   // a tower race: who stacks up first?
                var mine = TowerOf(fam, SpotX(0), 1); var theirs = TowerOf(fro, SpotX(2), -1);
                mine.Rival = theirs; theirs.Rival = mine;
                Say(fam[0], BubbleArt.Bang, 50); Say(fro[0], BubbleArt.Bang, 50);
                return;
            }
            StartSoloTower();
        }

        // One family stacks up on its own turf (the family, or under FrostSide the Floppers): the leader near the top,
        // the littlest right on top.
        bool StartSoloTower()
        {
            if (GroupBusy() || ticks < shooUntil) return false;
            var crew = PickGroup(6);
            if (crew == null || crew.Count < 3) return false;
            int dir = frostTurn ? -1 : 1;                                   // the queue waits on the far side from the neighbours
            var wa = WorkAreaAt(crew[0].X);
            float half = 43 + (crew.Count - 2) * 31;
            float site = TurfX(Clamp(crew[0].X, wa.Left + 170, wa.Right - 170), half / 2 + 40, crew) + dir * half / 2;
            var t = TowerOf(crew, site, dir);
            t.Frost = frostTurn;
            Say(t.Crew[t.Crew.Count - 1], BubbleArt.Bang, 50);
            return true;
        }

        // Both families, one giant tower: the sturdy ones at the bottom (taking turns from each side), the two leaders near
        // the top, then Pip, and Pearl right at the very top.
        bool StartJointTower()
        {
            if (GroupBusy() || ticks < shooUntil || !frostOn) return false;
            var fam = penguins.FindAll(q => IsCore(q) && Recruitable(q));
            var fro = penguins.FindAll(JoinableFrost);
            if (fam.Count < 2 || fro.Count < 2) return false;
            var top = new List<Penguin>();
            foreach (var n in new[] { "Bubbles", "Ziggy", "Pip", "Pearl" })
            {
                var q = fam.Find(x => x.Name == n) ?? fro.Find(x => x.Name == n);
                if (q != null) { fam.Remove(q); fro.Remove(q); top.Add(q); }
            }
            var crew = new List<Penguin>();
            for (int i = 0; i < Math.Max(fam.Count, fro.Count); i++)
            {
                if (i < fam.Count) crew.Add(fam[i]);
                if (i < fro.Count) crew.Add(fro[i]);
            }
            crew.AddRange(top);
            float half = 43 + (crew.Count - 2) * 31;
            float site = MiddleSpot(half / 2 + 60) + half / 2;               // the queue waits to the left of the base
            var t = new Tower { Crew = crew, Site = site, Dir = 1, Joint = true };
            for (int i = 0; i < crew.Count; i++)
                SendTo(crew[i], t, i == 0 ? site : site - (43 + (i - 1) * 31), 1, READY);
            towers.Add(t);
            Say(crew[0], BubbleArt.Bang, 50);
            return true;
        }

        // One family's tower: biggest at the bottom, the leader near the top, the littlest right on top.
        Tower TowerOf(List<Penguin> crew, float site, int dir)
        {
            crew = new List<Penguin>(crew);
            var lead = crew.Find(q => q.Name == "Ziggy" || q.Name == "Bubbles");
            var small = crew.Find(q => q.Me.Small);
            if (lead != null) { crew.Remove(lead); crew.Add(lead); }
            if (small != null) { crew.Remove(small); crew.Add(small); }
            var wa = WorkAreaAt(site);
            site = Clamp(site, wa.Left + 140, wa.Right - 140);
            var t = new Tower { Crew = crew, Site = site, Dir = dir };
            for (int i = 0; i < crew.Count; i++)
                SendTo(crew[i], t, i == 0 ? site : site - dir * (43 + (i - 1) * 31), dir, READY);
            towers.Add(t);
            return t;
        }

        void UpdateTower()
        {
            foreach (var t in towers.ToArray()) UpdateTower(t);
        }

        void EndTowers()
        {
            foreach (var t in towers.ToArray()) EndTower(t, false);
        }

        void UpdateTower(Tower t)
        {
            if (t.Phase == 4) { Fallen(t); return; }
            foreach (var p in t.Crew) if (p.Job != t) { EndTower(t, false); return; }   // someone was taken away
            var bottom = t.Crew[0];
            switch (t.Phase)
            {
                case 0:     // everyone lines up first... then stacking
                    if (t.Built == 0)
                    {
                        bool lined = t.Crew.TrueForAll(q => q.State == READY);
                        if (!lined && ++t.Wait < 1200) return;
                        if (t.Timer == 0) { t.Timer = 1; Say(t.Crew[t.Crew.Count - 1], BubbleArt.Bang, 45); }   // ready? go!
                        if (++t.Timer < 40) return;
                        t.Built = 1; t.Timer = 0;
                        return;
                    }
                    var next = t.Crew[t.Built];
                    if (next.State == READY)
                    {   // hop on!
                        next.State = HOPUP; next.Tick = 0; next.HopOnto = t.Crew[t.Built - 1];
                        next.HopFromX = next.X; next.HopFromY = next.Y;
                        next.OnFloor = false; next.Surf = IntPtr.Zero;
                    }
                    else if (next.State == RIDE)
                    {
                        if (++t.Built == t.Crew.Count)
                        {   // done: everyone cheers
                            t.Phase = 1; t.Timer = 200;
                            bool first = t.Rival != null && !t.Rival.Won && towers.Contains(t.Rival);
                            if (first) t.Won = true;
                            foreach (var p in t.Crew)
                                Say(p, t.Rival == null ? BubbleArt.Heart : first ? BubbleArt.Note : BubbleArt.Grr, 60);   // first! / beaten to it
                            if (t.Joint)
                            {   // way up there, Pip and Pearl
                                var tp = t.Crew[t.Crew.Count - 1];
                                if (tp.Name == "Pearl" && t.Crew.Count > 1 && t.Crew[t.Crew.Count - 2].Name == "Pip") { Say(tp, BubbleArt.Hearts, 70); Say(t.Crew[t.Crew.Count - 2], BubbleArt.Hearts, 70); }
                                t.Timer = 260;
                                Nudge(-2);                                                    // that took teamwork
                            }
                        }
                    }
                    return;
                case 1:     // admire it for a bit
                    if (--t.Timer <= 0) { t.Phase = 3; t.Leg = 0; Say(bottom, BubbleArt.Bang, 45); }
                    return;
                case 3:     // the one at the bottom takes the whole thing for a wander: a random few steps this way and that,
                            // stopping now and then; it topples wherever it ends up
                    if (bottom.State == GOTO) return;
                    if (t.Legs == 0) { t.Legs = 1 + rnd.Next(4); t.Timer = 0; }
                    if (t.Timer > 0) { t.Timer--; return; }                                     // a pause (steadying it)
                    if (t.Leg < t.Legs)
                    {
                        var wa = WorkAreaAt(bottom.X);
                        float lo = wa.Left + 60, hi = wa.Right - 60;
                        if (t.Rival != null) { if (t.Site < t.Rival.Site) hi = Math.Min(hi, (t.Site + t.Rival.Site) / 2 - 40); else lo = Math.Max(lo, (t.Site + t.Rival.Site) / 2 + 40); }
                        float dist = 25 + rnd.Next(70), way = rnd.Next(2) == 0 ? 1 : -1;
                        float to = bottom.X + way * dist;
                        if (to < lo || to > hi) to = bottom.X - way * dist;                         // no room that way: the other way
                        to = Clamp(to, lo, hi);
                        t.Pace = 0.35f + (float)rnd.NextDouble() * 0.6f;
                        bottom.TargetX = to; bottom.NextState = READY; bottom.FaceDir = to >= bottom.X ? 1 : -1;
                        bottom.State = GOTO; bottom.Timer = 3000; bottom.Tick = 0;
                        t.Leg++;
                        t.Timer = rnd.Next(3) == 0 ? 20 + rnd.Next(50) : 0;                    // sometimes a stop after this leg
                        if (rnd.Next(3) == 0)
                        {   // somebody up there has something to say about it
                            var who = t.Crew[1 + rnd.Next(t.Crew.Count - 1)];
                            Say(who, rnd.Next(3) == 0 ? BubbleArt.Note : rnd.Next(2) == 0 ? BubbleArt.Question : BubbleArt.Bang, 40);
                        }
                        return;
                    }
                    t.Site = bottom.X;
                    t.Phase = 2; t.Timer = 80; Say(t.Crew[t.Crew.Count - 1], BubbleArt.Bang, 60);
                    return;
                default:    // uh oh: it wobbles more and more, then over it goes
                    bottom.X = t.Site + (float)Math.Sin(t.Timer * 0.45) * (2 + (80 - t.Timer) * 0.09f);
                    if (--t.Timer <= 0) EndTower(t, true);
                    return;
            }
        }

        static bool StillDown(Penguin p)
        {
            return p.State == THROWN || p.State == FALL || p.State == FACEPLANT || p.State == DAZED || p.State == RIDE || p.State == HOPUP || p.State == HELD;
        }

        // Toppled: wait for everyone to land, face-plant and get up (standing about, dusting off), then it's over.
        void Fallen(Tower t)
        {
            bool down = false;
            foreach (var p in t.Crew)
            {
                if (p.Job != t || !penguins.Contains(p)) continue;
                if (StillDown(p)) { down = true; continue; }
                if (p.State != READY) { p.State = READY; p.Tick = 0; p.FaceDir = p.Dir; p.HopOff = 0; p.HopV = 0; }
            }
            if (down && ++t.Timer < 1500) return;
            towers.Remove(t);
            if (t.Rival == null) QueueGoodGame(t.Crew);
            else if (!towers.Contains(t.Rival))
            {   // both down: a good game all round
                var both = new List<Penguin>(t.Crew); both.AddRange(t.Rival.Crew);
                QueueGoodGame(both);
                Nudge(-2);
            }
            foreach (var p in t.Crew)
                if (p.Job == t) { p.Job = null; p.Tick = 0; if (p.State == READY) { p.State = LOOK; p.Timer = 40; } }
        }

        void EndTower(Tower t, bool topple)
        {
            if (!towers.Contains(t)) return;
            if (topple) { t.Phase = 4; t.Timer = 0; }
            else towers.Remove(t);
            int dir = rnd.Next(2) == 0 ? 1 : -1;
            for (int i = t.Crew.Count - 1; i >= 0; i--)
            {
                var p = t.Crew[i];
                if (p.Job != t) continue;
                p.Tick = 0;
                if (!topple)
                {   // called off: riders hop down soon, the rest wander away (anyone mid-tumble just carries on landing)
                    p.Job = null;
                    if (p.State == RIDE) p.Timer = 20 + rnd.Next(40);
                    else if (p.State == HOPUP) { p.HopOnto = null; StartFalling(p, false); }
                    else if (!StillDown(p)) { p.State = LOOK; p.Timer = 40; }
                    continue;
                }
                if (i == 0) { p.X = t.Site; p.State = FACEPLANT; p.Timer = 60; continue; }
                Detach(p); p.Job = t;                                            // (still part of it until they're back up)
                p.State = THROWN; p.Spin = true; p.AfterLand = FACEPLANT;
                p.Vx = dir * (1.5f + i * 1.2f); p.Vy = -3f - i * 0.5f;
                p.OnFloor = false; p.Surf = IntPtr.Zero;
                Say(p, BubbleArt.Bang, 40);
            }
        }

        // ---- dance party

        void StartParty(bool asked = false)
        {
            if (GroupBusy() || ticks < shooUntil) return;
            List<Penguin> fam, fro;
            if (CanVersus() && (asked || rnd.Next(4) != 0) && PickVersus(6, out fam, out fro))
            {   // a dance-off: two rows facing each other, taking turns to show off
                float vc = MiddleSpot(230);
                var vp = new Party { Crew = new List<Penguin>(fam), Timer = 900, Left = fam, Right = fro };
                vp.Crew.AddRange(fro);
                foreach (var row in new[] { fam, fro })
                {
                    int side = row == fam ? -1 : 1;
                    for (int i = 0; i < row.Count; i++) SendTo(row[i], vp, vc + side * (22 + i * 34), -side, PARTY);
                }
                Say(fam[0], BubbleArt.Note); Say(fro[0], BubbleArt.Grr, 50);
                party = vp;
                return;
            }
            var crew = PickGroup(10);
            if (crew == null) return;
            var dj = crew.Find(q => q.Me.Leader);
            var wa = WorkAreaAt(crew[0].X);
            float c = TurfX(Clamp(crew[0].X, wa.Left + 190, wa.Right - 190), 190, crew);
            var pa = new Party { Crew = crew, Dj = dj, Timer = 650 };
            if (dj != null) SendTo(dj, pa, c, 1, PARTY);
            var dancers = crew.FindAll(q => q != dj);
            var lft = new List<Penguin>(); var rgt = new List<Penguin>();
            SplitTeams(dancers, lft, rgt);                                       // friends dance side by side
            foreach (var row in new[] { lft, rgt })
            {
                int side = row == lft ? -1 : 1;
                for (int i = 0; i < row.Count; i++)
                    SendTo(row[i], pa, c + side * (dj != null ? 6 + (i + 1) * 36 : (i + 1) * 36 - 18), -side, PARTY);
            }
            Say(crew[0], BubbleArt.Note);
            party = pa;
        }

        void UpdateParty()
        {
            var pa = party;
            if (pa == null) return;
            pa.Crew.RemoveAll(q => q.Job != pa);
            if (pa.Crew.Count < 2) { EndParty(); return; }
            if (!pa.Crew.Exists(q => q.State == PARTY)) return;                     // still gathering
            List<Penguin> sitOut = null;
            if (pa.Left != null && pa.Timer > 160)
            {   // the dance-off: one family dances, the other watches (arms folded)... then swap
                bool famTurn = (pa.Timer / 150) % 2 == 1;
                sitOut = famTurn ? pa.Right : pa.Left;
                if (pa.Timer % 150 == 149)
                {
                    var on = famTurn ? pa.Left : pa.Right;
                    if (on.Count > 0) Say(on[rnd.Next(on.Count)], BubbleArt.Bang, 40);   // our turn!
                }
            }
            if (pa.Left != null && pa.Timer == 160)
                foreach (var q in pa.Crew) if (q.State == PARTY) Say(q, BubbleArt.Heart, 45);   // oh, everyone dance!
            foreach (var p in pa.Crew)
            {
                p.Pose = sitOut != null && sitOut.Contains(p) ? 1 : 0;
                if (p.State == PARTY && p != pa.Dj) p.HopOff = p.Pose == 1 ? 0 : (ticks / 10) % 2 == 0 ? -3 : 0;   // bounce on the beat
                if (p.Pose == 1 && p.State == PARTY && ticks % 90 == (p.Name.Length * 7) % 90 && rnd.Next(3) == 0) Say(p, BubbleArt.Grr, 35);   // not bad... hmph
            }
            if (ticks % 45 == 0)
            {
                var q = pa.Crew[rnd.Next(pa.Crew.Count)];
                if (q.State == PARTY) Say(q, BubbleArt.Note, 40);
            }
            if (--pa.Timer <= 0) EndParty();
        }

        void EndParty()
        {
            var pa = party;
            if (pa == null) return;
            party = null;
            foreach (var p in pa.Crew)
            {
                if (p.Job != pa) continue;
                p.Job = null; p.HopOff = 0; p.Tick = 0; p.Pose = 0;
                p.State = LOOK; p.Timer = 40;
                Say(p, BubbleArt.Heart, 50);
            }
            if (pa.Left != null) Nudge(-3);                                    // everyone danced together in the end
        }

        // ---- family moments

        // Order a crew left to right by where they are, with Pip in the middle.
        static List<Penguin> PipInMiddle(List<Penguin> crew)
        {
            var order = new List<Penguin>(crew);
            order.Sort((a, b) => a.X.CompareTo(b.X));
            var pip = order.Find(q => q.Me.Small);
            if (pip != null) { order.Remove(pip); order.Insert(order.Count / 2, pip); }
            return order;
        }

        // ---- good game!

        void QueueGoodGame(List<Penguin> who) { ggPending = new List<Penguin>(who); ggAt = ticks + 120; }

        void StartGoodGame(List<Penguin> who)
        {
            var crew = who.FindAll(q => penguins.Contains(q) && q.State != HELD && q.State != OFF && (q.Job == null || q.Job is Penguin));
            var z = crew.Find(q => q.Name == "Ziggy"); var bb = crew.Find(q => q.Name == "Bubbles");
            if (z != null && bb != null && feud >= 40)
            {   // "shake HIS flipper? never." backs turned, arms folded
                crew.Remove(z); crew.Remove(bb);
                foreach (var q in new[] { z, bb })
                {
                    var o = q == z ? bb : z;
                    q.Job = null; q.State = LOOK; q.Timer = 90; q.Tick = 0; q.HopOff = 0; q.HopV = 0;
                    q.Dir = o.X >= q.X ? -1 : 1;
                    Say(q, BubbleArt.Grr, 60);
                }
            }
            if (crew.Count < 2) return;
            crew.Sort((a, b) => a.X.CompareTo(b.X));
            float avg = 0; foreach (var q in crew) avg += q.X; avg /= crew.Count;
            var wa = WorkAreaAt(avg);
            float half = (crew.Count - 1) * 15f;
            float c = Clamp(avg, wa.Left + half + 40, wa.Right - half - 40);
            var g = new GoodGame { Crew = crew, Timer = 400 };
            for (int i = 0; i < crew.Count; i++) SendTo(crew[i], g, c - half + i * 30, 1, GG);
            gg = g;
        }

        void UpdateGoodGame()
        {
            if (ggPending != null && ticks >= ggAt)
            {
                var list = ggPending; ggPending = null;
                if (!GroupBusy()) StartGoodGame(list);
            }
            var g = gg;
            if (g == null) return;
            g.Crew.RemoveAll(q => q.Job != g);
            if (g.Crew.Count < 2) { EndGoodGame(); return; }
            switch (g.Phase)
            {
                case 0:     // lining up
                    if (g.Crew.TrueForAll(q => q.State == GG) || --g.Timer <= 0) { g.Phase = 1; g.T = 0; }
                    return;
                case 1:     // high fives ripple down the line
                    g.T++;
                    for (int i = 0; i < g.Crew.Count; i++)
                        if (g.T == i * 9 + 1 && g.Crew[i].State == GG)
                        {
                            g.Crew[i].HopV = -3.4f;
                            Say(g.Crew[i], i % 2 == 0 ? BubbleArt.Heart : BubbleArt.Note, 40);
                        }
                    if (g.T > g.Crew.Count * 9 + 20) { g.Phase = 2; g.T = 0; }
                    return;
                default:    // and everyone cheers together
                    if (g.T++ == 0) foreach (var q in g.Crew) if (q.State == GG) { q.HopV = -4f; Say(q, BubbleArt.Heart, 50); }
                    if (g.T > 45) EndGoodGame();
                    return;
            }
        }

        void EndGoodGame()
        {
            var g = gg;
            if (g == null) return;
            gg = null;
            foreach (var q in g.Crew)
                if (q.Job == g) { q.Job = null; q.HopOff = 0; q.HopV = 0; q.Tick = 0; q.State = LOOK; q.Timer = 30; }
        }

        // ---- across the fence: get-togethers in the shared middle

        // Three meeting spots spread across the middle third, so a couple of these can happen at once.
        float SpotX(int i)
        {
            float lo, hi; Span(out lo, out hi);
            float third = (hi - lo) / 3;
            return lo + third + third * (0.2f + 0.3f * i);
        }

        void TryMeeting(int force = -1)     // force: this kind only, ignoring its cooldown and the dice (the book's buttons)
        {
            var bag = new List<int>();
            bool kidsBusy = meetings.Exists(m => m.Kind >= MeetCute && m.Kind <= Balcony);
            for (int k = 0; k < MeetPairs.Length; k++)
            {
                if (force >= 0 && k != force) continue;
                if ((force < 0 && ticks < meetCool[k]) || meetings.Exists(m => m.Kind == k)) continue;
                if (k == Judge || k >= FirstDuo) continue;      // only when there's a new snowman / the pairs at home start elsewhere
                if (k >= MeetCute && k <= Balcony && kidsBusy) continue;
                if (force < 0 ? (k == MeetCute) != (romance == 0) && k <= Balcony && k >= MeetCute
                              : k > MeetCute && k <= Picnic && romance == 0) continue;   // they have to meet first
                if (k == Picnic && (romance == 0 || (force < 0 && dates < 4) || meetings.Count > 0)) continue;
                var a = Core(MeetPairs[k][0]); var b = Core(MeetPairs[k][1]);
                if (a == null || b == null || !Available(a) || a.Rider != null) continue;
                if (k == Balcony ? !OnBalcony(b) : (!Available(b) || b.Rider != null)) continue;
                int w = k == LeadersMeet ? 1 + feud / 25 : k == TeaMeet ? 1 + (100 - feud) / 25
                      : k == MeetCute || k == Balcony ? 6 : k == Picnic ? 10 : 3;      // the mood picks the scene
                for (int i = 0; i < w; i++) bag.Add(k);
            }
            if (bag.Count == 0) return;
            var free = new List<int>();
            for (int i = 0; i < 3; i++) if (!meetings.Exists(m => m.Spot == i)) free.Add(i);
            int kind = bag[rnd.Next(bag.Count)];
            if (kind != Balcony && free.Count == 0) return;
            int spot = kind == Balcony ? -1 : kind == Picnic ? 1 : free[rnd.Next(free.Count)];
            var A = Core(MeetPairs[kind][0]); var B = Core(MeetPairs[kind][1]);
            float x = spot >= 0 ? SpotX(spot) : B.X;
            var mt = new Meeting { A = A, B = B, Kind = kind, Spot = spot, X = x };
            switch (kind)
            {
                case Balcony:
                {   // Pearl's up on a window; Pip flies up to her
                    B.Job = mt; B.State = MEET; B.Tick = 0; SetPose(B, 20, A.X >= B.X ? 1 : -1);
                    Say(B, BubbleArt.Hearts, 60);
                    Track tr;
                    float side = A.X >= B.X ? 1 : -1, bx = B.X + side * 24;
                    if (tracks.TryGetValue(B.Surf, out tr) && (bx < tr.R.Left + 14 || bx > tr.R.Right - 14)) { side = -side; bx = B.X + side * 24; }
                    A.Job = mt; A.TargetX = bx; A.FaceDir = -(int)side; A.NextState = MEET;
                    Summon(A);
                    A.SummonOnto = B; A.SummonY = B.Y;
                    A.Timer = (int)Clamp((Math.Abs(bx - A.X) + Math.Abs(B.Y - A.Y)) / 6f, 45, 150);
                    break;
                }
                case Picnic:
                    StartPicnic(mt);
                    if (mt.Crew == null) return;
                    break;
                case MeetCute:                      // walking along... and there she is
                    SendTo(A, mt, x - 60, 1, MEET); SendTo(B, mt, x + 60, -1, MEET); break;
                case DateMeet:                      // sneaking off to meet in the middle
                    SendTo(A, mt, x - 14, 1, MEET); SendTo(B, mt, x + 14, -1, MEET); break;
                case SnackMeet:                     // Pebble snacking, back to the Floppers' side; Mochi creeping up behind
                    mt.Nap = rnd.Next(100) < (feud < 40 ? 60 : 25);
                    SendTo(A, mt, x, -1, MEET); SendTo(B, mt, x + 90, -1, MEET); break;
                case ArtMeet:                       // Wobble at work; Doodle comes to "critique"
                    SendTo(A, mt, x, -1, MEET); SendTo(B, mt, x + 60, -1, MEET); break;
                case TeaMeet:
                    SendTo(A, mt, x - 17, 1, MEET); SendTo(B, mt, x + 17, -1, MEET); break;
                default:                            // face to face
                    SendTo(A, mt, x - 30, 1, MEET); SendTo(B, mt, x + 30, -1, MEET); break;
            }
            meetings.Add(mt);
        }

        // Done with the meeting: back to normal, then "then" (or a look round).
        void Unmeet(Penguin p, Meeting m, int then = LOOK, int timer = 40)
        {
            if (p.Job != m) return;
            p.Job = null; p.Pose = 0; p.Tick = 0; p.HopOff = 0; p.HopV = 0;
            p.State = then; p.Timer = timer;
        }

        void EndMeeting(Meeting m)
        {
            meetings.Remove(m);
            meetCool[m.Kind] = ticks + 2400 + rnd.Next(2400);
            Unmeet(m.A, m); Unmeet(m.B, m);
            if (m.Catcher != null) Unmeet(m.Catcher, m);
            if (m.Crew != null) foreach (var q in m.Crew) Unmeet(q, m);
            CloseBlanket(m);
            if (m.BuildWin != null) { m.BuildWin.Close(); m.BuildWin = null; }
        }

        static void CloseBlanket(Meeting m)
        {
            if (m.Blanket != null) { m.Blanket.Close(); m.Blanket = null; }
            if (m.BlanketHbm != IntPtr.Zero) { Native.DeleteObject(m.BlanketHbm); m.BlanketHbm = IntPtr.Zero; }
        }

        static void SetPose(Penguin p, int pose, int dir = 0)
        {
            if (p.Pose != pose) { p.Pose = pose; p.Tick = 0; }
            if (dir != 0) p.Dir = dir;
        }

        // ---- pairs at home: two from the same family, on their own turf

        // Start one of the in-family pairs (kinds FirstDuo and up): somewhere on the family's own third, clear of anything else going on.
        // Free for a pair scene: up and about, or just having a doze (Pebble would never get a look in otherwise).
        bool DuoFree(Penguin p)
        {
            if (p == null || p.Rider != null) return false;
            return Available(p) || (p.State == SLEEP && p.Job == null && p.OnFloor && p.Base == null && p.HopOff == 0);
        }

        public bool StartDuo(int k)
        {
            if (meetings.Exists(m => m.Kind == k)) return false;
            var A = Core(MeetPairs[k][0]); var B = Core(MeetPairs[k][1]);
            if (!DuoFree(A) || !DuoFree(B)) return false;
            if (IsFrost(A) && !frostOn) return false;
            var wa = WorkAreaAt(A.X);
            float x0 = TurfX((A.X + B.X) / 2, 120, new List<Penguin> { A, B }), x = x0;
            foreach (float off in new float[] { 0, -200, 200, -380, 380 })
            {
                float cx = Clamp(x0 + off, wa.Left + 150, wa.Right - 150);
                if (!meetings.Exists(m => Math.Abs(m.X - cx) < 170) && !gigs.Exists(g => Math.Abs(g.Center - cx) < 220)) { x = cx; break; }
            }
            var mt = new Meeting { A = A, B = B, Kind = k, Spot = -2, X = x, Oops = rnd.Next(2) == 0, Roll = rnd.Next(100), Floor = (int)A.Y };
            int d = x < (wa.Left + wa.Right) / 2f ? 1 : -1;               // the way with more room
            mt.Way = d;
            switch (k)
            {
                case RampDuo:
                {   // the ramp, Wobble just past it; Puddle's run-up behind
                    float rx = d > 0 ? Clamp(x, wa.Left + 190, wa.Right - 320) : Clamp(x, wa.Left + 320, wa.Right - 190);
                    mt.PX = rx;
                    SendTo(A, mt, rx + d * 30, -d, MEET); SendTo(B, mt, rx - d * 150, d, MEET);
                    break;
                }
                case ZigRace:
                {   // side by side at the start line
                    float sx = d > 0 ? Clamp(x - 60, wa.Left + 60, wa.Right - 320) : Clamp(x + 60, wa.Left + 320, wa.Right - 60);
                    mt.PX = sx + d * 250;                                      // the finish
                    SendTo(A, mt, sx - 14, d, MEET); SendTo(B, mt, sx + 14, d, MEET);
                    break;
                }
                case FishDuo: SendTo(A, mt, x - d * 80, d, MEET); SendTo(B, mt, x + d * 16, -d, MEET); break;
                case ToolNap: SendTo(A, mt, x, d, MEET); SendTo(B, mt, x - d * 120, d, MEET); break;
                case SnackDuo: SendTo(A, mt, x, -d, MEET); SendTo(B, mt, x + d * 90, -d, MEET); break;
                case SketchDuo: SendTo(A, mt, x - d * 50, d, MEET); SendTo(B, mt, x + d * 20, -d, MEET); break;
                case DrawSolo: SendTo(A, mt, x - d * 14, d, MEET); break;                      // (just her)
                case KnitDuo: SendTo(A, mt, x - 18, 1, MEET); SendTo(B, mt, x + 18, -1, MEET); break;
                default: SendTo(A, mt, x - 26, 1, MEET); SendTo(B, mt, x + 26, -1, MEET); break;
            }
            meetings.Add(mt);
            return true;
        }

        void DuoScene(Meeting m)
        {
            switch (m.Kind)
            {
                case RampDuo: RampScene(m); break;
                case FishDuo: FishScene(m); break;
                case ZigRace: ZigRaceScene(m); break;
                case ToolNap: ToolNapScene(m); break;
                case SaluteDuo: SaluteScene(m); break;
                case KnitDuo: KnitScene(m); break;
                case PushDuo: PushScene(m); break;
                case SnackDuo: SnackDuoScene(m); break;
                case SketchDuo: SketchScene(m); break;
                case DrawSolo: EaselScene(m); break;
            }
        }

        void EndDuo(Meeting m, int thenA = LOOK, int timerA = 40, int thenB = LOOK, int timerB = 40)
        {
            meetings.Remove(m); meetCool[m.Kind] = ticks + 2400;
            Unmeet(m.A, m, thenA, timerA); Unmeet(m.B, m, thenB, timerB);
        }

        // Wobble builds Puddle a ramp. Half the time it gives way under her. When it holds, she flies (sometimes with a flip),
        // and sometimes Wobble has a go himself... and gets stuck halfway up.
        void RampScene(Meeting m)
        {
            Penguin w = m.A, pd = m.B;
            int t = m.T, d = m.Way;
            float rx = m.PX, half = PropArt.RampW / 2f, top = PropArt.RampH - 3;
            bool flip = !m.Oops && m.Roll < 35, stuck = !m.Oops && m.Roll >= 65;
            if (t == 1)
            {
                SetPose(w, 4, -d); SetPose(pd, 11, d);
                Say(w, BubbleArt.Wrench, 50); Say(pd, BubbleArt.Bang, 45);
            }
            if (t < 130 && t % 25 == 10) Flakes(rx, m.Floor - 6, 2);
            if (t == 130)
            {   // ta-da
                Place(aRamp, PropArt.RampW, PropArt.RampH, rx, m.Floor, null, delegate { return meetings.Contains(m) && !m.Broken; }, false, d < 0, 40);
                Flakes(rx, m.Floor - 8, 4);
                SetPose(w, 11, -d); w.HopV = -2.6f; Say(w, BubbleArt.Star, 50);
            }
            if (t == 170) { SetPose(pd, 11, d); Say(pd, BubbleArt.Heart, 40); }
            if (t == 200) { SetPose(pd, 22, d); Say(pd, BubbleArt.Bang, 40); m.Step = 1; }   // here she comes
            if (m.Step == 1 || m.Step == 2)
            {
                float rel = (pd.X - rx) * d;
                float v = m.Step == 2 ? 4.4f : Math.Min(5f, 2.5f + (t - 200) * 0.06f);
                pd.Dir = d;
                if (m.Step == 1 && rel > -half && rel < half)
                {
                    if (m.Oops && rel > -4)
                    {   // CRACK
                        m.Broken = true; m.Step = 3; m.Mark = t;
                        Flakes(rx, m.Floor - 8, 8);
                        pd.HopOff = 0; pd.HopV = -2f; SetPose(pd, 23, d); Say(pd, BubbleArt.Bang, 50);
                        SetPose(w, 13); w.HatAskew = true; Say(w, BubbleArt.Bang, 45);
                        return;
                    }
                    pd.HopOff = -(rel + half) / (2 * half) * top; pd.HopV = 0;     // up the ramp...
                }
                else if (m.Step == 1 && rel >= half)
                {   // ...and AWAY
                    pd.HopOff = -top; pd.HopV = flip ? -8f : -7.2f; m.Step = 2; m.Mark = t;
                    Say(pd, BubbleArt.Star, 60);
                    if (flip) SetPose(pd, 27);
                }
                if (!MeetWalk(m, pd, v)) return;
                if (m.Step == 2 && t - m.Mark > 4 && pd.HopOff == 0 && pd.HopV == 0) { m.Step = 4; m.Mark = t; if (flip) SetPose(pd, 22); }   // touchdown
                if (m.Step == 2 && t - m.Mark == 20) { SetPose(w, 11, d); w.HopV = -3f; Say(w, BubbleArt.Bang, 40); }
            }
            if (m.Step == 4)
            {   // she skids to a stop and strikes a pose
                int u = t - m.Mark;
                if (u < 40) { if (!MeetWalk(m, pd, Math.Max(0.3f, 4.4f - u * 0.11f))) return; }
                if (u == 40) { SetPose(pd, 11, -d); pd.HopV = -3f; Say(pd, flip ? BubbleArt.Hearts : BubbleArt.Star, 60); }
                if (u == 60) { SetPose(w, 11); w.HopV = -3f; Say(w, flip ? BubbleArt.Star : BubbleArt.Hearts, 55); }
                if (u == 80) { pd.HopV = -3f; }
                if (u >= 150) { if (stuck) { m.Step = 5; m.Mark = t; m.Sub = 0; Say(w, BubbleArt.Bang, 40); } else EndDuo(m); }   // my turn!
            }
            if (m.Step == 5)
            {   // Wobble has a go
                int u = t - m.Mark;
                float wx = rx - d * (half + 14), px = rx + d * (half + 24);
                float wrel = (w.X - rx) * d;
                if (m.Sub == 0)
                {   // round to the bottom of the ramp (Puddle comes back to watch from the top end)
                    if (Math.Abs(w.X - wx) > 2) { int s = w.X < wx ? 1 : -1; SetPose(w, 10, s); if (!MeetWalk(m, w, Math.Min(1.2f, Math.Abs(w.X - wx)))) return; }
                    else if (w.Pose == 10) { SetPose(w, 1, d); Say(w, BubbleArt.Star, 40); }
                    if (Math.Abs(pd.X - px) > 2) { int s = pd.X < px ? 1 : -1; SetPose(pd, 10, s); if (!MeetWalk(m, pd, Math.Min(1.6f, Math.Abs(pd.X - px)))) return; }
                    else if (pd.Pose == 10) SetPose(pd, 1, -d);
                    if (Math.Abs(w.X - wx) <= 2 && Math.Abs(pd.X - px) <= 2 && u > 60) { m.Sub = 1; m.Mark = t; }
                    if (u > 700) EndDuo(m);
                    return;
                }
                if (m.Sub == 1)
                {   // up he goes... slowly...
                    if (u < 30) return;
                    SetPose(w, 10, d);
                    if (wrel < 0) { if (!MeetWalk(m, w, 0.35f)) return; }
                    wrel = (w.X - rx) * d;
                    w.HopOff = wrel > -half ? -(wrel + half) / (2 * half) * top : 0; w.HopV = 0;
                    if (wrel >= 0) { m.Sub = 2; m.Mark = t; SetPose(w, 28); Say(w, BubbleArt.Bang, 45); }   // ...and stuck
                    return;
                }
                if (m.Sub == 2)
                {   // wobbling about halfway up
                    w.HopOff = -top / 2; w.HopV = 0;
                    if (u == 50) Say(w, BubbleArt.Question, 45);
                    if (u == 80) { SetPose(pd, 5, -d); Say(pd, BubbleArt.Note, 45); }   // (she's trying not to laugh)
                    if (u > 130 && (pd.X - rx) * d > 22) { SetPose(pd, 10, -d); if (!MeetWalk(m, pd, 0.9f)) return; }
                    else if (u > 130 && pd.Pose == 10) { SetPose(pd, 12, -d); Say(pd, BubbleArt.Heart, 45); }   // a helping flipper
                    if (u == 240) { m.Sub = 3; m.Mark = t; SetPose(w, 13); w.Dir = -d; }
                    return;
                }
                if (m.Sub == 3)
                {   // whoops: back down the way he came
                    if (wrel > -half) { w.Dir = -d; if (!MeetWalk(m, w, 1.1f)) return; wrel = (w.X - rx) * d; w.HopOff = wrel > -half ? -(wrel + half) / (2 * half) * top : 0; w.HopV = 0; }
                    else if (m.Sub == 3) { m.Sub = 4; m.Mark = t; w.HopOff = 0; w.HatAskew = true; Say(w, BubbleArt.Bang, 40); SetPose(pd, 1, -d); }
                    return;
                }
                if (u == 60) { SetPose(w, 1, d); w.HatAskew = false; Say(w, BubbleArt.Heart, 45); }   // ramps: Puddle's department
                if (u == 80) { SetPose(pd, 11); pd.HopV = -2.6f; Say(pd, BubbleArt.Hearts, 50); }
                if (u >= 150) EndDuo(m);
            }
            if (m.Step == 3)
            {   // flat on her face in the rubble
                int u = t - m.Mark;
                if (u == 50) SetPose(pd, 13);
                if (u == 100) { SetPose(pd, 1, -d); Say(pd, BubbleArt.Grr, 50); }
                if (u == 140) { SetPose(w, 4, -d); w.HatAskew = false; Say(w, BubbleArt.Question, 45); }   // er... version two?
                if (u == 190) { SetPose(pd, 11); pd.HopV = -2.6f; Say(pd, BubbleArt.Heart, 50); }
                if (u >= 260) EndDuo(m);
            }
            if (t > 2000) EndDuo(m);
        }

        // Waddles brings Pebble a fish. They share it, he nods off, and she tucks the blanket round him.
        void FishScene(Meeting m)
        {
            Penguin wd = m.A, pb = m.B;
            int t = m.T, d = m.Way;
            if (t == 1) { SetPose(pb, 8, -d); SetPose(wd, 18, d); Say(wd, BubbleArt.Fish, 50); }
            if (m.Step == 0 && t > 20)
            {
                float gap = (pb.X - wd.X) * d;
                if (gap > 30) { SetPose(wd, 10, d); if (!MeetWalk(m, wd, Math.Min(0.9f, gap - 30))) return; }
                else { m.Step = 1; m.Mark = t; SetPose(wd, 18, d); Say(pb, BubbleArt.Bang, 40); }
            }
            if (m.Step == 1)
            {
                int u = t - m.Mark;
                if (u == 30) { SetPose(wd, 17, d); SetPose(pb, 17, -d); Say(pb, BubbleArt.Hearts, 50); }
                if (u == 90 || u == 150) Say(u == 90 ? wd : pb, BubbleArt.Heart, 40);
                if (u == 200) { SetPose(pb, 21); Say(pb, BubbleArt.Zzz, 50); }
                if (u == 260) { SetPose(pb, 25); }
                if (u == 290) { SetPose(wd, 1, d); Say(wd, BubbleArt.Heart, 45); }
                if (u == 320)
                {   // the blanket over him
                    Place(aSnug, SnugW, PropArt.QuiltH, pb.X, m.Floor, null, delegate { return pb.Job == m || (pb.State == SLEEP && penguins.Contains(pb)); }, true, false, 40);
                    SpawnHeart(pb.X, pb.Y - 30);
                }
                if (u > 360 && u < 430) { SetPose(wd, 3, -d); if (!MeetWalk(m, wd, 0.6f)) return; }   // tiptoe away
                if (u == 380) Say(pb, BubbleArt.Zzz, 60);
                if (u >= 430) { pb.Dir = -d; EndDuo(m, LOOK, 40, SLEEP, 500 + rnd.Next(200)); }
            }
            if (t > 1200) EndDuo(m);
        }

        // Puddle challenges Ziggy. He's far too cool to really try... and he loses.
        void ZigRaceScene(Meeting m)
        {
            Penguin pd = m.A, z = m.B;
            int t = m.T, d = m.Way;
            if (t == 1)
            {
                SetPose(pd, 11, -d); SetPose(z, 5, -d); Say(pd, BubbleArt.Bang, 45);
                Place(aRibbon, PropArt.RibbonW, PropArt.RibbonH, m.PX, m.Floor, delegate { return m.Step >= 2 ? 1 : 0; }, delegate { return meetings.Contains(m); }, false, false, 60);
            }
            if (t < 90 && t % 20 == 5) pd.HopV = -2.6f;                     // bouncing on her toes
            if (t == 40) Say(z, BubbleArt.Note, 45);                         // "whatever"
            if (t == 90) { SetPose(pd, 1, d); SetPose(z, 1, d); Say(z, BubbleArt.Bang, 30); }
            if (t == 110) { SetPose(pd, 22, d); SetPose(z, 10, d); m.Step = 1; }   // GO
            if (m.Step == 1 || m.Step == 2)
            {
                float vz = t < 170 ? 1.1f : 3.2f;                           // strolling... then it dawns on him
                if (t == 170) Say(z, BubbleArt.Bang, 40);
                if ((z.X - m.PX) * d < 6) { z.Dir = d; if (!MeetWalk(m, z, vz)) return; }
                else if (m.Step == 2 && z.Pose == 10) { SetPose(z, 1, -d); m.Mark = t; m.Step = 3; Say(z, BubbleArt.Grr, 50); }
                if (m.Step == 1)
                {
                    pd.Dir = d;
                    if (!MeetWalk(m, pd, 4f)) return;
                    if ((pd.X - m.PX) * d > 12) { m.Step = 2; Say(pd, BubbleArt.Star, 60); }
                }
                else if ((pd.X - m.PX) * d < 40) { pd.Dir = d; if (!MeetWalk(m, pd, 1.5f)) return; }
                else if (pd.Pose == 22) { SetPose(pd, 11, -d); pd.HopV = -3.2f; }
            }
            if (m.Step == 3)
            {
                int u = t - m.Mark;
                if (u == 40) { SetPose(z, 5, -d); Say(z, BubbleArt.Note, 45); }     // wasn't even trying
                if (u == 70) { SetPose(pd, 5, -d); Say(pd, BubbleArt.Hearts, 45); }  // sure you weren't
                if (u >= 150) EndDuo(m, DANCE, 40);
            }
            if (t > 1100) EndDuo(m);
        }

        // Pebble finds Wobble's toolbox a very comfy place for a nap.
        void ToolNapScene(Meeting m)
        {
            Penguin w = m.A, pb = m.B;
            int t = m.T, d = m.Way;
            float box = w.X - d * 24;
            if (t == 1)
            {
                SetPose(w, 4, d); Say(w, BubbleArt.Wrench, 40);
                Place(aTools, PropArt.ToolW, PropArt.ToolH, box, m.Floor, null, delegate { return meetings.Contains(m) || (pb.State == SLEEP && penguins.Contains(pb)); }, false, d > 0);
                SetPose(pb, 15, d);
            }
            if (m.Step == 0 && t > 30)
            {   // amble over
                float gap = (box - pb.X) * d;
                if (gap > 14) { SetPose(pb, 10, d); if (!MeetWalk(m, pb, Math.Min(0.6f, gap - 14))) return; }
                else { m.Step = 1; m.Mark = t; SetPose(pb, 8, d); Say(pb, BubbleArt.Heart, 40); }
            }
            if (m.Step == 1)
            {
                int u = t - m.Mark;
                if (u == 60) SetPose(pb, 21);
                if (u == 120) { SetPose(pb, 25); Say(pb, BubbleArt.Zzz, 60); }
                if (u == 200) { SetPose(w, 1, -d); Say(w, BubbleArt.Wrench, 45); }        // where's my...
                if (u == 240) Say(w, BubbleArt.Question, 45);
                if (m.Oops)
                {   // he tries to slip a spanner out... CLANG
                    if (u == 280) SetPose(w, 3, -d);
                    if (u > 280 && u < 300) { if (!MeetWalk(m, w, 0.4f)) return; }
                    if (u == 320) { Flakes(box, m.Floor - 8, 3); SetPose(w, 13); w.HatAskew = true; SetPose(pb, 11); pb.HopV = -3f; Say(pb, BubbleArt.Bang, 45); }
                    if (u == 360) { SetPose(pb, 16, -d); Say(pb, BubbleArt.Grr, 55); }
                    if (u == 400) { SetPose(w, 1); w.HatAskew = false; Say(w, BubbleArt.Heart, 40); }
                    if (u >= 460) EndDuo(m);
                }
                else
                {   // ...it can wait. He has a sit down too.
                    if (u == 280) { SetPose(w, 8, -d); Say(w, BubbleArt.Heart, 45); }
                    if (u == 340) SetPose(w, 21);
                    if (u == 400) { SetPose(w, 25); Say(w, BubbleArt.Zzz, 60); }
                    if (u >= 480) EndDuo(m, SLEEP, 400 + rnd.Next(200), SLEEP, 500 + rnd.Next(200));
                }
            }
            if (t > 1300) EndDuo(m);
        }

        // Captain Bubbles teaches Pearl to salute. She gets there. Eventually. (Or she's a natural, and he isn't pleased.)
        void SaluteScene(Meeting m)
        {
            Penguin b = m.A, pl = m.B;
            int t = m.T;
            if (m.Roll < 50)
            {   // textbook, first time. Better than his.
                if (t == 1) { SetPose(b, 14, 1); SetPose(pl, 1, -1); Say(b, BubbleArt.Bang, 45); }
                if (t == 50) { SetPose(pl, 11); pl.HopV = -2.4f; }
                if (t == 62) { SetPose(pl, 29); Say(pl, BubbleArt.Star, 50); }
                if (t == 110) { SetPose(b, 1); Say(b, BubbleArt.Question, 45); }
                if (t == 150) SetPose(b, 26);                                              // he stands up straighter
                if (t == 170) { SetPose(pl, 11); pl.HopV = -3f; }                            // she stands up straighter still
                if (t == 182) { SetPose(pl, 29); Say(pl, BubbleArt.Star, 45); }
                if (t == 220) { SetPose(b, 11); b.HopV = -3f; }
                if (t == 232) { SetPose(b, 28); Say(b, BubbleArt.Bang, 35); }               // wobbles on landing
                if (t == 270) { SetPose(b, 5, 1); Say(b, BubbleArt.Grr, 55); }               // hmph
                if (t == 310) { SetPose(pl, 12); Say(pl, BubbleArt.Hearts, 50); }
                if (t == 350) Say(b, BubbleArt.Grr, 40);
                if (t == 390) { SetPose(b, 26); Say(b, BubbleArt.Heart, 35); }              // ...fine. Good work, cadet.
                if (t >= 450) EndDuo(m);
                return;
            }
            if (t == 1) { SetPose(b, 14, 1); SetPose(pl, 1, -1); Say(b, BubbleArt.Bang, 45); }
            if (t == 60) { SetPose(pl, 20); Say(pl, BubbleArt.Heart, 40); }               // a wave. Not a salute.
            if (t == 100) { SetPose(b, 1); Say(b, BubbleArt.Grr, 40); }
            if (t == 130) { SetPose(b, 14); Say(b, BubbleArt.Bang, 40); }                  // like THIS
            if (t == 170) { SetPose(pl, 14, 1); Say(pl, BubbleArt.Star, 40); }             // facing completely the wrong way
            if (t == 210) { SetPose(b, 1); Say(b, BubbleArt.Question, 45); }
            if (t == 250) { SetPose(pl, 11, -1); pl.HopV = -2.4f; }
            if (t == 270) { SetPose(pl, 14, -1); }                                        // that's it!
            if (t == 300) { SetPose(b, 14); Say(b, BubbleArt.Star, 50); }
            if (t == 350) { SetPose(pl, 12); Say(pl, BubbleArt.Hearts, 50); }             // a hug: not regulation
            if (t == 380) { SetPose(b, 26); }
            if (t == 420) Say(b, BubbleArt.Heart, 40);                                     // (very small)
            if (t >= 470) EndDuo(m);
        }

        // Juniper knits Bubbles a scarf. He doesn't need a scarf. He loves the scarf.
        void KnitScene(Meeting m)
        {
            Penguin j = m.A, b = m.B;
            int t = m.T;
            if (t == 1)
            {
                SetPose(j, 7, 1); SetPose(b, 1, -1); Say(j, BubbleArt.Heart, 45);
                b.ScarfUntil = 0;                                                       // (the last one's off: a new one's coming)
                Place(aBasket, PropArt.BasketW, PropArt.BasketH, j.X - 20, m.Floor, null, delegate { return meetings.Contains(m); });
            }
            if (t == 50) Say(b, BubbleArt.Question, 40);
            if (t == 110) { SetPose(b, 14); }                                            // inspecting the work
            if (t == 170) Say(j, BubbleArt.Note, 40);
            if (t == 230) { SetPose(b, 1); Say(b, BubbleArt.Grr, 35); }                     // hurry up
            if (t == 320)
            {   // done! (held up to show him)
                SetPose(j, 11); j.HopV = -2.4f; Say(j, BubbleArt.Star, 50);
                Hold(j, aKnit, PropArt.KnitW, PropArt.KnitH, 13, 22, null, delegate { return meetings.Contains(m) && m.T < 352; });
            }
            if (t == 350) { SetPose(j, 12); SetPose(b, 26); b.ScarfUntil = ticks + 10000; }   // round his neck it goes (and there it stays)
            if (t == 400) { SetPose(j, 1, -1); SetPose(b, 5); Say(b, BubbleArt.Grr, 40); }  // hmph. Unnecessary.
            if (t == 450) { SetPose(b, 11); b.HopV = -2.4f; Say(b, BubbleArt.Hearts, 50); }  // ...once she's not looking
            if (t >= 520) EndDuo(m);
        }

        // Bolt and Bubbles: push-ups until somebody drops. Usually Bubbles.
        void PushScene(Meeting m)
        {
            Penguin bo = m.A, b = m.B;
            var lose = m.Roll < 30 ? bo : b;                                       // (once in a while Bolt flops first)
            var win = lose == b ? bo : b;
            int t = m.T;
            if (t == 1) { SetPose(bo, 11, 1); SetPose(b, 14, -1); Say(bo, BubbleArt.Bang, 40); Say(b, BubbleArt.Bang, 40); }
            if (t == 50) { SetPose(bo, 24); SetPose(b, 24); }
            if (t > 50 && t < 300 && t % 50 == 0) Say(t % 100 == 0 ? bo : b, BubbleArt.Star, 30);   // counting
            if (t == 300) { SetPose(lose, 23); Say(lose, BubbleArt.Bang, 45); }            // flop
            if (t == 340) { SetPose(win, 11); win.HopV = -3f; Say(win, BubbleArt.Star, 55); }
            if (t == 380) { SetPose(lose, 1); Say(lose, BubbleArt.Grr, 50); }
            if (t == 420) { SetPose(lose, 14); SetPose(win, 14); }                       // ...respect
            if (t >= 480) EndDuo(m);
        }

        // Mochi pinches Juniper's snack and Juniper gets out another one for both of them.
        // Or Juniper turns round mid-tiptoe, and they share from the start.
        void SnackDuoScene(Meeting m)
        {
            Penguin j = m.A, mo = m.B;
            int t = m.T, d = m.Way;
            if (t == 1) { SetPose(j, 2, -d); SetPose(mo, 1, -d); Say(j, BubbleArt.Fish, 45); }
            if (m.Step == 0 && t > 40)
            {   // tiptoe... tiptoe...
                float gap = (mo.X - j.X) * d;
                if (m.Roll < 50 && gap <= 50)
                {   // caught in the act
                    m.Step = 5; m.Mark = t;
                    SetPose(j, 1, d); Say(j, BubbleArt.Bang, 40);
                    SetPose(mo, 16, -d); Say(mo, BubbleArt.Question, 45);
                }
                else if (gap > 20) { SetPose(mo, 3, -d); if (!MeetWalk(m, mo, 0.8f)) return; }
                else { m.Step = 1; m.Mark = t; SetPose(j, 1, d); Say(j, BubbleArt.Question, 40); SetPose(mo, 2, d); Say(mo, BubbleArt.Fish, 45); }
            }
            if (m.Step == 5)
            {
                int u = t - m.Mark;
                if (u == 50) { SetPose(j, 18, d); Say(j, BubbleArt.Heart, 50); }             // there's plenty, dear
                if (u > 90)
                {
                    float gap = (mo.X - j.X) * d;
                    if (gap > 24) { SetPose(mo, 10, -d); if (!MeetWalk(m, mo, 0.8f)) return; }
                    else { m.Step = 2; m.Mark = t; SetPose(j, 17, d); SetPose(mo, 17, -d); Say(mo, BubbleArt.Hearts, 50); }
                }
            }
            if (m.Step == 1)
            {
                int u = t - m.Mark;
                if (u > 12 && u < 70) { SetPose(mo, 10, d); if (!MeetWalk(m, mo, 2.2f)) return; }   // and off she goes
                if (u == 70) { SetPose(mo, 2, -d); }
                if (u == 100) { SetPose(j, 18, d); Say(j, BubbleArt.Heart, 50); }           // there's plenty, dear
                if (u == 140) { Say(mo, BubbleArt.Question, 40); }
                if (u > 150)
                {
                    float gap = (mo.X - j.X) * d;
                    if (gap > 24) { SetPose(mo, 10, -d); if (!MeetWalk(m, mo, 1f)) return; }
                    else if (m.Step == 1) { m.Step = 2; m.Mark = t; SetPose(j, 17, d); SetPose(mo, 17, -d); Say(mo, BubbleArt.Hearts, 50); }
                }
            }
            if (m.Step == 2)
            {
                int u = t - m.Mark;
                if (u == 80) Say(j, BubbleArt.Heart, 40);
                if (u >= 200) EndDuo(m);
            }
            if (t > 1200) EndDuo(m);
        }

        // Doodle sketches Mochi. Mochi won't keep still. (Sometimes Doodle shows her the finished sketch. Mistake.)
        void SketchScene(Meeting m)
        {
            Penguin dd = m.A, mo = m.B;
            int t = m.T, d = m.Way;
            if (t == 1) { SetPose(dd, 6, d); SetPose(mo, 1, -d); Say(dd, BubbleArt.Bang, 40); }   // (the sketchpad)
            if (t > 80 && t < 140) { SetPose(mo, 10, d); if (!MeetWalk(m, mo, 0.8f)) return; }   // off for a wander
            if (t == 140) { SetPose(mo, 1, -d); }
            if (t == 100) { SetPose(dd, 1); Say(dd, BubbleArt.Grr, 50); }
            if (t > 160 && t < 220) { SetPose(dd, 10, d); if (!MeetWalk(m, dd, 0.8f)) return; }  // follow, easel and all
            if (t == 220) { SetPose(dd, 6, d); }
            if (t == 260) { SetPose(mo, 2, -d); Say(mo, BubbleArt.Fish, 45); }            // snack break
            if (t == 300) { SetPose(dd, 1); Say(dd, BubbleArt.Grr, 50); }
            if (t == 330) SetPose(dd, 6);
            if (t == 360) { SetPose(mo, 25); Say(mo, BubbleArt.Zzz, 60); }               // ...and she's asleep
            if (m.Roll < 50 && t >= 400)
            {   // she goes and shows Mochi the sketch
                if (t == 400) Say(dd, BubbleArt.Heart, 45);
                if (m.Step == 0 && t > 420)
                {
                    float gap = (mo.X - dd.X) * d;
                    if (gap > 28) { SetPose(dd, 10, d); if (!MeetWalk(m, dd, 0.8f)) return; }
                    else
                    {
                        m.Step = 1; m.Mark = t; SetPose(dd, 1, d); Say(dd, BubbleArt.Bang, 40);
                        Hold(dd, aSketch, PropArt.SketchW, PropArt.SketchH, 11, 19, delegate { return m.Broken ? 1 : 0; },
                             delegate { return meetings.Contains(m) && m.Step == 1 && m.T - m.Mark < 175; });
                    }
                }
                if (m.Step == 1)
                {
                    int u = t - m.Mark;
                    if (u == 40) { SetPose(mo, 1, -d); Say(mo, BubbleArt.Question, 40); }   // awake
                    if (u == 80) Say(mo, BubbleArt.Hearts, 50);                              // it's her!
                    if (u == 125) { SetPose(mo, 2, -d); Say(mo, BubbleArt.Fish, 45); }       // ...and it looks delicious
                    if (u == 150) { m.Broken = true; SetPose(dd, 11); dd.HopV = -2.8f; Say(dd, BubbleArt.Bang, 45); }   // CHOMP
                    if (u == 175) { SetPose(dd, 5, d); Say(dd, BubbleArt.Grr, 55); }         // (it's behind her back now)
                    if (u == 220) { SetPose(mo, 1); Say(mo, BubbleArt.Question, 40); }
                    if (u == 260) Say(dd, BubbleArt.Grr, 40);
                    if (u >= 320) EndDuo(m, WALK, 40, LOOK, 40);
                }
                if (t > 1400) EndDuo(m);
                return;
            }
            if (t == 400) { Say(dd, BubbleArt.Heart, 50); }                                // actually, perfect
            if (t == 480) { SetPose(dd, 11); dd.HopV = -2.4f; Say(dd, BubbleArt.Star, 50); }
            if (t >= 520) EndDuo(m, WALK, 40, SLEEP, 400 + rnd.Next(200));
        }

        // Doodle, on her own, paints something: a fish, the mountains, a snowman, herself... or your mouse pointer.
        // Now and then it's not good enough, and she scribbles it out and starts on something else.
        void EaselScene(Meeting m)
        {
            Penguin dd = m.A;
            int t = m.T, d = m.Way;
            Func<int> toSubject = delegate
            {   // which way she looks to see what she's drawing
                if (m.Sub == 4) return Zoom.CursorPos.X >= dd.X ? 1 : -1;
                return -d;
            };
            if (t == 1 && m.Mark == 0)
            {
                m.Sub = rnd.Next(PropArt.CanvasSubjects); m.Step = 0; m.Oops = rnd.Next(10) < 3; m.Mark = -1;
                Place(aEasel, PropArt.CanvasW, PropArt.CanvasH, dd.X + d * 27, m.Floor, delegate { return m.Sub * 5 + m.Step; },
                      delegate { return meetings.Contains(m) || ticks < m.Mark; }, false, false, 60);
                SetPose(dd, 1, -d);
                Say(dd, BubbleArt.Question, 45);                                          // now, what to paint...
            }
            if (t == 50) { SetPose(dd, 1, toSubject()); Say(dd, BubbleArt.Bang, 40); }    // that!
            if (t == 90 || t == 240) { SetPose(dd, 30, d); Feel(dd, Art.Determined, 140); }
            if (t == 140) m.Step = 1;                                                     // pencilled in
            if (t == 195) { SetPose(dd, 1, toSubject()); Feel(dd, Art.Smug, 45); }        // a look at the subject... hm
            if (t == 300) m.Step = 2;                                                     // colour
            if (m.Oops)
            {
                if (t == 350) { SetPose(dd, 1, d); Say(dd, BubbleArt.Question, 40); }      // ...no.
                if (t == 395) { m.Step = 4; SetPose(dd, 5, d); Say(dd, BubbleArt.Grr, 50); }   // scribble scribble
                if (t == 460)
                {   // a fresh canvas, and something else
                    m.Sub = (m.Sub + 1 + rnd.Next(PropArt.CanvasSubjects - 1)) % PropArt.CanvasSubjects;
                    m.Step = 0; m.Oops = false;
                    SetPose(dd, 1, -d); Say(dd, BubbleArt.Cloud, 40);
                    m.T = 20;
                }
                return;
            }
            if (t == 350) { m.Step = 3; SetPose(dd, 11, d); dd.HopV = -2.4f; Say(dd, BubbleArt.Star, 50); }   // signed, framed
            if (t == 410) { SetPose(dd, 1, d); Say(dd, BubbleArt.Heart, 50); }               // a masterpiece (naturally)
            if (t >= 480 || t > 2400)
            {
                m.Mark = ticks + 1800;                                                    // the painting stays up a while
                EndDuo(m, WALK, 40, WALK, 40);
            }
        }

        // Bolt gives Pearl a piggyback at top speed.
        bool TryTurbo()
        {
            var bo = Core("Bolt"); var pl = Core("Pearl");
            if (!frostOn || bo == null || pl == null || !Available(bo) || !Available(pl) || bo.Rider != null) return false;
            if (Math.Abs(bo.Y - pl.Y) > 1 || Math.Abs(bo.X - pl.X) > 160) return false;
            pl.State = HOPUP; pl.Tick = 0; pl.HopOnto = bo;
            pl.HopFromX = pl.X; pl.HopFromY = pl.Y;
            pl.OnFloor = false; pl.Surf = IntPtr.Zero;
            pl.RideFor = 300 + rnd.Next(200);
            Say(pl, BubbleArt.Hearts, 50);
            Say(bo, BubbleArt.Bang, 50);
            bo.State = WALK; bo.Timer = 300; bo.Speed = Math.Max(bo.Speed, 3.2f);   // turbo
            return true;
        }


        void UpdateMeetings()
        {
            foreach (var m in meetings.ToArray())
            {
                if (m.A.Job != m || m.B.Job != m || !penguins.Contains(m.A) || !penguins.Contains(m.B)) { EndMeeting(m); continue; }
                if (m.Crew != null) m.Crew.RemoveAll(q => q.Job != m);
                if (m.Catcher != null && m.Catcher.Job != m) { m.Catcher = null; m.Caught = 0; }
                if (!m.Arrived)
                {
                    if (m.A.State == MEET && m.B.State == MEET) { m.Arrived = true; m.T = 0; }
                    else if (++m.Wait > 1200) EndMeeting(m);
                    continue;
                }
                m.T++;
                switch (m.Kind)
                {
                    case LeadersMeet: Leaders(m); break;
                    case RaceMeet:    Speedsters(m); break;
                    case SnackMeet:   Snack(m); break;
                    case ArtMeet:     Critic(m); break;
                    case TeaMeet:     Tea(m); break;
                    case MeetCute:    FirstSight(m); break;
                    case DateMeet:    SecretDate(m); break;
                    case Balcony:     BalconyScene(m); break;
                    case Picnic:      PicnicScene(m); break;
                    case Judge:       Judging(m); break;
                    default:          if (m.Kind >= FirstDuo) DuoScene(m); break;
                }
            }
        }

        // Walk a meeting penguin; false if it bumped into something and the moment's spoiled.
        bool MeetWalk(Meeting m, Penguin p, float v)
        {
            Move(p, v);
            if (p.State == MEET) return true;
            EndMeeting(m);
            return false;
        }

        // Ziggy and Bubbles: a chest-out stand-off at the border. Unless things have thawed...
        void Leaders(Meeting m)
        {
            Penguin z = m.A, b = m.B;
            int t = m.T;
            if (t == 1)
            {
                SetPose(z, 0, 1); SetPose(b, 0, -1);
                if (feud < 25) { Say(z, BubbleArt.Question, 40); Say(b, BubbleArt.Question, 40); }
                else { Say(b, BubbleArt.Bang, 45); }
            }
            if (feud < 25)
            {   // ...a gruff, grudging flipper-shake
                if (t == 50)
                {
                    meetings.Remove(m); meetCool[m.Kind] = ticks + 3000;
                    Unmeet(z, m); Unmeet(b, m);
                    MakeUp(z, b);
                    Nudge(-4);
                }
                return;
            }
            if (t == 25) Say(z, BubbleArt.Grr, 50);
            if (t == 50) { SetPose(b, 14); }                                   // Bubbles: "this is OUR side"
            if (t == 80) { SetPose(z, 11); z.HopV = -3f; Say(z, BubbleArt.Grr, 40); }   // Ziggy puffs up
            if (t == 100) { SetPose(b, 11); b.HopV = -3f; }
            if (t == 120) SetPose(z, 0);
            if (t == 140)
            {   // eyes locked... whoever blinks first
                meetings.Remove(m); meetCool[m.Kind] = ticks + 2400 + rnd.Next(2400);
                Unmeet(z, m); Unmeet(b, m);
                Stare(z, b);
                Nudge(4);
            }
        }

        // Puddle and Bolt: "bet you can't beat me" ... race!
        void Speedsters(Meeting m)
        {
            Penguin a = m.A, b = m.B;
            int t = m.T;
            if (t == 1) { SetPose(a, 11, 1); SetPose(b, 11, -1); Say(a, BubbleArt.Bang, 40); Say(b, BubbleArt.Bang, 40); }
            if (t % 20 == 5) (t % 40 == 5 ? a : b).HopV = -2.8f;            // bouncing on their toes
            if (t == 70)
            {
                meetings.Remove(m); meetCool[m.Kind] = ticks + 2400 + rnd.Next(2400);
                Unmeet(a, m, WALK); Unmeet(b, m, WALK);
                if (!StartRace(a, b)) Tease(a, b);
                Nudge(-2);
            }
        }

        // Pebble's snack... and Mochi.
        void Snack(Meeting m)
        {
            Penguin pb = m.A, mo = m.B;
            int t = m.T;
            if (t == 1) { SetPose(pb, 2, -1); SetPose(mo, 0, -1); Say(pb, BubbleArt.Fish, 50); }
            if (m.Nap)
            {   // she wanders over, he shares, and they both nod off
                if (t > 30 && t < 400 && Math.Abs(mo.X - (pb.X + 22)) > 2)
                {
                    SetPose(mo, 10, -1);
                    if (!MeetWalk(m, mo, Math.Min(1.0f, Math.Abs(mo.X - (pb.X + 22))))) return;
                    if (Math.Abs(mo.X - (pb.X + 22)) <= 2) { SetPose(mo, 2, -1); Say(pb, BubbleArt.Question, 35); Say(mo, BubbleArt.Heart, 45); }
                }
                if (t == 220) { SetPose(pb, 15); SetPose(mo, 15); Say(pb, BubbleArt.Zzz, 60); }
                if (t == 260) SpawnHeart((pb.X + mo.X) / 2, pb.Y - HeadOf(pb) - 6);
                if (t == 330)
                {   // fast asleep, back to back
                    meetings.Remove(m); meetCool[m.Kind] = ticks + 3000 + rnd.Next(2400);
                    Unmeet(pb, m, SLEEP, 260 + rnd.Next(120)); Unmeet(mo, m, SLEEP, 260 + rnd.Next(120));
                    pb.Dir = -1; mo.Dir = 1;
                    Nudge(-4);
                }
                return;
            }
            if (m.Wait >= 0 && t > 40)
            {   // tiptoe... tiptoe...
                float gap = mo.X - pb.X;
                if (gap > 20) { SetPose(mo, 3, -1); if (!MeetWalk(m, mo, 0.8f)) return; return; }
                m.Wait = -t;                                                // got close: the grab
                SetPose(pb, 0, 1); Say(pb, BubbleArt.Bang, 40);
                SetPose(mo, 2, 1); Say(mo, BubbleArt.Fish, 50);
            }
            if (m.Wait < 0)
            {
                int u = t + m.Wait;
                if (u > 12 && u < 90) { SetPose(mo, 10, 1); if (!MeetWalk(m, mo, 2.4f)) return; }   // and she's off with it
                if (u == 20) Say(pb, BubbleArt.Grr, 60);
                if (u == 30) Say(mo, BubbleArt.Note, 40);
                if (u == 90)
                {
                    meetings.Remove(m); meetCool[m.Kind] = ticks + 2400 + rnd.Next(2400);
                    Unmeet(mo, m, DANCE, 40);
                    Unmeet(pb, m);
                    Sulk(pb, -1);
                    Nudge(1);
                }
            }
        }

        // Wobble tinkering; Doodle "critiquing". Then sketching it when he's not looking.
        void Critic(Meeting m)
        {
            Penguin w = m.A, d = m.B;
            int t = m.T;
            if (t == 1)
            {
                SetPose(w, 4, -1); SetPose(d, 5, -1);
                Place(aTools, PropArt.ToolW, PropArt.ToolH, w.X + 20, (int)w.Y, null, delegate { return meetings.Contains(m); }, false, true);
                m.Build = lastBuild < 0 ? rnd.Next(SnowArt.Builds) : (lastBuild + 1) % SnowArt.Builds;   // each in turn
                lastBuild = m.Build;
                m.BuildStage = 0; m.BuildX = w.X - 24; m.Floor = (int)w.Y;
                for (int i = props.Count - 1; i >= 0; i--)
                    if (Math.Abs(props[i].X + SnowArt.BuildW / 2 - m.BuildX) < SnowArt.BuildW && Math.Abs(props[i].Y + SnowArt.BuildH - 2 - m.Floor) < 10) { props[i].Win.Close(); props.RemoveAt(i); }
                m.BuildWin = new SpriteWindow(SnowArt.BuildW, SnowArt.BuildH, true);
                m.BuildWin.Show();
                Say(w, BubbleArt.Wrench, 40);
            }
            // it goes together a piece at a time... falls to bits when he's flustered... and back together again
            if (t == 45 || t == 85) m.BuildStage++;
            if (t == 118) { m.BuildStage = 4; Flakes(m.BuildX, m.Floor - 10, 4); }
            if (t == 175) m.BuildStage = 0;
            if (t == 210 || t == 250 || t == 290) m.BuildStage++;
            if (t == 296) { Say(w, BubbleArt.Star, 40); Flakes(m.BuildX, m.Floor - 30, 2); }
            if (m.BuildWin != null && (m.BuildStage != m.BuildShown || t % 30 == 0))
            {
                m.BuildShown = m.BuildStage;
                m.BuildWin.Draw(screenDC, memDC, buildHbm[m.Build, m.BuildStage], (int)m.BuildX - SnowArt.BuildW / 2, m.Floor - SnowArt.BuildH + 2);
            }
            if (t == 60) Say(d, BubbleArt.Grr, 50);                         // hmph. amateur.
            if (t == 100) { SetPose(w, 0, 1); Say(w, BubbleArt.Question, 40); }
            if (t == 118) { SetPose(w, 13); w.HatAskew = true; Say(w, BubbleArt.Bang, 40); }   // flustered: drops everything
            if (t == 126) { SetPose(d, 5, 1); }                                // turns her beak up
            if (t == 170) { SetPose(w, 4, -1); }                               // back to work, cheeks burning
            if (t == 190) { SetPose(d, 6, -1); }                               // ...and out comes the sketchpad
            if (t == 230) Say(d, BubbleArt.Heart, 50);
            if (t == 320) { SetPose(w, 0, 1); Say(w, BubbleArt.Question, 40); }   // he turns round...
            if (t == 324) { SetPose(d, 5, 1); Say(d, BubbleArt.Grr, 45); }        // ...nothing to see here
            if (t == 360)
            {
                meetings.Remove(m); meetCool[m.Kind] = ticks + 2400 + rnd.Next(2400);
                Unmeet(d, m, WALK); d.Dir = 1;
                Unmeet(w, m);
                Nudge(-2);
                if (m.BuildWin != null)
                {   // it stays standing for a while
                    props.Add(new Prop { Win = m.BuildWin, Hbm = buildHbm[m.Build, 3], X = (int)m.BuildX - SnowArt.BuildW / 2, Y = m.Floor - SnowArt.BuildH + 2, Life = 1800 });
                    m.BuildWin = null;
                }
            }
        }

        // Waddles and Juniper: a sit-down, a natter, some knitting, a hug.
        void Tea(Meeting m)
        {
            Penguin wd = m.A, j = m.B;
            int t = m.T;
            if (t == 1) { SetPose(wd, 0, 1); SetPose(j, 0, -1); Say(wd, BubbleArt.Heart, 45); Say(j, BubbleArt.Heart, 45); }
            if (t == 30)
            {
                SetPose(wd, 8); SetPose(j, 7);
                Place(aTea, PropArt.TeaW, PropArt.TeaH, (wd.X + j.X) / 2, (int)wd.Y, null, delegate { return meetings.Contains(m); }, true);
            }
            if (t > 30 && t < 330 && t % 50 == 10)
                SpawnFloaty(3, (wd.X + j.X) / 2 + (t % 100 == 10 ? -7 : 7), wd.Y - 12, 0, -0.35f, 0, 45, 40);   // steam from the cups
            if (t > 30 && t < 330 && t % 60 == 0) Say(t % 120 == 0 ? wd : j, rnd.Next(3) == 0 ? BubbleArt.Heart : BubbleArt.Note, 40);   // chatter
            if (t == 180) SetPose(wd, 9);                                      // humming along
            if (t == 330) { SetPose(wd, 12); SetPose(j, 12); Say(j, BubbleArt.Hearts, 50); }
            if (t == 345 || t == 375) SpawnHeart((wd.X + j.X) / 2, wd.Y - HeadOf(wd) - 6);
            if (t == 400)
            {
                meetings.Remove(m); meetCool[m.Kind] = ticks + 2400 + rnd.Next(2400);
                Unmeet(wd, m, WAVE, 45); Unmeet(j, m, WAVE, 45);
                Nudge(-6);
            }
        }

        // Pearl standing about on top of a window: a balcony.
        bool OnBalcony(Penguin p)
        {
            return p.Job == null && !p.OnFloor && p.Surf != IntPtr.Zero && p.Base == null && p.Rider == null && p.HopOff == 0
                && (p.State == WALK || p.State == LOOK) && !WindowMoving(p.Surf);
        }

        static int HomeDir(Penguin p) { return IsFrost(p) ? 1 : -1; }

        // ---- family vs family

        static bool JoinableFrost(Penguin q)
        {
            return IsFrost(q) && q.State != HELD && q.State != OFF && !InHabit(q) && Interruptible(q.Job);
        }

        // Getting on: the neighbours are welcome at hugs, huddles and photos.
        bool Friendly() { return frostOn && (jointForce > 0 || (jointForce == 0 && feud < 40)); }

        bool CanVersus()
        {
            if (!frostOn) return false;
            int n = 0;
            foreach (var q in penguins) if (JoinableFrost(q)) n++;
            return n >= 3;
        }

        // Two teams: the family (Ziggy first) and the Floppers (Bubbles first).
        bool PickVersus(int perSide, out List<Penguin> fam, out List<Penguin> fro)
        {
            fam = penguins.FindAll(q => IsCore(q) && Recruitable(q));
            fro = penguins.FindAll(JoinableFrost);
            foreach (var team in new[] { fam, fro })
            {
                var lead = team.Find(q => q.Name == "Ziggy" || q.Name == "Bubbles");
                if (lead != null) { team.Remove(lead); team.Insert(0, lead); }
                if (team.Count > perSide) team.RemoveRange(perSide, team.Count - perSide);
            }
            return fam.Count >= 2 && fro.Count >= 2;
        }

        // A place in the shared middle with room either side.
        float MiddleSpot(float room)
        {
            float c = SpotX(1);
            var wa = WorkAreaAt(c);
            return Clamp(c, wa.Left + room, wa.Right - room);
        }

        // Pip and Pearl, the very first time. Both freeze... hearts... and both run off, blushing.
        void FirstSight(Meeting m)
        {
            Penguin pip = m.A, pearl = m.B;
            int t = m.T;
            if (t == 1) { SetPose(pip, 0, 1); SetPose(pearl, 0, -1); }
            if (t == 12) { Say(pip, BubbleArt.Bang, 30); Say(pearl, BubbleArt.Bang, 30); }
            if (t == 40) { Say(pip, BubbleArt.Hearts, 70); Say(pearl, BubbleArt.Hearts, 70); SpawnHeart((pip.X + pearl.X) / 2, pip.Y - 50); }
            if (t == 70) { SetPose(pip, 16); SetPose(pearl, 16); }
            if (t >= 120 && t < 170)
            {   // eek! back to their own side
                SetPose(pip, 10, -1); SetPose(pearl, 10, 1);
                if (!MeetWalk(m, pip, 1.7f) || !MeetWalk(m, pearl, 1.7f)) return;
            }
            if (t == 175) { SetPose(pip, 16, 1); SetPose(pearl, 16, -1); Say(pip, BubbleArt.Heart, 50); }   // ...a peek back
            if (t == 195) Say(pearl, BubbleArt.Heart, 50);
            if (t == 260)
            {
                meetings.Remove(m); meetCool[m.Kind] = ticks + 2000;
                Unmeet(pip, m, WALK); pip.Dir = -1;
                Unmeet(pearl, m, WALK); pearl.Dir = 1;
                romance = 1; dates = 0; SaveRomance();
            }
        }

        // A secret date in the middle: a fish for her, hearts all round... unless someone's dad finds out.
        void SecretDate(Meeting m)
        {
            Penguin pip = m.A, pearl = m.B;
            int t = m.T;
            if (m.Caught == 0)
            {
                if (t == 1) { SetPose(pip, 11, 1); SetPose(pearl, 11, -1); pip.HopV = -2.6f; pearl.HopV = -2.6f; Say(pip, BubbleArt.Hearts, 50); }
                if (t == 30) { SetPose(pip, 18); Say(pip, BubbleArt.Fish, 45); }          // brought you something
                if (t == 70) { SetPose(pip, 16); SetPose(pearl, 2); Say(pearl, BubbleArt.Hearts, 55); }
                if (t == 90 || t == 150) SpawnHeart((pip.X + pearl.X) / 2, pip.Y - 48);
                if (t == 170) SetPose(pearl, 16);
                if (t == 180 && m.Catcher == null)
                {   // were they seen?
                    int odds = feud >= 70 ? 60 : feud >= 40 ? 45 : feud >= 15 ? 25 : 10;
                    var dads = new List<Penguin>();
                    foreach (var n in new[] { "Ziggy", "Bubbles" }) { var q = Core(n); if (q != null && Available(q)) dads.Add(q); }
                    if (dads.Count > 0 && rnd.Next(100) < odds)
                    {
                        var c = dads[rnd.Next(dads.Count)];
                        var kid = IsFrost(c) ? pearl : pip;
                        int side = HomeDir(kid);
                        SendTo(c, m, kid.X + side * 30, -side, MEET);
                        if (c.State == GOTO && Math.Abs(c.X - c.TargetX) > 220) Summon(c);   // storms straight over
                        Say(c, BubbleArt.Bang, 60);
                        m.Catcher = c;
                    }
                }
                if (m.Catcher != null && m.Catcher.State == MEET) { m.Caught = t; return; }
                if (t > 180 && m.Catcher == null && t >= 300)
                {   // a sweet goodbye
                    meetings.Remove(m); meetCool[m.Kind] = ticks + 2400 + rnd.Next(2400);
                    Unmeet(pip, m, WAVE, 45); Unmeet(pearl, m, WAVE, 45);
                    dates++; Nudge(-2); SaveRomance();
                }
                if (t > 700) EndMeeting(m);                                  // dad never made it
                return;
            }
            // caught!
            var dad = m.Catcher;
            var mine = IsFrost(dad) ? pearl : pip;
            var other = mine == pip ? pearl : pip;
            int u = t - m.Caught;
            if (u == 1)
            {
                SetPose(dad, 0, mine.X >= dad.X ? 1 : -1); Say(dad, BubbleArt.Grr, 70);
                SetPose(mine, 0, dad.X >= mine.X ? 1 : -1); SetPose(other, 0, dad.X >= other.X ? 1 : -1);
                Say(mine, BubbleArt.Bang, 40); Say(other, BubbleArt.Bang, 40);
            }
            if (u > 40 && u < 190)
            {   // marched home; the other one scarpers
                int h = HomeDir(mine);
                SetPose(mine, 10, h); SetPose(dad, 10, h);
                if (!MeetWalk(m, mine, 0.9f) || !MeetWalk(m, dad, 0.9f)) return;
                if (u < 110) { SetPose(other, 10, HomeDir(other)); if (!MeetWalk(m, other, 2.2f)) return; }
                else if (u == 110) { SetPose(other, 0, -HomeDir(other)); Say(other, BubbleArt.Heart, 50); }   // a sad look back
            }
            if (u == 80) Say(mine, BubbleArt.Cloud, 60);
            if (u == 190)
            {
                meetings.Remove(m); meetCool[m.Kind] = ticks + 3000 + rnd.Next(2400);
                Unmeet(dad, m, LOOK, 40);
                Unmeet(mine, m); Sulk(mine, HomeDir(mine));
                Unmeet(other, m); Sulk(other, HomeDir(other));
                dates++; Nudge(3); SaveRomance();
            }
        }

        // Up on the window: Pip flies up to Pearl, and they sit together a while.
        void BalconyScene(Meeting m)
        {
            Penguin pip = m.A, pearl = m.B;
            int t = m.T;
            if (t == 1) { SetPose(pip, 11, pearl.X >= pip.X ? 1 : -1); SetPose(pearl, 16, pip.X >= pearl.X ? 1 : -1); pip.HopV = -2.6f; Say(pip, BubbleArt.Hearts, 60); }
            if (t == 30) { SetPose(pip, 8); SetPose(pearl, 8); }
            if (t % 70 == 50 && t < 330) SpawnHeart((pip.X + pearl.X) / 2, pip.Y - 40);
            if (t == 200) Say(pearl, BubbleArt.Heart, 50);
            if (t == 360)
            {
                meetings.Remove(m); meetCool[m.Kind] = ticks + 3000 + rnd.Next(2400);
                Unmeet(pip, m, LOOK, 40); Unmeet(pearl, m, LOOK, 60);
                dates++; Nudge(-2); SaveRomance();
            }
        }

        // The mums have had enough of the feud: everyone to the middle for a picnic.
        void StartPicnic(Meeting m)
        {
            float c = SpotX(1);
            m.X = c;
            m.Floor = FloorAt((int)c);
            if (m.Floor == int.MinValue) return;
            m.Crew = new List<Penguin>();
            string[] fam = { "Waddles", "Ziggy", "Puddle", "Wobble", "Pebble" };
            string[] fro = { "Juniper", "Bubbles", "Bolt", "Doodle", "Mochi" };
            for (int f = 0; f < 2; f++)
            {
                int i = 0, dir = f == 0 ? 1 : -1;
                foreach (var n in f == 0 ? fam : fro)
                {
                    var q = Core(n);
                    if (q == null || q.State == HELD || q.State == OFF || !(q.Job == null || q.Job is Penguin) || q.Rider != null) continue;
                    SendTo(q, m, c - dir * (46 + i * 28), dir, MEET);
                    m.Crew.Add(q); i++;
                }
            }
            if (m.A.Job != m || m.B.Job != m) { foreach (var q in m.Crew) Unmeet(q, m, WALK); m.Crew = null; return; }
            foreach (var n in new[] { "Pip", "Pearl" })
            {
                var q = Core(n);
                if (q == null || q.State == HELD || q.State == OFF || !(q.Job == null || q.Job is Penguin) || q.Rider != null) continue;
                bool fb = IsFrost(q);
                SendTo(q, m, c + (fb ? 14 : -14), fb ? -1 : 1, MEET);
                m.Crew.Add(q);
            }
            float ext = 60;                                     // a blanket big enough for everyone sitting on it
            foreach (var q in m.Crew) ext = Math.Max(ext, Math.Abs(q.TargetX - c));
            m.BlanketW = (int)(2 * ext + 46);
            using (var bl = SnowArt.RenderBlanket(m.BlanketW)) m.BlanketHbm = Art.ToHBitmap(bl);
            m.Blanket = new SpriteWindow(m.BlanketW, SnowArt.BlanketH, true);
            m.Blanket.Show();
            Say(m.A, BubbleArt.Heart, 60); Say(m.B, BubbleArt.Heart, 60);
        }

        void PicnicScene(Meeting m)
        {
            int t = m.T;
            if (m.Blanket != null && t % 10 == 1)
                m.Blanket.Draw(screenDC, memDC, m.BlanketHbm, (int)m.X - m.BlanketW / 2, m.Floor - SnowArt.BlanketH + 4);
            var pip = Core("Pip"); var pearl = Core("Pearl"); var z = Core("Ziggy"); var b = Core("Bubbles");
            bool zIn = z != null && z.Job == m, bIn = b != null && b.Job == m;
            foreach (var q in m.Crew)
                if (q.State == MEET && q.Pose == 0) SetPose(q, q == z || q == b ? 8 : 17);   // sat down and tucking in
            if (t > 20 && t < 480 && t % 60 == 0)
            {
                var q = m.Crew[rnd.Next(m.Crew.Count)];
                if (q.State == MEET && q != z && q != b) Say(q, rnd.Next(2) == 0 ? BubbleArt.Note : BubbleArt.Heart, 40);
            }
            if (t == 180 && pip != null && pip.Job == m && pip.State == MEET) { SetPose(pip, 18); Say(pip, BubbleArt.Fish, 45); }   // for you
            if (t == 220 && pearl != null && pearl.Job == m && pearl.State == MEET)
            {
                Say(pearl, BubbleArt.Hearts, 60);
                SpawnHeart(pearl.X - 8, pearl.Y - 40);
                if (pip != null && pip.Job == m) SetPose(pip, 17);
            }
            if (t == 300 && bIn) Say(b, BubbleArt.Grr, 45);                // the dads, keeping an eye on each other...
            if (t == 340 && zIn) Say(z, BubbleArt.Grr, 45);
            if (t == 400 && bIn) { SetPose(b, 17); Say(b, BubbleArt.Fish, 40); }   // ...oh, go on then
            if (t == 430 && zIn) { SetPose(z, 17); Say(z, BubbleArt.Heart, 45); }
            if (t == 460 && bIn) Say(b, BubbleArt.Heart, 45);
            if (t == 280 || t == 450) foreach (var q in m.Crew) if (q.Name == "Pebble" || q.Name == "Mochi") if (q.State == MEET && rnd.Next(2) == 0) SetPose(q, 21);   // full and sleepy
            if (t == 540)
            {   // everyone up, a wave, and the feud's (mostly) forgotten
                meetings.Remove(m); meetCool[m.Kind] = ticks + 6000;
                CloseBlanket(m);
                foreach (var q in m.Crew.ToArray())
                {
                    if (q.Job != m) continue;
                    Unmeet(q, m, WAVE, 50 + rnd.Next(30));
                    if (rnd.Next(3) == 0) SpawnHeart(q.X, q.Y - HeadOf(q) - 6);
                }
                if (z != null && b != null) MakeTruce(z, b, 9000);
                feud = Math.Min(feud, 8); dates = 0; SaveFeud(); SaveRomance();
            }
            if (t > 900) EndMeeting(m);
        }

        bool StartJudging()
        {
            var s = snow;
            var w = Core("Wobble"); var d = Core("Doodle");
            if (s == null || s.Stage != 4 || s.Melting || w == null || d == null || !Available(w) || !Available(d)) return false;
            if (GroupBusy() || meetings.Exists(m => m.Kind == Judge || m.A == w || m.B == d)) return false;
            var wa = WorkAreaAt(s.X);
            int side = s.X + 90 < wa.Right ? 1 : -1;                     // Doodle stands on whichever side has room
            var mt = new Meeting { A = w, B = d, Kind = Judge, Spot = -1, X = s.X };
            SendTo(w, mt, s.X - side * 34, side, MEET);
            SendTo(d, mt, s.X + side * 44, -side, MEET);
            meetings.Add(mt);
            return true;
        }

        // Wobble shows off his snowman; Doodle is not impressed. Then sketches it the moment he's gone.
        void Judging(Meeting m)
        {
            Penguin w = m.A, d = m.B;
            int t = m.T, toSnow = m.X >= d.X ? 1 : -1;
            if (t == 1) { SetPose(w, 11, -toSnow); w.HopV = -3f; Say(w, BubbleArt.Star, 50); SetPose(d, 0, toSnow); }   // ta-da!
            if (t == 30) SetPose(w, 0);
            if (t == 50)
            {   // hmph. lopsided. A 4.
                SetPose(d, 5); Say(d, BubbleArt.Grr, 55);
                Hold(d, aCard, PropArt.CardW, PropArt.CardH, 3, HeadOf(d) + 10, null, delegate { return meetings.Contains(m) && m.T < 115; });
            }
            if (t == 110) { SetPose(d, 5, -toSnow); }                          // beak in the air
            if (t == 120) Say(w, BubbleArt.Cloud, 60);
            if (t > 150 && t < 230) { SetPose(w, 10, toSnow); if (!MeetWalk(m, w, 0.8f)) return; }   // off he trudges
            if (t == 230) SetPose(w, 0);
            if (t == 250) { SetPose(d, 6, toSnow); }                           // ...out comes the sketchpad
            if (t == 300) Say(d, BubbleArt.Heart, 50);
            if (t == 400)
            {
                meetings.Remove(m); meetCool[m.Kind] = ticks + 2400;
                Unmeet(d, m, WALK); d.Dir = HomeDir(d);
                Unmeet(w, m);
                Nudge(-1);
            }
        }

        int MeetFrame(Penguin p)
        {
            int t = p.Tick;
            switch (p.Pose)
            {
                case 2:  return (t / 12) % 2 == 0 ? Art.EatA : Art.EatB;            // snacking
                case 3:  return (t / 8) % 2 == 0 ? Art.TiptoeA : Art.TiptoeB;       // sneaking up
                case 4:  return (t / 6) % 2 == 0 ? Art.RepairA : Art.RepairB;       // clank, clank
                case 5:  return Art.Tease;                                         // hmph
                case 6:  return (t / 9) % 2 == 0 ? Art.DrawA : Art.DrawB;           // sketching
                case 7:  return (t / 7) % 2 == 0 ? Art.KnitA : Art.KnitB;           // knitting
                case 8:  return (t / 90) % 4 == 0 ? Art.SitBlink : Art.Sit;
                case 9:  return (t / 16) % 2 == 0 ? Art.HumA : Art.HumB;
                case 10: return (t / 8) % 2 == 0 ? Art.WalkA : Art.WalkB;
                case 11: return p.HopOff < 0 ? Art.ArmsUp : Art.Stand;              // puffed up / bouncing
                case 12: return (ticks / 20) % 2 == 0 ? Art.HugA : Art.HugB;
                case 13: return (t / 6) % 2 == 0 ? Art.DazedA : Art.DazedB;
                case 14: return t % 80 < 55 ? Art.Salute : Art.Attention;
                case 15: return Art.Doze;
                case 16: return (t / 30) % 2 == 0 ? Art.SnugA : Art.SnugM;          // shy, blushing
                case 17: return (t / 14) % 2 == 0 ? Art.SitEatA : Art.SitEatB;      // picnicking
                case 18: return Art.FishCatch;                                     // holding up a fish: for you!
                case 20: return (t / 9) % 2 == 0 ? Art.WaveA : Art.WaveB;           // waving down from the balcony
                case 21: return (t / 45) % 2 == 0 ? Art.SitSleepA : Art.SitNod;
                case 22: return (ticks / 5) % 2 == 0 ? Art.Slide : Art.SlideB;      // wheee
                case 23: return t < 16 ? Art.DiveA : Art.PlantA;                   // faceplant
                case 24: return (t / 10) % 2 == 0 ? Art.Crouch : Art.Stand;         // push-ups
                case 25: return (t / 45) % 2 == 0 ? Art.SitSleepA : Art.SitSleepB;  // asleep sitting up
                case 26: return Art.Attention;
                case 27: return Tumble(t / 4);                                     // a flip!
                case 28: return (t / 10) % 2 == 0 ? Art.BalanceA : Art.BalanceB;    // teetering
                case 29: return Art.Salute;                                        // a textbook salute
                case 30: return (t / 8) % 2 == 0 ? Art.PaintA : Art.PaintB;         // at the easel
            }
            return Art.Stand;
        }

        // Two soft rivals happen to run into each other.
        void SoftMeet(Penguin a, Penguin b)
        {
            var fam = IsFrost(a) ? b : a; var fb = fam == a ? b : a;
            switch (fb.Name)
            {
                case "Bolt":                                                // race you!
                    if (!StartRace(a, b)) Tease(a, b);
                    Nudge(-1);
                    return;
                case "Mochi":                                               // "...have you got any snacks?" "no." *grr*
                    Tease(a, b);
                    Say(fam, BubbleArt.Grr, 45); Say(fb, BubbleArt.Fish, 45);
                    return;
                case "Doodle":                                              // he trips over his own feet; she pretends not to see
                    fam.State = FACEPLANT; fam.Timer = 45; fam.Tick = 0; fam.HatAskew = true;
                    Say(fam, BubbleArt.Bang, 40);
                    fb.State = LOOK; fb.Timer = 60; fb.Tick = 0; fb.Dir = fam.X >= fb.X ? 1 : -1;
                    Say(fb, rnd.Next(2) == 0 ? BubbleArt.Grr : BubbleArt.Heart, 45);
                    Nudge(-1);
                    return;
                default:                                                    // Waddles and Juniper: lovely to see you
                    HighFive(a, b);
                    Say(b, BubbleArt.Heart, 45);
                    Nudge(-2);
                    return;
            }
        }

        // ---------------------------------------------------------------- hosted: one of them leads something of their own
        public const int GigFirst = 10, GigCount = 6, SlideRun = 250;
        public const int FrostGigFirst = 16;
        static readonly string[] GigHosts = { "Pebble", "Waddles", "Wobble", "Puddle", "Ziggy", "Pip",
                                              "Bubbles", "Juniper", "Bolt", "Doodle", "Mochi", "Pearl" };
        static readonly string[] GigNames = { "storytime", "sing-along", "fort building", "slide train", "concert", "game of copycat",
                                              "drill practice", "knitting circle", "workout", "portrait sitting", "taste test", "game of hide and seek" };

        // One of the Floppers' own (from the book): run it as their side.
        public bool StartFrostGig(int kind)
        {
            bool ok = false;
            FrostSide(delegate { ok = StartGig(kind); });
            return ok;
        }

        bool GigOn(int kind) { return gigs.Exists(g => g.Kind == kind); }

        float GigX(Gig g, float x)
        {
            var wa = WorkAreaAt(g.Center);
            return Clamp(x, wa.Left + 30, wa.Right - 30);
        }

        void GigSpot(Gig g, Penguin q, float x, int face)
        {
            SendTo(q, g, GigX(g, x), face, GIG);
            q.Pose = 0; q.GigV = 0; q.GigStep = 0; q.GigA = q.TargetX; q.GigB = q.TargetX; q.GigLift = 0;
        }

        public bool StartGig(int kind)
        {
            if (GroupBusy() || ticks < shooUntil) return false;
            int k = kind - GigFirst;
            if (k < 0 || k >= GigHosts.Length) return false;
            var host = Core(GigHosts[k]);
            if (host == null || !Recruitable(host)) return false;
            var crew = PickGroup(12, host);
            if (crew == null || crew.Count < 3 || crew[0] != host) return false;
            var g = new Gig { Kind = kind, Host = host, Frost = frostTurn };
            int n = crew.Count;
            var rest = crew.GetRange(1, n - 1);
            float half;
            switch (k)
            {
                case 0: half = 40 + 30 * ((n - 2) / 2) + 20; break;
                case 1: half = 14 * (n - 1) + 20; break;
                case 2: half = 160 + 30 * ((n - 2) / 2) + 20; break;
                case 3: half = (26 * (n - 1) + SlideRun) / 2f + 10; break;
                case 4: half = 55 + 28 * ((n - 2) / 2) + 20; break;
                case 6: case 8: half = (50 + 27 * (n - 2)) / 2f + 20; break;
                case 7: half = 40 + 30 * ((n - 2) / 2) + 20; break;
                case 9: half = (85 + 27 * (n - 2)) / 2f + 20; break;
                case 10: half = (75 + 27 * (n - 2)) / 2f + 20; break;
                case 11: half = 30 * ((n - 2) / 2) + 60; break;
                default: half = (45 + 27 * (n - 2)) / 2f + 20; break;
            }
            var wa = WorkAreaAt(host.X);
            float lo = wa.Left + half + 30, hi = wa.Right - half - 30;
            float c = lo > hi ? (wa.Left + wa.Right) / 2f : Clamp(host.X, lo, hi);
            c = TurfX(c, half, crew);
            g.Center = c;
            switch (k)
            {
                case 0:   // storytime: Pebble in the middle, everyone sat round on both sides
                    GigSpot(g, host, c, 1);
                    for (int i = 0; i < rest.Count; i++)
                    {
                        int side = i % 2 == 0 ? -1 : 1;
                        GigSpot(g, rest[i], c + side * (40 + 30 * (i / 2)), -side);
                    }
                    g.Order = new List<Penguin>(rest);
                    for (int i = g.Order.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); var t = g.Order[i]; g.Order[i] = g.Order[j]; g.Order[j] = t; }
                    var pip = g.Order.Find(q => q.Me.Small);
                    if (pip != null) { g.Order.Remove(pip); g.Order.Add(pip); }           // Pip holds out longest
                    break;
                case 1:   // sing-along: a row, Waddles in the middle
                {
                    var row = new List<Penguin>(rest);
                    row.Insert(row.Count / 2, host);
                    int hix = row.IndexOf(host);
                    for (int i = 0; i < row.Count; i++)
                    {
                        float x = c + (i - (row.Count - 1) / 2f) * 28 + (i > hix ? 16 : 0) - 8;   // room for the music stand
                        GigSpot(g, row[i], x, row[i] == host ? 1 : x <= c ? 1 : -1);
                    }
                    break;
                }
                case 2:   // fort: Wobble at the wall, the others between it and their snow piles
                    GigSpot(g, host, c - 30, 1);
                    for (int i = 0; i < rest.Count; i++)
                    {
                        int side = i % 2 == 0 ? 1 : -1;
                        var q = rest[i];
                        GigSpot(g, q, c + side * (60 + 30 * (i / 2)), -side);
                        q.GigA = q.TargetX;
                        q.GigB = GigX(g, c + side * (160 + 30 * (i / 2)));
                    }
                    break;
                case 3:   // slide train: Puddle at the front, Wobble at the very back
                {
                    g.Dir = g.Frost ? -1 : 1;
                    var w = rest.Find(q => q.Name == "Wobble");
                    if (w != null) { rest.Remove(w); rest.Add(w); }
                    float front = c - g.Dir * half + g.Dir * (10 + 26 * (n - 1));
                    GigSpot(g, host, front, g.Dir);
                    for (int i = 0; i < rest.Count; i++) GigSpot(g, rest[i], front - g.Dir * 26 * (i + 1), g.Dir);
                    break;
                }
                case 4:   // concert: Ziggy in the middle, the crowd dancing on both sides
                    GigSpot(g, host, c, 1);
                    for (int i = 0; i < rest.Count; i++)
                    {
                        int side = i % 2 == 0 ? -1 : 1;
                        GigSpot(g, rest[i], c + side * (55 + 28 * (i / 2)), -side);
                    }
                    break;
                case 6: case 8: case 9: case 10:
                {   // drill, workout, portrait, taste test: the host at one end, the rest in a line facing them
                    g.Dir = g.Frost ? -1 : 1;
                    float first = k == 9 ? 85 : k == 10 ? 85 : 50;
                    float span = first + 27 * (n - 2);
                    float px = c - g.Dir * span / 2;
                    GigSpot(g, host, px, g.Dir);
                    for (int i = 0; i < rest.Count; i++) GigSpot(g, rest[i], px + g.Dir * (first + 27 * i), -g.Dir);
                    g.EaselX = px + g.Dir * 28; g.PotX = px + g.Dir * 21;
                    g.Order = new List<Penguin>(rest);
                    break;
                }
                case 7: case 11:
                    // knitting circle, hide and seek: the host in the middle, the rest round about
                    GigSpot(g, host, c, 1);
                    for (int i = 0; i < rest.Count; i++)
                    {
                        int side = i % 2 == 0 ? -1 : 1;
                        GigSpot(g, rest[i], c + side * (40 + 30 * (i / 2)), -side);
                    }
                    break;
                default:  // copycat: Pip out in front, the rest in a line facing him
                {
                    g.Dir = g.Frost ? -1 : 1;
                    float span = 45 + 27 * (n - 2);
                    float px = c - g.Dir * span / 2;
                    GigSpot(g, host, px, g.Dir);
                    for (int i = 0; i < rest.Count; i++) GigSpot(g, rest[i], px + g.Dir * (45 + 27 * i), -g.Dir);
                    break;
                }
            }
            g.Crew.AddRange(crew);
            gigs.Add(g);
            Say(host, k == 1 || k == 4 ? BubbleArt.Note : k == 7 || k == 10 ? BubbleArt.Heart : BubbleArt.Bang, 60);
            return true;
        }

        void EndGig(Gig g)
        {
            if (flipNow != null && flipNow.G == g) FlipDone(g);
            gigs.Remove(g);
            if (g.Fort != null) { g.Fort.Close(); g.Fort = null; }
            if (g.Easel != null) { g.Easel.Close(); g.Easel = null; }
            if (g.Pot != null) { g.Pot.Close(); g.Pot = null; }
            foreach (var w in g.Piles.Values) w.Close();
            g.Piles.Clear();
            if (g.Pics != null) { foreach (var h in g.Pics) if (h != IntPtr.Zero) Native.DeleteObject(h); g.Pics = null; }
            for (int i = 0; i < 2; i++) if (g.Wins[i] != null) { g.Wins[i].Close(); g.Wins[i] = null; }
            foreach (var b in g.Balls) b.Win.Close();
            g.Balls.Clear();
            if (g.Owned != null) { foreach (var arr in g.Owned) foreach (var h in arr) if (h != IntPtr.Zero) Native.DeleteObject(h); g.Owned = null; }
            foreach (var q in g.Crew)
                if (q.Job == g)
                {
                    q.Job = null; q.Pose = 0; q.GigV = 0; q.HopOff = 0; q.HopV = 0; q.Tick = 0; q.GigLift = 0; q.ThrowAnim = 0;
                    q.State = LOOK; q.Timer = 30 + rnd.Next(40);
                }
        }


        // ---------------------------------------------------------------- props: things to stand by and things to hold
        static IntPtr[][] MakeArt(int w, int h, int n, Action<Graphics, int> draw, bool mirror)
        {
            var r = new IntPtr[n]; var l = mirror ? new IntPtr[n] : null;
            for (int i = 0; i < n; i++)
            {
                int f = i;
                using (var b = PropArt.Make(w, h, delegate (Graphics g) { draw(g, f); }))
                {
                    r[i] = Art.ToHBitmap(b);
                    if (mirror) { b.RotateFlip(RotateFlipType.RotateNoneFlipX); l[i] = Art.ToHBitmap(b); }
                }
            }
            return new[] { r, l };
        }

        Thing NewThing(IntPtr[][] art, int w, int h, Func<int> frame, Func<bool> alive, bool front)
        {
            var t = new Thing { R = art[0], L = art[1], W = w, H = h, Frame = frame, Alive = alive, Front = front };
            t.Win = new SpriteWindow(w, h, true);
            t.Win.Show();
            things.Add(t);
            if (!front)
                foreach (var p in penguins) Native.SetWindowPos(p.Win.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0013);   // stand in front of it
            return t;
        }

        // Something to hold (in front of the owner, dy up from its feet).
        Thing Hold(Penguin o, IntPtr[][] art, int w, int h, float dx, float dy, Func<int> frame, Func<bool> alive)
        {
            var t = NewThing(art, w, h, frame, delegate { return alive() && penguins.Contains(o) && o.State != OFF && o.State != HELD; }, true);
            t.Owner = o; t.Dx = dx; t.Dy = dy;
            return t;
        }

        // A flag held up high in the front flipper, the pole through the flipper tip (as with the umbrella).
        Thing HoldFlag(Penguin o, IntPtr[][] art, Func<bool> alive)
        {
            return HoldFlag(o, art, PropArt.FlagW, PropArt.FlagH, 33, 12, alive);
        }
        Thing HoldFlag(Penguin o, IntPtr[][] art, int w, int h, int poleEnd, int flap, Func<bool> alive)
        {   // the pole is at x = 3 in the art; its bottom end sits just under the raised flipper tip
            float k = o.Me.Small ? Art.SmallScale : 1f;
            var t = Hold(o, art, w, h, w / 2f - 3 + 8.4f * k, 29 * k + poleEnd - h / 2f, delegate { return (ticks / flap) % 2; }, alive);
            t.Raised = true;
            return t;
        }

        // Something standing on the floor, its bottom centre at x.
        Thing Place(IntPtr[][] art, int w, int h, float x, int floor, Func<int> frame, Func<bool> alive, bool front = false, bool left = false, int fade = 30)
        {
            var t = NewThing(art, w, h, frame, alive, front);
            t.X = x; t.Floor = floor; t.Left = left; t.FadeLen = fade;
            return t;
        }

        void UpdateThings()
        {
            for (int i = things.Count - 1; i >= 0; i--)
            {
                var t = things[i];
                if (t.Fade < 0)
                {
                    bool alive;
                    try { alive = t.Alive(); } catch { alive = false; }
                    if (!alive) t.Fade = t.FadeLen;
                }
                if (t.Fade >= 0 && --t.Fade < 0) { CloseThing(t); things.RemoveAt(i); continue; }
                int f = t.Frame == null ? 0 : Math.Max(0, Math.Min(t.R.Length - 1, t.Frame()));
                bool left = t.Owner != null ? t.Owner.Dir < 0 : t.Left;
                var hb = left && t.L != null ? t.L[f] : t.R[f];
                int x, y;
                if (t.Owner != null)
                {
                    float dx = t.DxF != null ? t.DxF[f] : t.Dx, dy = t.DyF != null ? t.DyF[f] : t.Dy;
                    x = (int)(t.Owner.X + t.Owner.Dir * dx) - t.W / 2;
                    y = (int)(t.Owner.Y + t.Owner.HopOff - dy) - t.H / 2;
                }
                else
                {
                    x = (int)(t.MoveX != null ? t.MoveX() : t.X) - t.W / 2;
                    y = t.Floor - t.H + 2 - t.Lift;
                }
                int a = t.Fade >= 0 ? 255 * (t.Fade + 1) / (t.FadeLen + 1) : 255;
                int key = f * 2 + (left ? 1 : 0);
                if (key != t.Key || x != t.LX || y != t.LY || a != t.LA || ticks % 30 == 0)
                {
                    t.Win.Draw(screenDC, memDC, hb, x, y, (byte)a);
                    t.Key = key; t.LX = x; t.LY = y; t.LA = a;
                }
            }
        }

        void CloseThing(Thing t)
        {
            t.Win.Close();
            if (t.OwnArt) foreach (var arr in new[] { t.R, t.L }) if (arr != null) foreach (var h in arr) if (h != IntPtr.Zero) Native.DeleteObject(h);
        }

        void ClearThings() { foreach (var t in things) CloseThing(t); things.Clear(); }

        bool HasThing(object tag) { return things.Exists(t => t.Tag == tag && t.Fade < 0); }

        // Parades get a flag up front (or, for Pip's own parade, a drum).
        void ParadeProps(Parade pr)
        {
            if (pr == null || pr.Leader == null || pr.Leader.Job != pr || HasThing(pr)) return;
            var ld = pr.Leader;
            Thing t;
            if (pr.Kid)
                t = Hold(ld, aDrum, PropArt.DrumW, PropArt.DrumH, 6, 9, delegate { return (ticks / 8) % 2; }, delegate { return ld.Job == pr; });
            else
                t = HoldFlag(ld, IsFrost(ld) ? aFlagFro : aFlagFam, delegate { return ld.Job == pr; });
            t.Tag = pr;
        }

        // ---- home: a cabin at each end of the taskbar, with a front lawn (fence, mailbox, doormat, flowers, a tree, a lantern).
        // Just scenery: nobody goes in. Switched on and off from the tray menu or the book.

        readonly Home[] homes = { new Home { Frost = false }, new Home { Frost = true } };
        bool homesOn = true;

        static bool NightTime() { int h = DateTime.Now.Hour; return h >= 19 || h < 6; }

        Rectangle HomeArea(bool frost)
        {
            var best = workAreas[0];
            foreach (var wa in workAreas) if (frost ? wa.Right > best.Right : wa.Left < best.Left) best = wa;
            return best;
        }

        void BuildHome(Home h)
        {
            var wa = HomeArea(h.Frost);
            h.Gen++; int gen = h.Gen;
            h.Up = true; h.Area = wa;
            int floor = wa.Bottom, dir = h.Frost ? -1 : 1;
            Func<float, float> X = delegate (float o) { return dir > 0 ? wa.Left + o : wa.Right - o; };
            Func<bool> alive = delegate { return h.Up && h.Gen == gen; };
            bool left = h.Frost, fro = h.Frost;
            Place(aBank, PropArt.LawnW, PropArt.BankH, X(PropArt.LawnW / 2f), floor, null, alive, false, left, 40);
            Place(aPine, PropArt.PineW, PropArt.PineH, X(14), floor, null, alive, false, left, 40);
            h.House = Place(fro ? aCabinFro : aCabinFam, PropArt.CabinW, PropArt.CabinH, X(66), floor,
                            delegate { return NightTime() ? 1 : 0; }, alive, false, left, 40);
            Place(fro ? aMatFro : aMatFam, PropArt.MatW, PropArt.MatH, X(78.5f), floor, null, alive, false, left, 40);
            Place(aLamp, PropArt.LampW, PropArt.LampH, X(126), floor, delegate { return NightTime() ? 1 : 0; }, alive, false, left, 40);
            Place(fro ? aMailFro : aMailFam, PropArt.MailW, PropArt.MailH, X(150), floor, null, alive, false, left, 40);
            Place(aFlowers, PropArt.FlowerW, PropArt.FlowerH, X(180), floor, delegate { return (ticks / 45) % 2; }, alive, false, left, 40);
            Place(aFence, PropArt.FenceW, PropArt.FenceH, X(226), floor, null, alive, false, left, 40);
        }

        void UpdateHomes()
        {
            if (hiddenFs || workAreas == null || workAreas.Length == 0) return;
            foreach (var h in homes)
            {
                if (!homesOn || (h.Frost && !frostOn)) { h.Up = false; continue; }
                var wa = HomeArea(h.Frost);
                if (!h.Up || h.House == null || !things.Contains(h.House) || h.Area != wa) BuildHome(h);
            }
        }

        public static int LoadSize()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(SettingsKey))
                {
                    if (k == null || !(k.GetValue("Size") is int)) return 1;                       // Medium, unless they've picked
                    return Math.Max(0, Math.Min(Zoom.Sizes.Length - 1, (int)k.GetValue("Size")));
                }
            }
            catch { return 1; }
        }

        // A new size: save it and start again (everything is drawn for one size).
        public void SetSize(int i)
        {
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(SettingsKey)) k.SetValue("Size", i); } catch { }
            try { System.Diagnostics.Process.Start(Application.ExecutablePath, "--restart"); } catch { return; }
            Quit();
        }

        static bool LoadHomesOn()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(SettingsKey))
                    return k == null || !(k.GetValue("Homes") is int) || (int)k.GetValue("Homes") != 0;
            }
            catch { return true; }
        }

        static void SaveHomesOn(bool on)
        {
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(SettingsKey)) k.SetValue("Homes", on ? 1 : 0); }
            catch { }
        }

        // Saying sorry (with a white flag).
        void PeaceFlag(Penguin p)
        {
            if (p == null) return;
            HoldFlag(p, aPeace, PropArt.PeaceW, PropArt.PeaceH, 21, 10,
                 delegate { return (p.State == SHAKEHANDS && p.Tick < 30) || p.State == MAKEUP || (p.State == GOTO && p.NextState == MAKEUP) || (p.State == SUMMON && p.NextState == MAKEUP); });
        }


        // ================================================================ both families: five get-togethers in the middle
        // (kinds 22-26, run as gigs: the family on the left, the Floppers on the right)
        static readonly Dictionary<string, int> TalentActs = new Dictionary<string, int>
        {
            { "Ziggy", 11 }, { "Waddles", 5 }, { "Puddle", 23 }, { "Pebble", 15 }, { "Wobble", 7 }, { "Pip", 26 },
            { "Bubbles", 30 }, { "Juniper", 31 }, { "Bolt", 41 }, { "Doodle", 32 }, { "Mochi", 34 }, { "Pearl", 23 },
        };

        static void Trim(List<Penguin> team, int n, params string[] want)
        {
            foreach (var w in want)
            {
                var q = team.Find(p => p.Name == w);
                if (q != null && team.IndexOf(q) >= n) { team.Remove(q); team.Insert(Math.Min(1, team.Count), q); }
            }
            if (team.Count > n) team.RemoveRange(n, team.Count - n);
        }

        public bool StartBothGig(int kind)
        {
            if (GroupBusy() || ticks < shooUntil || !frostOn) return false;
            List<Penguin> fam, fro;
            if (!PickVersus(6, out fam, out fro)) return false;
            int k = kind - GigFirst;
            Penguin doodle = null;
            if (k == 12) { doodle = fro.Find(q => q.Name == "Doodle"); if (doodle != null) fro.Remove(doodle); }   // the judge
            int per = 6;                                  // everyone joins in (nobody left standing about)
            if (k == 14) { Trim(fam, per, "Wobble"); Trim(fro, per); }
            else if (k == 15) { Trim(fam, per, "Pebble"); Trim(fro, per, "Mochi"); }
            else { Trim(fam, per); Trim(fro, per); }
            if (fam.Count < 2 || fro.Count < 2) return false;
            var g = new Gig { Kind = kind, Host = fam[0], Fam = fam, Fro = fro, Act = doodle };
            float legGap = 0;
            if (k == 13)
            {   // the relay: up to 150 px a leg, across nearly the whole screen
                var wa0 = WorkAreaAt(SpotX(1));
                legGap = Math.Max(40, Math.Min(150, (wa0.Width / 2f - 50) / Math.Max(fam.Count, fro.Count)));   // nearly edge to edge
            }
            float half = k == 13 ? legGap * Math.Max(fam.Count, fro.Count) + 10 : k == 14 ? 260 : k == 15 ? 290 : k == 16 ? 220 : 190;
            float c = MiddleSpot(half + 30);
            g.Center = c;
            for (int s = 0; s < 2; s++)
            {
                var team = s == 0 ? fam : fro;
                int d = s == 0 ? -1 : 1;                  // which way from the middle
                for (int i = 0; i < team.Count; i++)
                {
                    var q = team[i];
                    switch (k)
                    {
                        case 12:   // the build-off: round their own snowman
                            g.Spot[s] = c + d * 100;
                            GigSpot(g, q, g.Spot[s] + (i % 2 == 0 ? -1 : 1) * (26 + 22 * (i / 2)), i % 2 == 0 ? 1 : -1);
                            break;
                        case 13:   // the relay: spaced out along their half, all facing the middle
                        {
                            GigSpot(g, q, c + d * legGap * (team.Count - i), -d);
                            break;
                        }
                        case 14:   // the siege: behind their own wall
                            g.Spot[s] = c + d * 62;
                            GigSpot(g, q, g.Spot[s] + d * (52 + 24 * i), -d);
                            break;
                        case 15:   // fishing: a row of holes
                            GigSpot(g, q, c + d * (46 + 44 * i), -d);
                            break;
                        default:   // the talent show: the audience either side of the stage
                            GigSpot(g, q, c + d * (64 + 26 * i), -d);
                            g.Seat[q] = GigX(g, c + d * (64 + 26 * i));
                            break;
                    }
                }
            }
            if (doodle != null) GigSpot(g, doodle, c, -1);
            if (k == 16)
            {   // two acts from each side, taking turns
                g.Acts = new List<Penguin>();
                var a = fam.FindAll(q => TalentActs.ContainsKey(q.Name)); var b = fro.FindAll(q => TalentActs.ContainsKey(q.Name));
                Shuffle(a, rnd); Shuffle(b, rnd);
                bool famFirst = rnd.Next(2) == 0;
                for (int i = 0; i < 2; i++)
                {
                    var first = famFirst ? a : b; var second = famFirst ? b : a;
                    if (i < first.Count) g.Acts.Add(first[i]);
                    if (i < second.Count) g.Acts.Add(second[i]);
                }
                if (g.Acts.Count < 2) return false;
            }
            g.Crew.AddRange(fam); g.Crew.AddRange(fro);
            if (doodle != null) g.Crew.Add(doodle);
            gigs.Add(g);
            foreach (var q in new[] { fam[0], fro[0] }) Say(q, BubbleArt.Bang, 50);
            return true;
        }

        List<Penguin> Side(Gig g, int s) { return (s == 0 ? g.Fam : g.Fro).FindAll(q => g.Crew.Contains(q)); }

        void Cheer(Gig g, int winner)
        {
            g.Win = winner;
            foreach (var q in Side(g, winner)) { SetPose(q, 12); if (rnd.Next(2) == 0) Say(q, BubbleArt.Note, 50); }
            foreach (var q in Side(g, 1 - winner)) SetPose(q, 16);
            var lead = Side(g, 1 - winner).Find(IsHead);
            if (lead != null) Say(lead, BubbleArt.Grr, 55);
            Nudge(3);
        }

        void BothDraw(Gig g, int s, IntPtr hbm, int w, int h)
        {
            if (g.Wins[s] == null) { g.Wins[s] = new SpriteWindow(w, h, true); g.Wins[s].Show(); foreach (var p in penguins) Native.SetWindowPos(p.Win.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0013); }
            g.Wins[s].Draw(screenDC, memDC, hbm, (int)g.Spot[s] - w / 2, g.Floor - h + 2);
        }

        // ---- the snowman build-off: each side builds one (a random style each), and Doodle judges. She's not impartial.
        void BuildOff(Gig g)
        {
            int t = g.T;
            var dd = g.Act != null && g.Crew.Contains(g.Act) ? g.Act : null;
            if (t == 1)
            {
                g.Style[0] = rnd.Next(PropArt.SnowyStyles);
                do g.Style[1] = rnd.Next(PropArt.SnowyStyles); while (g.Style[1] == g.Style[0]);
                foreach (var q in g.Crew) SetPose(q, q == dd ? 32 : 7);
            }
            for (int s = 0; s < 2; s++)
            {
                int st = t < 40 ? -1 : Math.Min(3, (t - 40) / 110);
                if (st != g.StageOf[s])
                {
                    g.StageOf[s] = st;
                    if (st >= 0) { BothDraw(g, s, aSnowy[g.Style[s]][st], PropArt.SnowyW, PropArt.SnowyH); Flakes(g.Spot[s], g.Floor - 12 - st * 12, 2); }
                }
            }
            if (t == 420)
                foreach (var q in g.Crew) if (q != dd) { SetPose(q, 14); if (rnd.Next(3) == 0) Say(q, BubbleArt.Heart, 45); }
            if (dd != null)
            {
                if (t == 470) { dd.TargetX = GigX(g, g.Spot[0] + 30); dd.FaceDir = -1; dd.GigV = 0.9f; SetPose(dd, 0); }
                if (t == 530) { Hold(dd, aCard, PropArt.CardW, PropArt.CardH, 3, HeadOf(dd) + 10, delegate { return 0; }, delegate { return gigs.Contains(g) && g.T < 610; }); Say(dd, BubbleArt.Grr, 50); }   // a 4.
                if (t == 570) { var z = Side(g, 0).Find(IsHead); if (z != null) Say(z, BubbleArt.Bang, 45); }
                if (t == 620) { dd.TargetX = GigX(g, g.Spot[1] - 30); dd.FaceDir = 1; SetPose(dd, 0); }
                if (t == 690) { Hold(dd, aCard, PropArt.CardW, PropArt.CardH, 3, HeadOf(dd) + 10, delegate { return 1; }, delegate { return gigs.Contains(g) && g.T < 780; }); Say(dd, BubbleArt.Heart, 50); }   // a 10!
                if (t == 790) { Cheer(g, 1); SetPose(dd, 37); }
            }
            else if (t == 520) { foreach (var q in g.Crew) Say(q, BubbleArt.Question, 40); }
            else if (t == 600) Cheer(g, rnd.Next(2));
            if (t == 1000)
            {   // the snowmen stay a while
                for (int s = 0; s < 2; s++)
                    if (g.Wins[s] != null && g.StageOf[s] >= 0)
                    {
                        props.Add(new Prop { Win = g.Wins[s], Hbm = aSnowy[g.Style[s]][g.StageOf[s]], X = (int)g.Spot[s] - PropArt.SnowyW / 2, Y = g.Floor - PropArt.SnowyH + 2, Life = 2400 });
                        g.Wins[s] = null;
                    }
                EndGig(g);
            }
        }

        // ---- the slide relay: a fish for a baton, and the middle is the finish
        void Relay(Gig g)
        {
            int t = g.T;
            float c = g.Center;
            if (t == 1)
            {
                foreach (var q in g.Crew) SetPose(q, 1);
                Place(aRibbon, PropArt.RibbonW, PropArt.RibbonH, c, g.Floor, delegate { return g.Win >= 0 ? 1 : 0; }, delegate { return gigs.Contains(g); }, false, false, 90);
                for (int s = 0; s < 2; s++)
                {
                    var team = Side(g, s);
                    if (team.Count == 0) continue;
                    g.Batons[s] = Hold(team[0], aBaton, SnowArt.FishW, SnowArt.FishH, 8, 20, null, delegate { return gigs.Contains(g); });
                }
            }
            if (t == 40) foreach (var q in new[] { g.Fam[0], g.Fro[0] }) if (g.Crew.Contains(q)) Say(q, BubbleArt.Bang, 30);   // ready...
            if (t < 70) return;
            for (int s = 0; s < 2; s++)
            {
                var team = Side(g, s);
                int d = s == 0 ? 1 : -1;                   // which way they're going
                if (g.StageOf[s] == 9 || team.Count == 0) continue;
                int leg = Math.Max(0, g.Hits[s]);
                if (leg >= team.Count) leg = team.Count - 1;
                var run = team[leg];
                if (run.Pose != 9 && run.Pose != 10)
                {   // go!
                    float to = leg == team.Count - 1 ? c - d * 8 : team[leg + 1].X - d * 16;
                    run.TargetX = GigX(g, to); run.FaceDir = d; SetPose(run, 9);
                    run.GigV = (run.Name == "Puddle" || run.Name == "Bolt" ? 2.6f : 1.7f) + (float)rnd.NextDouble() * 0.6f;
                    run.GigStep = rnd.Next(6) == 0 ? (int)Math.Abs(to - run.X) / 2 : -1;   // a wobble somewhere along the way
                    continue;
                }
                if (run.Pose == 9 && run.GigStep > 0 && Math.Abs(run.TargetX - run.X) <= run.GigStep)
                {   // whoops
                    run.GigStep = -t - 40; run.GigA = run.TargetX; run.TargetX = run.X; SetPose(run, 10); Say(run, BubbleArt.Bang, 30);
                    continue;
                }
                if (run.Pose == 10 && run.GigStep < 0 && t >= -run.GigStep) { run.TargetX = run.GigA; run.GigStep = -1; SetPose(run, 9); continue; }
                if (run.Pose == 9 && Math.Abs(run.TargetX - run.X) <= 1.5f)
                {
                    if (leg < team.Count - 1)
                    {   // tag! the fish changes flippers
                        var next = team[leg + 1];
                        if (g.Batons[s] != null) g.Batons[s].Owner = next;
                        SetPose(run, 14); run.FaceDir = d;
                        g.Hits[s] = leg + 1;
                        Say(next, BubbleArt.Bang, 25);
                    }
                    else
                    {   // over the line
                        g.StageOf[s] = 9; SetPose(run, 20);
                        if (g.Win < 0) { g.Win = s; g.Mark = t; Say(run, BubbleArt.Star, 60); }
                    }
                }
            }
            if (g.Win >= 0 && t == g.Mark + 90) Cheer(g, g.Win);
            if ((g.Win >= 0 && t > g.Mark + 330) || t > 2400) EndGig(g);
        }

        // ---- the fort siege: build a wall, then lob snowballs over it. Wobble's wall stands up better.
        void Siege(Gig g)
        {
            int t = g.T;
            bool wob = Side(g, 0).Exists(q => q.Name == "Wobble");
            if (t == 1)
            {
                foreach (var q in g.Crew) SetPose(q, 7);
                g.Max[0] = wob ? 16 : 9 + rnd.Next(5); g.Max[1] = wob ? 8 + rnd.Next(3) : 9 + rnd.Next(5);
                g.Owned = new IntPtr[1][];
                g.Owned[0] = new IntPtr[SnowArt.FortStages];
                for (int i = 0; i < SnowArt.FortStages; i++)
                    using (var b = SnowArt.RenderFort(i)) { b.RotateFlip(RotateFlipType.RotateNoneFlipX); g.Owned[0][i] = Art.ToHBitmap(b); }
            }
            for (int s = 0; s < 2; s++)
            {
                const int full = SnowArt.FortStages - 2;     // 3: the finished wall (4 is what's left after it falls down)
                int st = t < 20 ? -1 : t < 320 ? Math.Min(full, (t - 20) / 70)
                       : g.Hits[s] >= g.Max[s] ? full + 1                                                   // down it comes
                       : Math.Max(0, full - g.Hits[s] * (full + 1) / Math.Max(1, g.Max[s]));               // knocked down a row at a time
                if (st != g.StageOf[s])
                {
                    g.StageOf[s] = st;
                    if (st >= 0) BothDraw(g, s, s == 0 ? fortHbm[st] : g.Owned[0][st], SnowArt.FortW, SnowArt.FortH);
                    if (t > 320) Flakes(g.Spot[s], g.Floor - 20, 3);
                }
            }
            if (t == 300 && wob) { var w = Side(g, 0).Find(q => q.Name == "Wobble"); if (w != null) Say(w, BubbleArt.Star, 45); }
            if (t == 330) { foreach (var q in g.Crew) SetPose(q, 46); foreach (var q in new[] { g.Fam[0], g.Fro[0] }) Say(q, BubbleArt.Bang, 40); }
            if (t > 340 && g.Win < 0)
                for (int s = 0; s < 2; s++)
                    foreach (var q in Side(g, s))
                    {
                        if (q.ThrowAnim > 0)
                        {
                            if (--q.ThrowAnim == 8)
                            {   // over the wall it goes
                                const float T = 34f, grav = 0.25f;
                                var b = new Snowball { X = q.X + q.Dir * 8, Y = q.Y - 34, FromLeft = s == 0 };
                                float tx = g.Spot[1 - s] + rnd.Next(-26, 27), ty = g.Floor - 26;
                                b.Vx = (tx - b.X) / T; b.Vy = (ty - b.Y) / T - 0.5f * grav * T; b.Flight = (int)T;
                                b.Win = new SpriteWindow(SnowArt.BallSize, SnowArt.BallSize, true); b.Win.Show();
                                g.Balls.Add(b);
                            }
                        }
                        else if (rnd.Next(55) == 0) q.ThrowAnim = 22;
                    }
            for (int i = g.Balls.Count - 1; i >= 0; i--)
            {
                var b = g.Balls[i];
                b.X += b.Vx; b.Y += b.Vy; b.Vy += 0.25f;
                if (++b.Life >= b.Flight)
                {   // thud
                    int s = b.FromLeft ? 1 : 0;
                    Flakes(b.X, b.Y, 2);
                    if (g.Win < 0) g.Hits[s]++;
                    b.Win.Close(); g.Balls.RemoveAt(i);
                    if (g.Win < 0 && g.Hits[s] >= g.Max[s])
                    {   // the wall's down: they give up
                        g.Mark = t;
                        Cheer(g, 1 - s);
                        foreach (var q in Side(g, s)) SetPose(q, 13);
                        var lead = Side(g, s).Find(IsHead) ?? Side(g, s)[0];
                        PeaceFlagFor(lead, g);
                    }
                    continue;
                }
                b.Win.Draw(screenDC, memDC, ballHbm, (int)b.X - SnowArt.BallSize / 2, (int)b.Y - SnowArt.BallSize / 2);
            }
            if (t > 2000 && g.Win < 0) { g.Win = 2; g.Mark = t; foreach (var q in g.Crew) { SetPose(q, 15); } }   // stalemate: everyone's tired
            if (g.Win >= 0 && t > g.Mark + 300) EndGig(g);
        }

        void PeaceFlagFor(Penguin p, Gig g)
        {
            if (p == null) return;
            SetPose(p, 1);
            HoldFlag(p, aPeace, PropArt.PeaceW, PropArt.PeaceH, 21, 10, delegate { return gigs.Contains(g); });
        }

        // ---- the fishing contest: biggest catch wins. Pebble and Mochi both cheat, and both get caught.
        void Contest(Gig g)
        {
            int t = g.T;
            bool honest = g.Sub == 1;
            if (t == 1)
            {
                g.Sub = rnd.Next(2) == 0 ? 1 : 0; honest = g.Sub == 1;
                var hole = new[] { new[] { holeHbm[2] }, (IntPtr[])null };
                foreach (var q in g.Crew)
                {
                    g.Seat[q] = q.X;
                    SetPose(q, 7);
                    Place(hole, SnowArt.HoleW, SnowArt.HoleH, q.X + q.Dir * 16, g.Floor + 3, null, delegate { return gigs.Contains(g); });
                    int r = rnd.Next(10);
                    g.Size[q] = r < 5 ? 0 : r < 9 ? 1 : 2;
                    q.GigStep = 180 + rnd.Next(420);                   // when they get a bite
                    if (q.Name == "Pebble" && !honest) { q.GigStep = 120; g.Size[q] = 2; }   // suspiciously quick... and suspiciously big
                }
            }
            if (t == 60) foreach (var q in g.Crew) SetPose(q, 43);
            foreach (var q in g.Crew)
            {
                if (q.GigStep <= 0) continue;
                if (t == q.GigStep - 35) SetPose(q, 44);               // a bite! tug, tug
                if (t == q.GigStep)
                {
                    q.GigStep = 0;
                    SetPose(q, 20);
                    var qq = q; int sz = g.Size[q];
                    Hold(q, aCatch[sz], PropArt.CatchW[sz], PropArt.CatchH[sz], 3, HeadOf(q) + 8, null,
                         delegate { return gigs.Contains(g) && g.Size.ContainsKey(qq) && g.Size[qq] == sz; });
                    Say(q, sz == 2 ? BubbleArt.Star : BubbleArt.Fish, 45);
                    if (q.Name == "Pebble" && !honest) foreach (var o in g.Crew) if (o != q && rnd.Next(2) == 0) Say(o, BubbleArt.Question, 40);
                    if (q.Name == "Mochi" && !honest) { g.Size[q] = -1; SetPose(q, 34); }    // ...and it's gone. Nom.
                }
            }
            var mochi = g.Crew.Find(q => q.Name == "Mochi");
            if (mochi != null && t == 700 && !honest)
            {   // a fish goes missing from next door
                var near = g.Crew.FindAll(q => q != mochi && g.Size.ContainsKey(q) && g.Size[q] >= 0 && q.GigStep == 0);
                near.Sort((a, b) => Math.Abs(a.X - mochi.X).CompareTo(Math.Abs(b.X - mochi.X)));
                if (near.Count > 0)
                {
                    var v = near[0]; int sz = g.Size[v];
                    g.Size[v] = -1; SetPose(v, 16); Say(v, BubbleArt.Bang, 45);
                    g.Size[mochi] = sz;
                    SetPose(mochi, 20);
                    var mm = mochi;
                    Hold(mochi, aCatch[sz], PropArt.CatchW[sz], PropArt.CatchH[sz], 3, HeadOf(mochi) + 8, null, delegate { return gigs.Contains(g) && g.Size.ContainsKey(mm) && g.Size[mm] == sz; });
                }
            }
            if (t == 820 && !honest)
            {   // the weigh-in. The cheats are found out.
                foreach (var q in g.Crew)
                    if ((q.Name == "Pebble" || q.Name == "Mochi") && g.Size.ContainsKey(q) && g.Size[q] >= 0)
                    {
                        g.Size[q] = -1; SetPose(q, 16);
                        var mum = g.Crew.Find(o => o.Name == (IsFrost(q) ? "Juniper" : "Waddles")) ?? g.Crew.Find(o => IsHead(o) && IsFrost(o) == IsFrost(q));
                        if (mum != null) Say(mum, BubbleArt.Grr, 50);
                    }
            }
            if (t > 828 && t < 896)
            {   // the weigh-in: everyone has a good look at everyone else's fish
                for (int i = 0; i < g.Crew.Count; i++)
                {
                    var q = g.Crew[i];
                    if ((t + i * 7) % 22 == 0) q.FaceDir = -q.FaceDir;
                    if ((t + i * 13) % 61 == 0 && rnd.Next(2) == 0) Say(q, rnd.Next(3) == 0 ? BubbleArt.Grr : BubbleArt.Question, 30);
                }
            }
            if (t == 896) foreach (var q in g.Crew) q.FaceDir = IsFrost(q) ? -1 : 1;     // back to their own hole for the result
            if (t == 900)
            {
                Penguin best = null;
                foreach (var q in g.Crew)
                    if (g.Size.ContainsKey(q) && g.Size[q] >= 0 && (best == null || g.Size[q] > g.Size[best] || (g.Size[q] == g.Size[best] && rnd.Next(2) == 0))) best = q;
                if (best != null) { Cheer(g, IsFrost(best) ? 1 : 0); SetPose(best, 37); Say(best, BubbleArt.Star, 60); }
                else { g.Win = 2; foreach (var q in g.Crew) Say(q, BubbleArt.Question, 40); }
                g.Act = best;
            }
            if (honest && g.Act != null && g.Crew.Contains(g.Act)) ContestParade(g, t);
            if (t == (honest && g.Act != null ? 1560 : 1150)) EndGig(g);
        }

        // A fair win: the winner's side marches a lap of honour behind them, flag and all. The others clap. Mostly.
        void ContestParade(Gig g, int t)
        {
            var best = g.Act;
            bool fro = IsFrost(best);
            int dir = fro ? -1 : 1;                                   // out across the other side's holes, showing off
            var team = g.Crew.FindAll(q => IsFrost(q) == fro);
            team.Remove(best); team.Insert(0, best);
            if (t == 980)
            {
                for (int i = 0; i < team.Count; i++)
                {
                    var q = team[i];
                    q.TargetX = best.X + dir * (170 - i * 26); q.GigV = 0.9f; q.FaceDir = dir;
                    SetPose(q, i == 0 ? 20 : 30);
                }
                if (team.Count > 1)
                {
                    var fb = team[1];
                    HoldFlag(fb, fro ? aFlagFro : aFlagFam, delegate { return gigs.Contains(g) && g.T < 1500; });
                }
                foreach (var q in g.Crew)
                    if (IsFrost(q) != fro) { SetPose(q, 14); q.FaceDir = -dir; }
                var rival = g.Crew.Find(q => IsHead(q) && IsFrost(q) != fro);
                if (rival != null) { SetPose(rival, 16); Say(rival, BubbleArt.Grr, 50); }     // (the captain, or Ziggy, is a little less gracious)
                Say(best, BubbleArt.Star, 60);
            }
            if (t > 980 && t < 1260 && t % 45 == 0) Say(team[(t / 45) % team.Count], t % 90 == 0 ? BubbleArt.Note : BubbleArt.Heart, 35);
            if (t == 1260)
            {   // and back again
                foreach (var q in team)
                {
                    float seat; if (g.Seat.TryGetValue(q, out seat)) q.TargetX = seat;
                    q.FaceDir = -dir;
                }
            }
            if (t == 1480) foreach (var q in g.Crew) { q.FaceDir = IsFrost(q) ? -1 : 1; SetPose(q, 1); }
        }

        // ---- the talent show: two acts from each side on a little stage; each side cheers its own
        void TalentShow(Gig g)
        {
            int t = g.T;
            float c = g.Center;
            if (t == 1)
            {
                foreach (var q in g.Crew) SetPose(q, 2);
                Place(aStage, PropArt.StageW, PropArt.StageH, c, g.Floor, delegate { return (ticks / 20) % 2; }, delegate { return gigs.Contains(g); });
            }
            const int Len = 300;
            int a = (t - 40) / Len, s = (t - 40) % Len;
            if (t >= 40 && a < g.Acts.Count)
            {
                var p = g.Acts[a];
                if (!g.Crew.Contains(p)) return;
                int pose = TalentActs[p.Name];
                bool fro = IsFrost(p);
                if (s == 0)
                {
                    foreach (var q in g.Crew) if (q != p) SetPose(q, 2);
                    p.TargetX = GigX(g, c); p.GigV = 1.1f; p.FaceDir = fro ? -1 : 1; SetPose(p, 0);
                }
                if (s == 70) { p.GigLift = 7; p.HopV = -2.8f; SetPose(p, pose == 15 ? 5 : pose); p.FaceDir = rnd.Next(2) == 0 ? 1 : -1; }
                if (s > 70 && s < 230)
                {
                    if ((pose == 11 || pose == 5) && s % 22 == 0) Note(p);
                    if ((pose == 41 || pose == 26) && p.HopV == 0 && p.HopOff == -p.GigLift && s % 26 == 0) p.HopV = -3.4f;
                    if (pose == 15 && s == 130) SetPose(p, 15);                           // Pebble's act: he yawns...
                    if (pose == 15 && s == 175) { SetPose(p, 4); Say(p, BubbleArt.Zzz, 50); }   // ...and that's his act
                    if (s == 150) Say(p, BubbleArt.Star, 40);
                }
                if (s == 230)
                {   // applause! (from their own side)
                    SetPose(p, pose == 15 ? 4 : 1);
                    foreach (var q in g.Crew)
                    {
                        if (q == p) continue;
                        bool mine = IsFrost(q) == fro;
                        bool sweet = (p.Name == "Pip" && q.Name == "Pearl") || (p.Name == "Pearl" && q.Name == "Pip");
                        SetPose(q, mine || sweet ? 14 : rnd.Next(2) == 0 ? 16 : 15);
                        if (sweet) Say(q, BubbleArt.Heart, 50);
                    }
                }
                if (s == 265)
                {   // back to their seat
                    p.GigLift = 0; p.HopOff = 0; SetPose(p, 0);
                    float seat; if (g.Seat.TryGetValue(p, out seat)) p.TargetX = seat;
                    p.FaceDir = fro ? -1 : 1;
                }
                return;
            }
            int e = t - 40 - g.Acts.Count * Len;
            if (e == 10) foreach (var q in g.Crew) SetPose(q, 1);
            if (e == 30) foreach (var q in new[] { g.Fam[0], g.Fro[0] }) if (g.Crew.Contains(q)) { SetPose(q, 20); Say(q, BubbleArt.Star, 50); }   // "we won!" "no, WE won!"
            if (e == 90) { var z = g.Fam[0]; var b = g.Fro[0]; if (g.Crew.Contains(z)) Say(z, BubbleArt.Grr, 40); if (g.Crew.Contains(b)) Say(b, BubbleArt.Grr, 40); }
            if (e == 150) foreach (var q in g.Crew) SetPose(q, 14);                     // ...everyone claps anyway
            if (e == 330) EndGig(g);
        }

        void EndGigs() { foreach (var g in gigs.ToArray()) EndGig(g); }

        void UpdateProps()
        {
            for (int i = props.Count - 1; i >= 0; i--)
            {
                var pr = props[i];
                if (--pr.Life <= 0) { pr.Win.Close(); props.RemoveAt(i); continue; }
                if (pr.Life < 90 || pr.Life % 30 == 0)
                    pr.Win.Draw(screenDC, memDC, pr.Hbm, pr.X, pr.Y, (byte)Math.Min(255, pr.Life * 255 / 90));
            }
        }

        void ClearProps() { foreach (var pr in props) pr.Win.Close(); props.Clear(); }

        void UpdateGigs() { for (int i = gigs.Count - 1; i >= 0; i--) if (i < gigs.Count) UpdateGig(gigs[i]); }

        void UpdateGig(Gig g)
        {
            foreach (var q in g.Crew.ToArray())
                if (q.Job != g || (q.State != GIG && q.State != GOTO && q.State != SUMMON))
                {   // picked up, fell off something...: out of it
                    g.Crew.Remove(q);
                    if (q.Job == g) { q.Job = null; q.Pose = 0; q.GigV = 0; q.GigLift = 0; q.HopOff = 0; }
                }
            if (g.Kind == FlipKind && g.Crew.Count > 0 && !g.Crew.Contains(g.Host)) g.Host = g.Crew[0];   // (anyone can carry on)
            if (!g.Crew.Contains(g.Host) || g.Crew.Count < 2) { EndGig(g); return; }
            if (g.Phase == 0)
            {   // everyone making their way over
                bool there = g.Crew.TrueForAll(q => q.State == GIG && Math.Abs(q.TargetX - q.X) <= 1.5f);
                if (!there && --g.Wait > 0) return;
                if (!there)
                    foreach (var q in g.Crew.ToArray())
                        if (q.State != GIG) { g.Crew.Remove(q); q.Job = null; q.Pose = 0; q.State = LOOK; q.Timer = 30; q.Tick = 0; }
                if (!g.Crew.Contains(g.Host) || g.Crew.Count < 2) { EndGig(g); return; }
                g.Phase = 1; g.T = 0; g.Floor = (int)g.Host.Y;
            }
            g.T++;
            foreach (var q in g.Crew)
                if (q.Pose == 26 && q.HopOff == 0 && q.HopV == 0 && (ticks + q.Name.Length) % 22 == 0) q.HopV = -3.4f;   // copycat: bunny hops
            switch (g.Kind - GigFirst)
            {
                case 0: Storytime(g); break;
                case 1: SingAlong(g); break;
                case 2: FortBuilding(g); break;
                case 3: SlideTrain(g); break;
                case 4: Concert(g); break;
                case 5: Copycat(g); break;
                case 6: Drill(g); break;
                case 7: Knitting(g); break;
                case 8: Workout(g); break;
                case 9: Portrait(g); break;
                case 10: TasteTest(g); break;
                case 12: BuildOff(g); break;
                case 13: Relay(g); break;
                case 14: Siege(g); break;
                case 15: Contest(g); break;
                case 16: TalentShow(g); break;
                case 17: Flipmas(g); break;
                default: HideAndSeek(g); break;
            }
        }

        bool AllThere(Gig g) { return g.Crew.TrueForAll(q => Math.Abs(q.TargetX - q.X) <= 1.5f); }
        Penguin Someone(Gig g, bool host) { var c = host ? g.Crew : g.Crew.FindAll(q => q != g.Host); return c.Count > 0 ? c[rnd.Next(c.Count)] : null; }
        void Note(Penguin q) { SpawnFloaty(4, q.X + q.Dir * 6, q.Y - HeadOf(q) - 4, q.Dir * 0.2f + (float)(rnd.NextDouble() - 0.5) * 1.0f, -0.55f - (float)rnd.NextDouble() * 0.35f, 0, 80, 40); }
        void Flakes(float x, float y, int n)
        {
            for (int k = 0; k < n; k++)
                SpawnFloaty(2, x + (float)(rnd.NextDouble() * 2 - 1) * 20, y, (float)(rnd.NextDouble() * 3 - 1.5), -1.4f - (float)rnd.NextDouble() * 1.4f, 0.08f, 50, 50);
        }

        int GigFrame(Penguin p, ref int drawDir)
        {
            int t = p.Tick;
            if (p.Pose == 9) return (ticks / 5) % 2 == 0 ? Art.Slide : Art.SlideB;          // wheee
            if (p.Pose >= 50) { int ff = FlipFrame(p, ref drawDir); if (ff >= 0) return ff; }
            if (Math.Abs(p.TargetX - p.X) > 1.5f) return (t / 7) % 2 == 0 ? Art.WalkA : Art.WalkB;
            switch (p.Pose)
            {
                case 1:  return p.HopOff < 0 ? Art.ArmsUp : Art.Stand;
                case 2:  return (t / 90) % 4 == 3 ? Art.SitBlink : Art.Sit;                  // listening
                case 3:  return (t / 30) % 2 == 0 ? Art.SitNod : Art.Sit;                    // nodding off...
                case 4:  return (t / 45) % 2 == 0 ? Art.SitSleepA : Art.SitSleepB;           // ...gone
                case 5:  return (t / 14) % 2 == 0 ? Art.HumA : Art.HumB;                     // telling / singing
                case 6:  return (ticks / 24) % 2 == 0 ? Art.SwayL : Art.SwayR;               // all swaying together
                case 7:  return (t / 6) % 2 == 0 ? Art.BuildA : Art.BuildB;                  // packing snow / hammering
                case 8:  return Art.Crouch;                                                 // scooping up snow
                case 10: return t < 16 ? Art.DiveA : Art.PlantA;                            // whoops
                case 11: return (t / 7) % 2 == 0 ? Art.GuitarA : Art.GuitarB;
                case 12: if ((t / 16) % 2 == 1) drawDir = -p.Dir; return (t / 8) % 2 == 0 ? Art.ArmsUp : Art.WaveA;   // dancing
                case 13: return (t / 6) % 2 == 0 ? Art.DazedA : Art.DazedB;
                case 14: return (t / 7) % 2 == 0 ? Art.WaveA : Art.WaveB;                    // clapping, cheering
                case 15: return (t / 20) % 2 == 0 ? Art.YawnA : Art.YawnB;
                case 16: return Art.Grump;
                case 17: return Art.Salute;
                // copycat moves
                case 20: return Art.ArmsUp;
                case 21: return Art.Crouch;
                case 22: return (t / 10) % 2 == 0 ? Art.BalanceA : Art.BalanceB;
                case 23: { int s = (t / 5) % 4; if (s == 2) drawDir = -p.Dir; return s % 2 == 1 ? Art.Back : Art.Stand; }   // spin!
                case 24: return Art.Stretch;
                case 25: return Art.Salute;
                case 26: return p.HopOff < 0 ? Art.ArmsUp : Art.Stand;                      // hop
                case 27: return (t / 7) % 2 == 0 ? Art.WaveA : Art.WaveB;
                case 28: return Art.Tease;
                case 30: return (t / 8) % 2 == 0 ? Art.WalkA : Art.WalkB;                    // marching on the spot
                case 31: return (t / 7) % 2 == 0 ? Art.KnitA : Art.KnitB;
                case 32: return (t / 9) % 2 == 0 ? Art.DrawA : Art.DrawB;
                case 33: return (t / 14) % 2 == 0 ? Art.SitEatA : Art.SitEatB;
                case 34: return (t / 12) % 2 == 0 ? Art.EatA : Art.EatB;
                case 35: return Art.Attention;
                case 36: return Art.Doze;
                case 37: return (t / 40) % 2 == 0 ? Art.PoseA : Art.PoseB;
                case 38: return (t / 14) % 2 == 0 ? Art.Crouch : Art.Stand;                  // squats
                case 39: return Art.Back;                                                   // eyes shut, counting
                case 40: return (t / 4) % 2 == 0 ? Art.ShiverA : Art.ShiverB;
                case 41: return p.HopOff < 0 ? Art.ArmsUp : Art.Stand;                      // star jumps
                case 42: return (t / 4) % 2 == 0 ? Art.WalkA : Art.WalkB;                    // running on the spot
                case 43: return (t / 40) % 2 == 0 ? Art.FishA : Art.FishB;                   // fishing
                case 44: return (t / 4) % 2 == 0 ? Art.FishTug : Art.FishA;                  // a bite!
                case 46: return p.ThrowAnim > 8 ? Art.WaveB : p.ThrowAnim > 0 ? Art.FlyA : Art.Crouch;   // behind the wall... up, throw, duck
            }
            return Art.Stand;
        }

        // ================================================================ Flipmas: the biggest night of the year (whenever it comes round)
        // A truce, a tree, everyone decorating it in their own way, the star, presents across the fence (new pairs every time),
        // carols in the snow, a photo, and a nap round the tree. The tree stays up, twinkling, for ten minutes afterwards.
        public const int FlipKind = 27;
        class FlipState
        {
            public Gig G;
            public int Step, Mark = 1, Sub, SubAt, Sub2, Arr, Act, ActAt, Side, Wave, WaveAt, ClapUntil, PlacedAt, DirAt;
            public int TreeF, Lights, Baubles, Stockings, Cookies, Misc, Pile;
            public bool Lit, Garland, Pearls, Star, Done, Snow;
            public float TreeX;
            public Penguin Hauler, Lifter, Placer, Napper;
            public Thing Tree, StarT, LightsT, GarlandT, BaublesT, StockT, CookieT, PearlT, MiscT, PileT;
            public List<Func<int, bool>> Acts;
            public List<List<Penguin>> Groups = new List<List<Penguin>>();
            public readonly Dictionary<Penguin, Thing> Gifts = new Dictionary<Penguin, Thing>();
            public readonly Dictionary<Thing, int> GiftF = new Dictionary<Thing, int>();
            public readonly Dictionary<List<Penguin>, int> GroupAt = new Dictionary<List<Penguin>, int>();
            public readonly Dictionary<Penguin, int> CrouchAt = new Dictionary<Penguin, int>();
            public readonly List<Penguin> Picked = new List<Penguin>(), All = new List<Penguin>();
            public SpriteWindow Flash; public IntPtr FlashBmp; public int FX, FY, FlashT;
        }
        FlipState flipNow;
        int treeUntil;                    // the tree (and the hats) stay up till then
        string lastGifts = "";            // last time's gift pairs (not the same again)

        public bool StartFlipmas()
        {
            if (GroupBusy() || ticks < shooUntil) return false;
            var fam = penguins.FindAll(q => IsCore(q) && Recruitable(q));
            var fro = frostOn ? penguins.FindAll(JoinableFrost) : new List<Penguin>();
            if (fam.Count + fro.Count < 3) return false;
            foreach (var team in new[] { fam, fro })
            {
                var lead = team.Find(q => q.Name == "Ziggy" || q.Name == "Bubbles");
                if (lead != null) { team.Remove(lead); team.Insert(0, lead); }
            }
            float c = MiddleSpot(290);
            var g = new Gig { Kind = FlipKind, Host = fam.Count > 0 ? fam[0] : fro[0], Fam = fam, Fro = fro, Center = c, Wait = 700 };
            var all = new List<Penguin>(fam); all.AddRange(fro);
            for (int i = 0; i < all.Count; i++)
            {
                var q = all[i];
                float x;
                if (fro.Count == 0) x = c + (i % 2 == 0 ? -1 : 1) * (82 + 30 * (i / 2));             // just the family: round both sides
                else { bool fr = IsFrost(q); x = c + (fr ? 1 : -1) * (82 + 27 * (fr ? fro.IndexOf(q) : fam.IndexOf(q))); }
                GigSpot(g, q, x, x < c ? 1 : -1);
                g.Seat[q] = q.TargetX;
            }
            g.Crew.AddRange(all);
            gigs.Add(g);
            treeUntil = 0;                                                                        // last time's tree comes down
            flipNow = new FlipState { G = g };
            flipNow.All.AddRange(all);
            foreach (var q in new[] { fam.Count > 0 ? fam[0] : null, fro.Count > 0 ? fro[0] : null }) if (q != null) Say(q, BubbleArt.Star, 60);
            return true;
        }

        // Finished (Done) or called off: the tree stays up a while, or comes straight down.
        void FlipDone(Gig g)
        {
            var f = flipNow; flipNow = null;
            CloseFlash(f);
            if (f.Done)
            {
                treeUntil = ticks + 18000;                                                        // ten minutes, twinkling
                foreach (var q in f.All) if (q.SantaUntil > ticks) q.SantaUntil = treeUntil;      // ...hats on till it goes
                if (g.Fro != null && g.Fro.Count > 0) Nudge(-8);
            }
            else
            {
                treeUntil = 0;
                foreach (var q in f.All) q.SantaUntil = 0;
            }
        }

        void FlipEnd(Gig g, FlipState f)
        {
            f.Done = true;
            var crew = new List<Penguin>(g.Crew);
            EndGig(g);
            foreach (var q in crew)
                if (q.OnFloor) { q.State = SLEEP; q.Timer = 1800 + rnd.Next(1800); q.Tick = 0; }    // a good long nap by the tree, all of them
        }

        bool In(Gig g, Penguin q) { return q != null && g.Crew.Contains(q); }
        Penguin Who(Gig g, string name) { var q = Core(name); return In(g, q) ? q : null; }
        Penguin FirstOf(Gig g, params string[] names) { foreach (var n in names) { var q = Who(g, n); if (q != null) return q; } return null; }
        static bool There(Penguin q) { return q == null || Math.Abs(q.TargetX - q.X) <= 1.5f; }
        int SideOf(Gig g, Penguin q) { float x; if (q == null) return -1; if (!g.Seat.TryGetValue(q, out x)) x = q.X; return x < g.Center ? -1 : 1; }
        void Go(Gig g, Penguin q, float x, int face, float speed = 1.2f, int pose = 0)
        {
            if (!In(g, q)) return;
            q.TargetX = GigX(g, x); q.FaceDir = face; q.GigV = speed; SetPose(q, pose);
        }
        void GoSeat(Gig g, Penguin q)
        {
            float x;
            if (In(g, q) && g.Seat.TryGetValue(q, out x)) Go(g, q, x, x < g.Center ? 1 : -1);
        }
        // Someone not doing anything just now
        Penguin Spare(Gig g, params Penguin[] not)
        {
            var f = flipNow;
            var l = g.Crew.FindAll(q => Array.IndexOf(not, q) < 0 && q.Pose == 0 && There(q) && (f == null || q != f.Napper));
            return l.Count > 0 ? l[rnd.Next(l.Count)] : null;
        }
        void FlipClap(Gig g, int dur)
        {
            var f = flipNow;
            foreach (var q in g.Crew)
                if (q.Pose == 0 && There(q) && q != f.Napper)
                {
                    SetPose(q, 14);
                    if (rnd.Next(4) == 0) Say(q, rnd.Next(2) == 0 ? BubbleArt.Star : BubbleArt.Heart, 40);
                }
            f.ClapUntil = g.T + dur;
        }
        // Walking over: -1 till they're there (or it's been a while), then how long since.
        static int Arrive(FlipState f, Penguin q, int u)
        {
            if (f.Sub == 0)
            {
                if (u > 0 && (There(q) || u > 360)) f.Sub = u;
                else return -1;
            }
            return u - f.Sub;
        }
        Thing TreeLayer(Gig g, IntPtr[][] art, Func<int> frame)
        {
            return Place(art, PropArt.DecoW, PropArt.DecoH, g.Center, g.Floor, frame, delegate { return gigs.Contains(g) || ticks < treeUntil; });
        }

        int FlipFrame(Penguin p, ref int drawDir)
        {
            int t = p.Tick;
            bool moving = Math.Abs(p.TargetX - p.X) > 1.5f;
            switch (p.Pose)
            {
                case 50: return Art.Shove;
                case 51: return moving ? -1 : (t / 6) % 2 == 0 ? Art.ShakeHandA : Art.ShakeHandB;
                case 52: return moving ? ((t / 7) % 2 == 0 ? Art.CarryA : Art.CarryB) : Art.GiftHold;
                case 53: if (moving) drawDir = -p.Dir; return (t / 9) % 2 == 0 ? Art.PullA : Art.PullB;
                case 54: return moving ? -1 : (t / 26) % 2 == 0 ? Art.HangA : Art.HangB;
                case 55: return moving ? -1 : Art.Steady;
                case 56: return (t / 9) % 2 == 0 ? Art.TangleA : Art.TangleB;
                case 57: return Art.TangleFlat;
                case 58: return Art.StarHold;
                case 59: return moving ? -1 : (ticks / 24) % 2 == 0 ? Art.CarolA : Art.CarolB;
                case 60: return (t / 16) % 2 == 0 ? Art.CookieA : Art.CookieB;
                case 61: return (t / 6) % 2 == 0 ? Art.UnwrapA : Art.UnwrapB;
                case 62: return moving ? -1 : Art.GiftHug;
                case 63: return moving ? -1 : Art.ShowPage;
                case 64: return moving ? -1 : Art.Flex;
                case 65: return (t / 30) % 2 == 0 ? Art.ScopeA : Art.ScopeB;
                case 66: return Art.PointWay;
                case 67: return Art.SkateBow;
                case 68: return Art.Curtsy;
                case 70: return Art.Doze;
                case 72: return (t / 12) % 2 == 0 ? Art.PatA : Art.PatB;
                case 73: return Art.ShowPage;
                case 74: return moving ? -1 : (t / 14) % 2 == 0 ? Art.LightsA : Art.LightsB;
                case 75: return moving ? -1 : Art.WrenchUp;
                case 76: return moving ? -1 : (t / 10) % 2 == 0 ? Art.GarlandA : Art.GarlandB;
                case 77: return Art.GarlandToss;
                case 78: return moving ? -1 : (t / 8) % 2 == 0 ? Art.KnitRedA : Art.KnitRedB;
                case 79: return moving ? -1 : Art.StockingUp;
                case 80: return moving ? -1 : (t / 11) % 2 == 0 ? Art.CookieHopA : Art.CookieHopB;
                case 81: return moving ? -1 : (t / 20) % 2 == 0 ? Art.PearlDrapeA : Art.PearlDrapeB;
                case 82: return moving ? -1 : (t / 30) % 2 == 0 ? Art.PebbleReachA : Art.PebbleReachB;
                case 83: return moving ? -1 : (t / 10) % 2 == 0 ? Art.BrushA : Art.BrushB;
                case 84: return moving ? -1 : (t / 40) % 2 == 0 ? Art.MapA : Art.MapB;
            }
            return -1;
        }

        void Flipmas(Gig g)
        {
            var f = flipNow;
            if (f == null || f.G != g) { EndGig(g); return; }
            int t = g.T, s = t - f.Mark;
            if (f.ClapUntil > 0 && t >= f.ClapUntil) { foreach (var q in g.Crew) if (q.Pose == 14) SetPose(q, 0); f.ClapUntil = 0; }
            if (t % 150 == 75 && f.Step < 6)
            {   // everyone else chatting away meanwhile
                var q = Spare(g);
                if (q != null) Say(q, new[] { BubbleArt.Heart, BubbleArt.Star, BubbleArt.Note, BubbleArt.Bang }[rnd.Next(4)], 40);
            }
            // what's on the tree so far (each its own layer, put up the first time it's needed)
            if (f.Lights > 0 && f.LightsT == null) f.LightsT = TreeLayer(g, aLights, delegate { return f.Lit ? 1 + (ticks / 18) % 3 : 0; });
            if (f.Garland && f.GarlandT == null) f.GarlandT = TreeLayer(g, aGarland, null);
            if (f.Baubles > 0 && f.BaublesT == null) f.BaublesT = TreeLayer(g, aBaubles, delegate { return f.Baubles; });
            if (f.Stockings > 0 && f.StockT == null) f.StockT = TreeLayer(g, aStockings, delegate { return f.Stockings; });
            if (f.Cookies > 0 && f.CookieT == null) f.CookieT = TreeLayer(g, aCookies, delegate { return f.Cookies; });
            if (f.Pearls && f.PearlT == null) f.PearlT = TreeLayer(g, aPearls, null);
            if (f.Misc > 0 && f.MiscT == null) f.MiscT = TreeLayer(g, aMisc, delegate { return f.Misc; });
            FlashStep(f);
            if (f.Snow && f.Step < 6 && t % 6 == 0)                                               // gently snowing, from Puddle's slide on (the finale has its own)
                SpawnFloaty(2, g.Center + (float)(rnd.NextDouble() * 2 - 1) * 330, g.Floor - 200 - rnd.Next(70),
                            (float)(rnd.NextDouble() - 0.5) * 0.4f, 0.55f + (float)rnd.NextDouble() * 0.35f, 0, 330, 60);
            bool next;
            switch (f.Step)
            {
                case 0: next = FlipHats(g, f, s); break;
                case 1: next = FlipTruce(g, f, s); break;
                case 2: next = FlipTree(g, f, s); break;
                case 3: next = FlipDecorate(g, f, s); break;
                case 4: next = FlipStar(g, f, s); break;
                case 5: next = FlipGifts(g, f, s); break;
                case 6: next = FlipFinale(g, f, s); break;
                default: FlipEnd(g, f); return;
            }
            if (next) { f.Step++; f.Mark = t + 1; f.Sub = 0; f.SubAt = 0; f.Sub2 = 0; f.Arr = 0; f.Act = 0; f.ActAt = 0; }
        }

        // ---- hats on!
        bool FlipHats(Gig g, FlipState f, int s)
        {
            if (s == 0) foreach (var q in g.Crew) SetPose(q, 0);
            if (s == 12)
                foreach (var q in g.Crew)
                {   // a Santa hat, for the ones with nothing on their heads (a hat on everyone and you can't tell who's who)
                    int a = q.Me.Accessory;
                    if (a != Art.Scarf && a != Art.Shawl && a != Art.NoOutfit && a != Art.FamBare) continue;
                    q.SantaUntil = int.MaxValue; Flakes(q.X, q.Y - HeadOf(q) - 4, 2);
                }
            if (s == 36)
                foreach (var q in g.Crew)
                {
                    SetPose(q, 1);
                    if (rnd.Next(2) == 0) q.HopV = -3.2f;
                    if (rnd.Next(3) == 0) Say(q, rnd.Next(2) == 0 ? BubbleArt.Star : BubbleArt.Hearts, 45);
                }
            if (s == 90) foreach (var q in g.Crew) SetPose(q, 0);
            return s >= 110;
        }

        // ---- the truce: Ziggy and Bubbles glare... Pip and Pearl give them a shove... they shake on it
        bool FlipTruce(Gig g, FlipState f, int s)
        {
            var z = Who(g, "Ziggy"); var b = Who(g, "Bubbles");
            if (z == null || b == null) return true;
            var pip = Who(g, "Pip"); var pearl = Who(g, "Pearl");
            float c = g.Center;
            if (s == 0) { Go(g, z, c - 34, 1, 1.6f); Go(g, b, c + 34, -1, 1.6f); }
            if (f.Arr == 0)
            {   // wait till the two of them are face to face
                if (s > 0 && ((There(z) && There(b)) || s > 300)) f.Arr = s; else return false;
            }
            int k = s - f.Arr;
            if (k == 0) { z.TargetX = z.X; b.TargetX = b.X; SetPose(z, 16); SetPose(b, 16); Say(z, BubbleArt.Grr, 50); Say(b, BubbleArt.Grr, 50); Feel(z, Art.Grumpy, 240); Feel(b, Art.Grumpy, 240); }
            if (k == 20) { Go(g, pip, c - 57, 1, 1.8f); Go(g, pearl, c + 57, -1, 1.8f); }            // the little ones sneak up right behind them
            if (f.Sub == 0)
            {   // ...and only push once they're both really there
                if (k > 20 && ((There(pip) && There(pearl)) || k > 320)) { f.Sub = 1; f.SubAt = s; } else return false;
            }
            int m = s - f.SubAt;
            if (m == 0)
            {   // a shove: all four moving together at the same pace, so the little ones stay right up against their backs
                Go(g, pip, c - 37, 1, 0.5f, 50); Go(g, pearl, c + 37, -1, 0.5f, 50);
                Go(g, z, c - 14, 1, 0.5f); Go(g, b, c + 14, -1, 0.5f);
                if (pip != null || pearl != null) { Feel(z, Art.Surprised, 70); Feel(b, Art.Surprised, 70); }
            }
            if (m == 70) { Go(g, pip, c - 46, 1, 0.5f); Go(g, pearl, c + 46, -1, 0.5f); SetPose(z, 51); SetPose(b, 51); Feel(z, Art.Grumpy, 90); Feel(b, Art.Plain, 90); }
            if (m == 110)
            {
                SpawnHeart(c, z.Y - 46);
                Feel(z, Art.Smug, 400); Feel(b, Art.Smug, 400);
                foreach (var q in new[] { pip, pearl }) if (q != null) { SetPose(q, 14); Say(q, BubbleArt.Hearts, 60); }
                FlipClap(g, 80);
                Nudge(-6);
            }
            if (m == 180) foreach (var q in new[] { z, b, pip, pearl }) GoSeat(g, q);
            return m >= 220;
        }

        // ---- the tree: Bolt hauls it in; Wobble holds it up (it falls on him); Bubbles says it's crooked
        bool FlipTree(Gig g, FlipState f, int s)
        {
            float c = g.Center;
            if (s == 0)
            {
                f.Hauler = FirstOf(g, "Bolt", "Ziggy", "Waddles", "Bubbles") ?? g.Host;
                f.Side = SideOf(g, f.Hauler);
                Go(g, f.Hauler, c + f.Side * 240, f.Side, 1.6f);
                Say(f.Hauler, BubbleArt.Bang, 40);
            }
            var h = In(g, f.Hauler) ? f.Hauler : null;
            var w = Who(g, "Wobble"); if (w == h) w = null;
            var bb = Who(g, "Bubbles"); if (bb == h) bb = null;
            if (f.Tree == null)
            {
                if (h != null && !(s > 5 && There(h)) && s < 300) return false;
                f.TreeX = h != null ? h.X + f.Side * 44 : c;                                  // here it comes, leaning on him
                f.TreeF = PropArt.Tilt(-12 * f.Side);
                f.Tree = Place(aTree, PropArt.TreeW, PropArt.TreeH, f.TreeX, g.Floor, delegate { return f.TreeF; }, delegate { return gigs.Contains(g) || ticks < treeUntil; });
                f.Tree.MoveX = delegate { return f.TreeX; };
                if (h != null) Go(g, h, c - f.Side * 44, f.Side, 0.6f, 53);
                f.Sub = 1; f.SubAt = s;
                return false;
            }
            int u = s - f.SubAt;
            if (f.Sub == 1)
            {   // hauling it to the middle
                if (h != null) f.TreeX = h.X + f.Side * 44;
                if (h == null || (u > 2 && There(h)) || u > 700)
                {
                    f.TreeX = c; f.TreeF = 0; Flakes(c, g.Floor - 4, 6);                      // thunk
                    if (h != null) { SetPose(h, 64); Say(h, BubbleArt.Star, 50); Feel(h, Art.Smug, 300); }
                    FlipClap(g, 60);
                    f.Sub = 2; f.SubAt = s;
                }
                return false;
            }
            if (f.Sub == 2)
            {
                if (u == 70 && h != null) Go(g, h, c + f.Side * 62, -f.Side);
                if (u == 110)
                {
                    if (w != null) { int ws0 = SideOf(g, w); Go(g, w, c + ws0 * 40, -ws0); f.Sub = 3; }
                    else { f.Sub = 4; if (bb != null) f.TreeF = PropArt.Tilt(6); }
                    f.SubAt = s; f.Arr = 0;
                }
                return false;
            }
            if (f.Sub == 3)
            {   // Wobble holds it steady. Mostly.
                if (w == null) { f.TreeF = 0; f.Sub = 4; f.SubAt = s; f.Arr = 0; return false; }
                int ws = SideOf(g, w);
                if (f.Arr == 0)
                {
                    if (u > 0 && (There(w) || u > 300)) { f.Arr = s; SetPose(w, 55); Say(w, BubbleArt.Star, 40); }
                    return false;
                }
                int v = s - f.Arr;
                if (v == 60) f.TreeF = PropArt.Tilt(12 * ws);
                if (v == 74) f.TreeF = 0;
                if (v == 100) { f.TreeF = PropArt.Tilt(12 * ws); Say(w, BubbleArt.Question, 30); }
                if (v == 112) f.TreeF = PropArt.Tilt(32 * ws);
                if (v == 120)
                {   // timber
                    f.TreeF = PropArt.Tilt(62 * ws); SetPose(w, 10); Say(w, BubbleArt.Bang, 50);
                    Flakes(c + ws * 80, g.Floor - 10, 8);
                    foreach (var q in g.Crew) if (q != w) Feel(q, Art.Surprised, 90);
                }
                if (v == 200 && h != null) Go(g, h, c - ws * 38, ws, 1.2f);
                if (v == 250 && h != null) SetPose(h, 55);
                if (v == 262) f.TreeF = PropArt.Tilt(32 * ws);
                if (v == 274) { f.TreeF = PropArt.Tilt(12 * ws); SetPose(w, 13); }
                if (v == 286) f.TreeF = 0;
                if (v == 296) { Feel(w, Art.Worried, 200); Say(w, BubbleArt.Cloud, 50); }
                if (v == 350)
                {
                    SetPose(w, 0); GoSeat(g, w);
                    if (h != null) Go(g, h, c + f.Side * 62, -f.Side);
                    f.TreeF = bb != null ? PropArt.Tilt(6) : 0;                                   // ...a bit crooked now
                    f.Sub = 4; f.SubAt = s; f.Arr = 0;
                }
                return false;
            }
            // Bubbles has a look through the spyglass: a bit to the left
            if (bb == null)
            {
                if (u == 0) { f.TreeF = 0; GoSeat(g, h); }
                return u >= 80;
            }
            int bs = SideOf(g, bb);
            if (u == 0) Go(g, bb, c + bs * 115, -bs);
            if (f.Arr == 0)
            {
                if (u > 0 && (There(bb) || u > 300)) { f.Arr = s; SetPose(bb, 65); }
                return false;
            }
            int k = s - f.Arr;
            if (k == 70) Say(bb, BubbleArt.Question, 45);
            if (k == 100 && h != null) Go(g, h, c + f.Side * 38, -f.Side, 1.2f);
            if (k == 112) { SetPose(bb, 66); bb.FaceDir = -bs; Say(bb, BubbleArt.Bang, 40); }
            if (k == 135 && h != null) SetPose(h, 55);
            if (k == 150) { f.TreeF = 0; Flakes(c, g.Floor - 90, 3); }
            if (k == 170) { SetPose(bb, 17); bb.FaceDir = -bs; Feel(bb, Art.Smug, 300); Say(bb, BubbleArt.Star, 45); }
            if (k == 215) { GoSeat(g, bb); GoSeat(g, h); }
            return k >= 250;
        }

        // ---- decorating: each in their own way, one after another
        bool FlipDecorate(Gig g, FlipState f, int s)
        {
            if (s == 0)
            {
                var A = new List<Func<int, bool>>();
                var w = Who(g, "Wobble"); var wd = Who(g, "Waddles"); var pd = Who(g, "Puddle"); var j = Who(g, "Juniper");
                var m = Who(g, "Mochi"); var pl = Who(g, "Pearl"); var pb = Who(g, "Pebble"); var d = Who(g, "Doodle");
                if (w != null) A.Add(u => ActLights(g, f, w, u));
                else { var q = wd ?? j ?? Spare(g, Who(g, "Bubbles")); A.Add(u => ActHang(g, f, q, u, v => { if (v == -1 || v == 70) f.Lights = 1; }, 110)); }
                if (wd != null) A.Add(u => ActGarland(g, f, wd, u));
                if (pd != null) A.Add(u => ActBaubles(g, f, pd, u));
                else { var q = Spare(g, wd, Who(g, "Bubbles")); A.Add(u => ActHang(g, f, q, u, v => { if (v == -1) f.Baubles = 6; else if (v > 0 && v % 18 == 0 && f.Baubles < 6) f.Baubles++; }, 120)); }
                if (j != null) A.Add(u => ActStockings(g, f, j, u));
                if (m != null) A.Add(u => ActCookies(g, f, m, u));
                if (pl != null) A.Add(u => ActPearls(g, f, pl, u));
                if (pb != null) A.Add(u => ActPebble(g, f, pb, u));
                if (w != null) A.Add(u => ActWrench(g, f, w, u));
                if (d != null) A.Add(u => ActPaint(g, f, d, u));
                f.Acts = A; f.Act = 0; f.ActAt = 0;
            }
            FlipDirect(g, f, s);
            if (f.Act >= f.Acts.Count) return s - f.ActAt > 40;
            if (f.Acts[f.Act](s - f.ActAt))
            {
                f.Act++; f.ActAt = s + 1; f.Sub = 0; f.Sub2 = 0;
                FlipClap(g, 50);
                var bb = Who(g, "Bubbles");
                if (bb != null && There(bb)) { SetPose(bb, 17); f.DirAt = s; Say(bb, BubbleArt.Star, 40); Feel(bb, Art.Smug, 120); }   // good work, crew
                if (f.Act >= f.Acts.Count && bb != null) GoSeat(g, bb);
            }
            return false;
        }

        // Bubbles runs the whole thing from the far end: spyglass, map, "THAT way!", a salute after each one's done
        void FlipDirect(Gig g, FlipState f, int s)
        {
            var bb = Who(g, "Bubbles");
            if (bb == null || f.Act >= f.Acts.Count) return;
            float c = g.Center;
            int bs = SideOf(g, bb);
            if (s == 0) { Go(g, bb, c + bs * 265, -bs); f.DirAt = 0; return; }
            if (!There(bb)) return;
            int k = s - f.DirAt;
            if (k < 0 || k % 70 != 0) return;
            switch ((k / 70) % 5)
            {
                case 0: SetPose(bb, 65); bb.FaceDir = -bs; break;                                                     // a look through the spyglass
                case 1: SetPose(bb, 66); bb.FaceDir = -bs; Say(bb, rnd.Next(2) == 0 ? BubbleArt.Bang : BubbleArt.Star, 35); break;   // THAT way!
                case 2: SetPose(bb, 84); bb.FaceDir = -bs; break;                                                     // checks the plan
                case 3: SetPose(bb, 65); bb.FaceDir = -bs; if (rnd.Next(3) == 0) Say(bb, BubbleArt.Question, 35); break;
                case 4: SetPose(bb, 66); bb.FaceDir = -bs; Say(bb, BubbleArt.Note, 35); break;
            }
        }

        // Someone hangs something on the tree: over they go, up on tiptoe a while, and there it is. (step(-1): nobody to do it)
        bool ActHang(Gig g, FlipState f, Penguin q, int u, Action<int> step, int len)
        {
            if (!In(g, q)) { step(-1); return true; }
            int qs = SideOf(g, q);
            if (u == 0) Go(g, q, g.Center + qs * 60, -qs);
            int v = Arrive(f, q, u);
            if (v < 0) return false;
            if (v == 0) SetPose(q, 54);
            step(v);
            if (v == len) GoSeat(g, q);
            return v >= len + 20;
        }

        // Wobble and the lights: round the tree... and round himself... and down. Oh, they work!
        bool ActLights(Gig g, FlipState f, Penguin w, int u)
        {
            float c = g.Center;
            if (!In(g, w)) { if (f.Lights == 0) f.Lights = 1; return true; }
            int ws = SideOf(g, w);
            if (u == 0) Go(g, w, c + ws * 72, -ws);
            int v = Arrive(f, w, u);
            if (v < 0) return false;
            if (v == 0) { SetPose(w, 74); Say(w, BubbleArt.Star, 40); }
            if (v == 50) { Go(g, w, c - ws * 72, -ws, 0.5f, 56); Feel(w, Art.Worried, 300); }
            if (v == 150) Say(w, BubbleArt.Question, 40);
            if (v == 230)
            {
                SetPose(w, 57); w.TargetX = w.X; Say(w, BubbleArt.Bang, 50); f.Lit = true;
                Flakes(w.X, g.Floor - 6, 6);
                foreach (var q in g.Crew) if (q != w) Feel(q, Art.Grin, 150);
                FlipClap(g, 70);
            }
            var helper = FirstOf(g, "Waddles", "Juniper", "Pebble");
            if (helper == w) helper = null;
            if (v == 320 && helper != null) Go(g, helper, w.X - ws * 24, ws);
            if (v == 370 && helper != null) SetPose(helper, 72);
            if (v == 430)
            {
                SetPose(w, 0); w.FaceDir = ws; Say(w, BubbleArt.Heart, 40); Feel(w, Art.Blush, 200);
                if (helper != null) GoSeat(g, helper);
            }
            if (v == 450) Go(g, w, c - ws * 60, ws);
            if (v == 480) SetPose(w, 74);
            if (v == 520) { f.Lights = 1; Say(w, BubbleArt.Star, 40); Feel(w, Art.Happy, 200); }
            if (v == 560) GoSeat(g, w);
            return v >= 580;
        }

        // Puddle: goggles down, a run-up, and a belly-slide right past the tree, flicking baubles on as she goes
        bool ActBaubles(Gig g, FlipState f, Penguin pd, int u)
        {
            float c = g.Center;
            if (!In(g, pd)) { f.Baubles = Math.Max(f.Baubles, 6); f.Snow = true; return true; }
            int ps = SideOf(g, pd);
            if (u == 0) Go(g, pd, c + ps * 200, -ps, 1.2f);
            int v = Arrive(f, pd, u);
            if (v < 0) return false;
            if (v == 0) { pd.GogglesUntil = ticks + 260; SetPose(pd, 8); Say(pd, BubbleArt.Bang, 30); }
            if (v == 30) Go(g, pd, c - ps * 200, -ps, 3.2f, 9);
            if (v > 30 && f.Sub2 == 0)
            {
                if (Math.Abs(pd.X - c) < 56 && f.Baubles < 6 && v % 3 == 0) f.Baubles++;
                if (v % 2 == 0)
                    for (int k = 0; k < 2; k++)                                                    // a spray kicked up behind her
                        SpawnFloaty(2, pd.X + ps * 14 + (float)(rnd.NextDouble() * 10 - 5), g.Floor - 4,
                                    ps * (0.6f + (float)rnd.NextDouble() * 1.8f), -1.8f - (float)rnd.NextDouble() * 1.8f, 0.07f, 90, 70);
                if (There(pd) || v > 300)
                {   // ta-da
                    f.Baubles = Math.Max(f.Baubles, 5);
                    SetPose(pd, 67); pd.FaceDir = ps; Say(pd, BubbleArt.Star, 50); Feel(pd, Art.Smug, 200); f.Snow = true;   // ...and from now on it snows
                    f.Sub2 = v;
                }
            }
            if (f.Sub2 > 0 && v < f.Sub2 + 200 && v % 4 == 0)                                    // ...and it drifts down round her for a while
                SpawnFloaty(2, (c + pd.X) / 2 + (float)(rnd.NextDouble() * 2 - 1) * 170, g.Floor - 130 - rnd.Next(70),
                            (float)(rnd.NextDouble() - 0.5) * 0.4f, 0.6f + (float)rnd.NextDouble() * 0.35f, 0, 260, 70);
            if (f.Sub2 > 0 && v == f.Sub2 + 70) GoSeat(g, pd);
            return f.Sub2 > 0 && v >= f.Sub2 + 90;
        }

        // Mochi hangs gingerbread penguins... and eats two of them. Caught.
        bool ActCookies(Gig g, FlipState f, Penguin m, int u)
        {
            if (!In(g, m)) return true;
            int ms = SideOf(g, m);
            if (u == 0) Go(g, m, g.Center + ms * 60, -ms);
            int v = Arrive(f, m, u);
            if (v < 0) return false;
            if (v == 0) SetPose(m, 80);
            if (v > 0 && v % 22 == 0 && v <= 88) f.Cookies = Math.Min(4, f.Cookies + 1);
            if (v == 110) { SetPose(m, 60); m.FaceDir = ms; f.Cookies = 3; }                   // just the one...
            if (v == 170) f.Cookies = 2;                                                       // ...two
            var who = FirstOf(g, "Juniper", "Waddles", "Bolt", "Pip");
            if (who == m) who = null;
            if (v == 200 && who != null) { Say(who, BubbleArt.Bang, 45); Feel(who, Art.Surprised, 90); }
            if (v == 215) { SetPose(m, 0); m.FaceDir = -ms; Feel(m, Art.Blush, 300); Say(m, BubbleArt.Heart, 40); }
            if (v == 270) GoSeat(g, m);
            return v >= 290;
        }

        // Pearl: a twirl, her string of pearls, a curtsy
        bool ActPearls(Gig g, FlipState f, Penguin pl, int u)
        {
            if (!In(g, pl)) return true;
            int ps = SideOf(g, pl);
            if (u == 0) Go(g, pl, g.Center + ps * 60, -ps);
            int v = Arrive(f, pl, u);
            if (v < 0) return false;
            if (v == 0) SetPose(pl, 23);
            if (v == 50) { SetPose(pl, 81); pl.FaceDir = -ps; }
            if (v == 100) { f.Pearls = true; Flakes(g.Center, g.Floor - 80, 3); }
            if (v == 120)
            {
                SetPose(pl, 68); Say(pl, BubbleArt.Heart, 45);
                var pip = Who(g, "Pip"); if (pip != null) Say(pip, BubbleArt.Hearts, 50);
            }
            if (v == 170) GoSeat(g, pl);
            return v >= 190;
        }

        // Pebble hangs his one ornament, and nods off against the tree. Waddles tucks him in.
        bool ActPebble(Gig g, FlipState f, Penguin pb, int u)
        {
            if (!In(g, pb)) return true;
            int ps = SideOf(g, pb);
            if (u == 0) Go(g, pb, g.Center + ps * 56, -ps, 0.7f);
            int v = Arrive(f, pb, u);
            if (v < 0) return false;
            if (v == 0) SetPose(pb, 82);
            if (v == 50) f.Misc |= 1;
            if (v == 80) SetPose(pb, 70);
            if (v == 140) { SetPose(pb, 4); Say(pb, BubbleArt.Zzz, 60); f.Napper = pb; }
            var tk = FirstOf(g, "Waddles", "Juniper");
            if (tk == pb) tk = null;
            if (v == 160 && tk != null) Go(g, tk, pb.X + ps * 40, -ps);
            if (v == 210 && tk != null) SetPose(tk, 72);
            if (v == 280 && tk != null) { SetPose(tk, 0); Say(tk, BubbleArt.Heart, 45); Feel(tk, Art.Soft, 300); }
            if (v == 310 && tk != null) GoSeat(g, tk);
            return v >= (tk != null ? 330 : 170);
        }

        // Wobble hangs his wrench up, proudly. Crooked.
        bool ActWrench(Gig g, FlipState f, Penguin w, int u)
        {
            if (!In(g, w)) return true;
            int ws = ClearSide(g, f, w);
            if (u == 0) Go(g, w, g.Center + ws * 60, -ws);
            int v = Arrive(f, w, u);
            if (v < 0) return false;
            if (v == 0) { SetPose(w, 75); Feel(w, Art.Determined, 120); }
            if (v == 50) { f.Misc |= 2; Say(w, BubbleArt.Star, 40); Feel(w, Art.Happy, 200); }
            if (v == 70) SetPose(w, 64);                                                       // ta-da
            if (v == 110) GoSeat(g, w);
            return v >= 130;
        }

        // Their side of the tree, unless Pebble's asleep there: then the other side (so he isn't in the way)
        int ClearSide(Gig g, FlipState f, Penguin q)
        {
            int sd = SideOf(g, q);
            if (f.Napper != null && In(g, f.Napper) && f.Napper != q) sd = f.Napper.X < g.Center ? 1 : -1;
            return sd;
        }

        // Doodle: palette, long brush, a squint at the tree... and she paints it. Polka dots on the pot.
        bool ActPaint(Gig g, FlipState f, Penguin d, int u)
        {
            float c = g.Center;
            if (!In(g, d)) return true;
            int ds = ClearSide(g, f, d);
            if (u == 0) Go(g, d, c + ds * 70, -ds);
            int v = Arrive(f, d, u);
            if (v < 0) return false;
            if (v == 0) { Say(d, BubbleArt.Question, 45); Feel(d, Art.Determined, 200); }           // hmm.
            if (v == 40) { SetPose(d, 83); Say(d, BubbleArt.Note, 40); }
            if (v == 110) { f.Misc |= 8; Flakes(c, g.Floor - 50, 3); }
            if (v == 160)
            {
                SetPose(d, 0); d.FaceDir = ds; Feel(d, Art.Smug, 300); Say(d, BubbleArt.Star, 45);   // there. Art.
                foreach (var q in g.Crew) if (q != d && rnd.Next(2) == 0) Feel(q, Art.Surprised, 80);
            }
            if (v == 210) GoSeat(g, d);
            return v >= 230;
        }

        // Waddles: swings the fish garland round like a skipping rope... and tosses it right up over the tree
        bool ActGarland(Gig g, FlipState f, Penguin wd, int u)
        {
            float c = g.Center;
            if (!In(g, wd)) { f.Garland = true; return true; }
            int ws = SideOf(g, wd);
            if (u == 0) Go(g, wd, c + ws * 66, -ws);
            int v = Arrive(f, wd, u);
            if (v < 0) return false;
            if (v == 0) { SetPose(wd, 76); Say(wd, BubbleArt.Note, 40); }
            if (v == 80) { SetPose(wd, 77); wd.HopV = -3f; }                                       // heave!
            if (v == 92) { f.Garland = true; Flakes(c, g.Floor - 110, 6); }
            if (v == 110) { SetPose(wd, 14); Say(wd, BubbleArt.Heart, 40); Feel(wd, Art.Happy, 300); }
            if (v == 150) GoSeat(g, wd);
            return v >= 170;
        }

        // Juniper knits the stockings there and then, and holds each one up: whose is it? (they cheer)
        bool ActStockings(Gig g, FlipState f, Penguin j, int u)
        {
            if (!In(g, j)) return true;
            int js = SideOf(g, j);
            if (u == 0) Go(g, j, g.Center + js * 70, -js);
            int v = Arrive(f, j, u);
            if (v < 0) return false;
            int n = Math.Min(12, f.All.Count);
            if (v == 0) { SetPose(j, 78); Feel(j, Art.Soft, 400); }
            if (v == 90) { SetPose(j, 79); Say(j, BubbleArt.Bang, 30); }
            if (v >= 90 && (v - 90) % 12 == 0 && f.Stockings < n)
            {
                var who = f.All[f.Stockings];
                f.Stockings++;
                if (In(g, who) && who != j && who != f.Napper)
                {
                    Say(who, rnd.Next(2) == 0 ? BubbleArt.Heart : BubbleArt.Star, 30);
                    if (who.Pose == 0 && There(who)) who.HopV = -2.6f;
                }
            }
            int end = 90 + n * 12;
            if (v == end + 10) { SetPose(j, 0); Say(j, BubbleArt.Heart, 40); }
            if (v == end + 50) GoSeat(g, j);
            return v >= end + 70;
        }

        // ---- the star: Pip on Ziggy's shoulders... not quite... the propeller does the rest
        bool FlipStar(Gig g, FlipState f, int s)
        {
            float c = g.Center;
            if (s == 0)
            {
                f.Lifter = FirstOf(g, "Ziggy", "Bolt", "Waddles", "Bubbles") ?? g.Crew.Find(q => !q.Me.Small) ?? g.Host;
                f.Placer = FirstOf(g, "Pip", "Pearl");
                if (f.Placer == f.Lifter) f.Placer = null;
                f.Side = SideOf(g, f.Lifter);
                Go(g, f.Lifter, c + f.Side * 24, -f.Side);
                Go(g, f.Placer, c + f.Side * 50, -f.Side);
            }
            var lf = In(g, f.Lifter) ? f.Lifter : null;
            var pc = In(g, f.Placer) ? f.Placer : null;
            if (f.Sub == 0)
            {
                if (s > 0 && ((There(lf) && There(pc)) || s > 360)) { f.Sub = 1; f.SubAt = s; }
                else return false;
            }
            int v = s - f.SubAt;
            if (!f.Star)
            {
                if (lf == null) PlaceStar(g, f);
                else if (pc != null)
                {
                    if (v == 0) { SetPose(lf, 20); Say(lf, BubbleArt.Bang, 30); }
                    if (v == 20) { pc.TargetX = lf.X; pc.GigV = 0.8f; pc.GigLift = HeadOf(lf) - 6; pc.HopV = -6.5f; SetPose(pc, 0); }   // up onto his shoulders
                    if (v == 70) { SetPose(pc, 58); pc.FaceDir = -f.Side; Say(pc, BubbleArt.Star, 40); }
                    if (v == 120) { Say(pc, BubbleArt.Question, 45); Feel(lf, Art.Determined, 200); }   // not quite...
                    if (pc.Name == "Pip")
                    {
                        if (v >= 160)
                        {   // ...the propeller does the rest
                            pc.TargetX = GigX(g, c); pc.GigV = 0.35f;
                            if (pc.GigLift < 122) pc.GigLift += 1f; else PlaceStar(g, f);
                        }
                    }
                    else
                    {
                        if (v == 160) { pc.HopV = -7f; pc.TargetX = GigX(g, c); pc.GigV = 0.6f; }  // a boost
                        if (v > 162 && pc.HopV >= 0) PlaceStar(g, f);
                    }
                }
                else
                {   // nobody small enough to lift: a big jump instead
                    if (v == 0) { SetPose(lf, 58); Say(lf, BubbleArt.Star, 40); }
                    if (v == 60) { lf.TargetX = GigX(g, c); lf.GigV = 0.5f; }
                    if (v == 110) lf.HopV = -7.2f;
                    if (v > 112 && lf.HopV >= 0) PlaceStar(g, f);
                }
                if (v > 500) PlaceStar(g, f);
                return false;
            }
            int w2 = g.T - f.PlacedAt;
            if (pc != null)
            {
                if (w2 == 1) SetPose(pc, 20);
                if (w2 > 30 && pc.GigLift > 0) { pc.GigLift = Math.Max(0, pc.GigLift - 1.2f); pc.TargetX = GigX(g, c + f.Side * 60); pc.GigV = 0.5f; }
            }
            if (lf != null && lf.Pose == 58 && w2 == 1) SetPose(lf, 20);
            if (w2 == 200)
            {
                f.Napper = null;
                foreach (var q in g.Crew) if (q.GigLift <= 0) { SetPose(q, 0); GoSeat(g, q); }
            }
            if (w2 > 200 && pc != null && pc.GigLift <= 0 && pc.HopOff == 0 && pc.Pose == 20) { SetPose(pc, 0); GoSeat(g, pc); }
            return w2 >= 260 && (pc == null || pc.GigLift <= 0);
        }

        void PlaceStar(Gig g, FlipState f)
        {
            if (f.Star) return;
            f.Star = true; f.PlacedAt = g.T;
            float c = g.Center;
            f.StarT = Place(aTopStar, PropArt.TopStarW, PropArt.TopStarH, c, g.Floor - PropArt.DecoH + 11, delegate { return 1 + (ticks / 22) % 2; },
                            delegate { return gigs.Contains(g) || ticks < treeUntil; });
            f.Lit = true;
            if (f.Lights == 0) f.Lights = 1;                                                  // (nobody hung the lights: they were in the box with the star)
            Flakes(c, g.Floor - PropArt.DecoH, 8);
            foreach (var q in g.Crew)
            {
                if (q == f.Placer) continue;
                if (q == f.Napper) { SetPose(q, 0); Say(q, BubbleArt.Bang, 40); Feel(q, Art.Surprised, 70); continue; }   // huh? what?
                if (q.Pose == 0 || q.Pose == 14 || q == f.Lifter) SetPose(q, rnd.Next(2) == 0 ? 12 : 14);
                if (rnd.Next(2) == 0) Say(q, new[] { BubbleArt.Star, BubbleArt.Hearts, BubbleArt.Note }[rnd.Next(3)], 50);
                Feel(q, Art.Happy, 300);
            }
            if (f.Placer != null && In(g, f.Placer)) { Say(f.Placer, BubbleArt.Star, 60); Feel(f.Placer, Art.Grin, 300); }
            if (g.Fro != null && g.Fro.Count > 0) Nudge(-4);
        }

        // ---- presents: each swaps with their counterpart next door. Ziggy and Bubbles first, Pip and Pearl last,
        // the rest in between (in a new order each time). Anyone whose counterpart isn't there pairs up with another such.
        static readonly string[][] GiftPairs = { new[] { "Puddle", "Bolt" }, new[] { "Pebble", "Mochi" }, new[] { "Wobble", "Doodle" }, new[] { "Waddles", "Juniper" } };
        List<List<Penguin>> GiftGroups(List<Penguin> a, List<Penguin> b)
        {
            var all = new List<Penguin>(a); all.AddRange(b);
            Func<string, Penguin> find = nm => all.Find(q => q.Name == nm);
            var used = new HashSet<Penguin>();
            Func<string, string, List<Penguin>> pair = delegate (string x, string y)
            {
                var p = find(x); var q = find(y);
                if (p == null || q == null) return null;
                used.Add(p); used.Add(q);
                return new List<Penguin> { p, q };
            };
            var gs = new List<List<Penguin>>();
            var first = pair("Ziggy", "Bubbles");
            var last = pair("Pip", "Pearl");
            var mid = new List<List<Penguin>>();
            foreach (var gp in GiftPairs) { var pr = pair(gp[0], gp[1]); if (pr != null) mid.Add(pr); }
            // the ones left over: one from each side where we can, else whoever's left
            var x2 = a.FindAll(q => !used.Contains(q)); var y2 = b.FindAll(q => !used.Contains(q));
            Shuffle(x2, rnd); Shuffle(y2, rnd);
            int n = Math.Min(x2.Count, y2.Count);
            for (int i = 0; i < n; i++) mid.Add(new List<Penguin> { x2[i], y2[i] });
            var left = new List<Penguin>(); left.AddRange(x2.GetRange(n, x2.Count - n)); left.AddRange(y2.GetRange(n, y2.Count - n));
            while (left.Count >= 2) { int take = left.Count == 3 ? 3 : 2; mid.Add(left.GetRange(0, take)); left.RemoveRange(0, take); }
            Shuffle(mid, rnd);
            if (first != null) gs.Add(first);
            gs.AddRange(mid);
            if (last != null) gs.Add(last);
            if (left.Count == 1 && gs.Count > 0) gs[gs.Count / 2].Add(left[0]);                  // an odd one out makes a three
            lastGifts = GiftKey(gs);
            return gs;
        }

        static string GiftKey(List<List<Penguin>> gs)
        {
            var keys = new List<string>();
            foreach (var gr in gs) { var ns = gr.ConvertAll(q => q.Name); ns.Sort(); keys.Add(string.Join(",", ns.ToArray())); }
            keys.Sort();
            return string.Join(";", keys.ToArray());
        }

        Thing GiftThing(Gig g, FlipState f, Penguin owner, int frame)
        {
            Thing th = null;
            th = NewThing(aGift, PropArt.GiftW, PropArt.GiftH, delegate { int k; return th != null && f.GiftF.TryGetValue(th, out k) ? k : 0; },
                          delegate { return gigs.Contains(g) && f.GiftF.ContainsKey(th) && (th.Owner == null || In(g, th.Owner)); }, true);
            th.Owner = owner; th.Dx = 16; th.Dy = 16;
            f.GiftF[th] = frame;
            return th;
        }

        bool FlipGifts(Gig g, FlipState f, int s)
        {
            float c = g.Center;
            if (s == 0)
            {
                f.Groups = GiftGroups(g.Crew.FindAll(q => !IsFrost(q)), g.Crew.FindAll(IsFrost));
                int n = 0; foreach (var gr in f.Groups) n += gr.Count;
                if (n == 0) return true;
                f.Pile = Math.Min(12, n);
                f.PileT = Place(aPresents, PropArt.PresentsW, PropArt.PresentsH, c, g.Floor + 3, delegate { return Math.Max(0, Math.Min(12, f.Pile)); }, delegate { return gigs.Contains(g) && f.Pile > 0; });
                Flakes(c, g.Floor - 10, 8);
                var q0 = Spare(g); if (q0 != null) Say(q0, BubbleArt.Bang, 50);
                foreach (var q in g.Crew) Feel(q, Art.Bright, 200);
                f.Wave = 0; f.WaveAt = 20;
            }
            const int Per = 1;                                                                  // pair by pair
            int first = f.Wave * Per;
            if (first >= f.Groups.Count) return s - f.WaveAt > 150;
            int u = s - f.WaveAt;
            if (u < 0) return false;
            bool done = true;
            for (int j = 0; j < Per && first + j < f.Groups.Count; j++)
            {
                float spot = c;                                                                     // right under the tree
                if (!GiftGroup(g, f, f.Groups[first + j], spot, u)) done = false;
            }
            if (done) { f.Wave++; f.WaveAt = s + 1; }
            return false;
        }

        bool GiftGroup(Gig g, FlipState f, List<Penguin> gr, float spot, int u)
        {
            float c = g.Center;
            int n = gr.Count, at;
            bool has = f.GroupAt.TryGetValue(gr, out at);
            if (has && at == -999) return true;
            if (gr.Exists(q => !In(g, q)))
            {   // somebody's been called away: the rest go back to their places
                f.GroupAt[gr] = -999;
                foreach (var q in gr) if (In(g, q)) GoSeat(g, q);
                return true;
            }
            if (u == 0)
                foreach (var q in gr) { float x = c + rnd.Next(-44, 45); Go(g, q, x, x < c ? 1 : -1, 1.9f); }
            if (!has)
            {   // to the tree, pick up a present, off to meet
                for (int i = 0; i < n; i++)
                {
                    var q = gr[i];
                    if (f.Picked.Contains(q)) continue;
                    int ca;
                    if (!f.CrouchAt.TryGetValue(q, out ca))
                    {
                        if (u > 0 && (There(q) || u > 260)) { f.CrouchAt[q] = u; SetPose(q, 8); }
                        continue;
                    }
                    if (u - ca == 22)
                    {
                        f.Picked.Add(q);
                        f.Gifts[q] = GiftThing(g, f, q, rnd.Next(PropArt.GiftItems));
                        f.Pile = Math.Max(0, f.Pile - 1);
                        float x = n == 2 ? spot + (i == 0 ? -30 : 30) : spot + (i - 1) * 50;                // room to see what they got
                        Go(g, q, x, i == 0 ? 1 : -1, 1.9f, 52);
                    }
                }
                if (gr.TrueForAll(q => f.Picked.Contains(q)) && (gr.TrueForAll(There) || u > 400)) { f.GroupAt[gr] = u; at = u; }
                else return false;
            }
            int v = u - at;
            if (v == 0) { foreach (var q in gr) SetPose(q, 52); Say(gr[0], BubbleArt.Heart, 35); }
            if (v == 24)
            {   // swap
                var given = new Thing[n];
                for (int i = 0; i < n; i++) given[i] = f.Gifts[gr[i]];
                for (int i = 0; i < n; i++) { var to = gr[(i + 1) % n]; given[i].Owner = to; f.Gifts[to] = given[i]; }
            }
            if (v == 32) foreach (var q in gr) SetPose(q, 61);                                // rip
            if (v == 80)
                foreach (var q in gr)
                {   // ooh!
                    var th = f.Gifts[q];
                    f.GiftF[th] = PropArt.GiftItems + Math.Max(0, Array.IndexOf(GigHosts, q.Name));
                    th.Dx = 0; th.Dy = q.Me.Small ? 33 : 41;
                    SetPose(q, 63); Say(q, BubbleArt.Hearts, 50); Feel(q, Art.Bright, 300);
                    Flakes(q.X, g.Floor - 40, 2);
                }
            if (v == 130)
                foreach (var q in gr)
                {   // and each in their own way
                    var th = f.Gifts[q];
                    switch (q.Name)
                    {
                        case "Mochi": SetPose(q, 34); f.GiftF.Remove(th); Say(q, BubbleArt.Fish, 40); break;          // gone in one
                        case "Pebble": SetPose(q, 36); th.Dx = 8; th.Dy = 22; Say(q, BubbleArt.Zzz, 50); break;        // tries it out
                        case "Puddle": SetPose(q, 20); f.GiftF.Remove(th); q.GogglesUntil = ticks + 240; Say(q, BubbleArt.Star, 40); break;   // straight on
                        case "Bolt": SetPose(q, 64); Say(q, BubbleArt.Star, 40); break;
                        case "Ziggy": SetPose(q, 12); Say(q, BubbleArt.Note, 40); break;
                        case "Pip": SetPose(q, 1); q.HopV = -3.6f; break;
                        case "Bubbles": SetPose(q, 17); th.Dx = 10; th.Dy = 16; Feel(q, Art.Smug, 200); break;
                        case "Juniper": SetPose(q, 31); th.Dx = 14; th.Dy = 10; Feel(q, Art.Soft, 200); break;
                        case "Doodle": SetPose(q, 32); th.Dx = 8; th.Dy = 14; Feel(q, Art.Smug, 200); break;
                        case "Wobble": SetPose(q, 12); Say(q, BubbleArt.Star, 40); break;
                        case "Waddles": SetPose(q, 5); th.Dx = 12; th.Dy = 16; Note(q); Note(q); break;
                        case "Pearl": SetPose(q, 23); break;
                    }
                }
            if (v == 200)
            {   // thank you
                foreach (var q in gr)
                {
                    Thing th;
                    bool holding = f.Gifts.TryGetValue(q, out th) && f.GiftF.ContainsKey(th);
                    SetPose(q, holding ? 62 : 0);
                    if (holding) { th.Dx = 9; th.Dy = 13; }
                    var from = gr[(gr.IndexOf(q) + n - 1) % n];
                    q.FaceDir = from.X > q.X ? 1 : -1;
                }
                var mo = gr.Find(q => q.Name == "Mochi");
                if (mo != null) { Feel(mo, Art.Blush, 300); Say(mo, BubbleArt.Heart, 40); }
                if (gr.Exists(IsFrost) && gr.Exists(q => !IsFrost(q))) { SpawnHeart(spot, g.Floor - 50); Nudge(-2); }
                if (gr.Exists(q => q.Name == "Ziggy") && gr.Exists(q => q.Name == "Bubbles"))
                {   // even these two
                    foreach (var q in gr) if (q.Name == "Ziggy" || q.Name == "Bubbles") { Feel(q, Art.Blush, 300); Say(q, BubbleArt.Heart, 45); }
                    Nudge(-4);
                }
                if (gr.Exists(q => q.Name == "Pip") && gr.Exists(q => q.Name == "Pearl"))
                {
                    SpawnHeart(spot, g.Floor - 40);
                    foreach (var q in gr) if (q.Name == "Pip" || q.Name == "Pearl") Say(q, BubbleArt.Hearts, 60);
                }
            }
            if (v == 250)
                foreach (var q in gr)
                {   // back to their places, present and all
                    float sx; if (g.Seat.TryGetValue(q, out sx)) Go(g, q, sx, sx < c ? 1 : -1, 1.9f);
                    Thing th;
                    if (f.Gifts.TryGetValue(q, out th) && f.GiftF.ContainsKey(th)) { th.Dx = 16; th.Dy = 16; SetPose(q, 52); }
                }
            return v >= 262;
        }

        // ---- carols in the snow, Doodle's sketch of the night, a photo, and a nap round the tree
        bool FlipFinale(Gig g, FlipState f, int s)
        {
            float c = g.Center;
            if (s == 0)
            {   // in close round the tree, presents put down beside them
                var fam = g.Crew.FindAll(q => !IsFrost(q)); var fro = g.Crew.FindAll(IsFrost);
                var all = new List<Penguin>(fam); all.AddRange(fro);
                for (int i = 0; i < all.Count; i++)
                {
                    var q = all[i];
                    float x;
                    if (fro.Count == 0) x = c + (i % 2 == 0 ? -1 : 1) * (64 + 25 * (i / 2));
                    else { bool fr = IsFrost(q); x = c + (fr ? 1 : -1) * (64 + 25 * (fr ? fro.IndexOf(q) : fam.IndexOf(q))); }
                    x = GigX(g, x);
                    g.Seat[q] = x;
                    Go(g, q, x, x < c ? 1 : -1, 1f);
                    Thing th;
                    if (f.Gifts.TryGetValue(q, out th) && f.GiftF.ContainsKey(th))
                    { th.Owner = null; th.X = x - (x < c ? 1 : -1) * 13; th.Floor = g.Floor + 2; th.Left = false; }
                }
            }
            if (s >= 50 && s % (s < 900 ? 5 : 9) == 0)                                          // snow
                SpawnFloaty(2, c + (float)(rnd.NextDouble() * 2 - 1) * 290, g.Floor - 200 - rnd.Next(70),
                            (float)(rnd.NextDouble() - 0.5) * 0.4f, 0.55f + (float)rnd.NextDouble() * 0.35f, 0, 330, 60);
            var wd = Who(g, "Waddles"); var pip = Who(g, "Pip"); var d = Who(g, "Doodle");
            if (s == 120) { foreach (var q in g.Crew) SetPose(q, 59); if (wd != null) Say(wd, BubbleArt.Note, 50); }
            if (s > 120 && s < 500 && g.Crew.Count > 0)
            {
                if (s % 13 == 0) Note(g.Crew[rnd.Next(g.Crew.Count)]);
                if (s % 70 == 30) Say(g.Crew[rnd.Next(g.Crew.Count)], BubbleArt.Note, 40);
            }
            if (s == 300 && pip != null)
            {   // LA LA LAAA
                pip.HopV = -3.6f; Say(pip, BubbleArt.Note, 60);
                for (int k = 0; k < 4; k++) Note(pip);
                var z = Who(g, "Ziggy"); if (z != null) Feel(z, Art.Grin, 120);
            }
            if (s == 500) foreach (var q in g.Crew) SetPose(q, 0);
            if (d != null)
            {   // Doodle's sketch of tonight
                int ds = SideOf(g, d);
                if (s == 505) Go(g, d, c, ds, 2.2f);                                            // right under the tree
                if (s == 600)
                {
                    SetPose(d, 73); d.TargetX = d.X = GigX(g, c);
                    Hold(d, aPage, PropArt.PageW, PropArt.PageH, 0, 50, delegate { return 11; }, delegate { return gigs.Contains(g) && d.Pose == 73; });
                    Say(d, BubbleArt.Star, 50);
                    sketchbook.Remove(11); sketchbook.Insert(0, 11);
                    if (sketchbook.Count > 6) sketchbook.RemoveAt(6);
                }
                if (s == 640) foreach (var q in g.Crew) if (q != d) { Feel(q, Art.Happy, 200); if (rnd.Next(2) == 0) Say(q, rnd.Next(2) == 0 ? BubbleArt.Heart : BubbleArt.Hearts, 45); }
                if (s == 720) GoSeat(g, d);
            }
            if (s == 780) foreach (var q in g.Crew) SetPose(q, 37);                             // say cheese
            if (s == 830) FlipFlash(g, f);
            if (s == 870) foreach (var q in g.Crew) SetPose(q, 0);
            for (int i = 0; i < g.Crew.Count; i++)
            {
                var q = g.Crew[i];
                if (s == 900 + i * 14) SetPose(q, 2);
                if (s == 1020 + i * 14) { SetPose(q, 4); if (rnd.Next(3) == 0) Say(q, BubbleArt.Zzz, 60); }
            }
            if (s > 1100 && s % 90 == 0 && g.Crew.Count > 0) Say(g.Crew[rnd.Next(g.Crew.Count)], BubbleArt.Zzz, 60);
            return s >= 1380;
        }

        void FlipFlash(Gig g, FlipState f)
        {
            CloseFlash(f);
            if (g.Crew.Count == 0) return;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var q in g.Crew) { lo = Math.Min(lo, q.X); hi = Math.Max(hi, q.X); }
            int w = (int)(hi - lo) + 160, h = 170;
            using (var b = new Bitmap(Zoom.Px(w), Zoom.Px(h), PixelFormat.Format32bppPArgb))
            {
                using (var gr = Graphics.FromImage(b)) gr.Clear(Color.White);
                f.FlashBmp = Art.ToHBitmap(b);
            }
            f.Flash = new SpriteWindow(w, h, true);
            f.Flash.Show();
            f.FX = (int)lo - 80; f.FY = g.Floor - h + 10; f.FlashT = 18;
            var snap = Who(g, "Doodle") ?? Who(g, "Wobble");
            if (snap != null) Say(snap, BubbleArt.Star, 50);
        }

        void FlashStep(FlipState f)
        {
            if (f.Flash == null) return;
            if (--f.FlashT <= 0) { CloseFlash(f); return; }
            f.Flash.Draw(screenDC, memDC, f.FlashBmp, f.FX, f.FY, (byte)(230 * f.FlashT / 18));
        }

        void CloseFlash(FlipState f)
        {
            if (f.Flash != null) { f.Flash.Close(); f.Flash = null; }
            if (f.FlashBmp != IntPtr.Zero) { Native.DeleteObject(f.FlashBmp); f.FlashBmp = IntPtr.Zero; }
        }

        // ---- Pebble's storytime: everyone nods off one by one... and the storyteller last of all
        static readonly int[] StoryBits = { BubbleArt.Star, BubbleArt.Fish, BubbleArt.Bang, BubbleArt.Cloud, BubbleArt.Heart, BubbleArt.Question, BubbleArt.Grr };

        void Storytime(Gig g)
        {
            int t = g.T, m = g.Order.Count;
            int gap = Math.Max(70, Math.Min(160, 800 / Math.Max(1, m)));
            int allAsleep = 260 + gap * m + 60;
            g.Order.RemoveAll(q => !g.Crew.Contains(q));
            var host = g.Host;
            if (t == 1)
            {
                foreach (var q in g.Crew) SetPose(q, q == host ? 5 : 2);
                Say(host, BubbleArt.Pillow, 50);                         // "once upon a time..."
                var bk = Hold(host, aBook, PropArt.BookW, PropArt.BookH, 9, 15, delegate { return host.Pose == 4 ? 1 : 0; }, delegate { return gigs.Contains(g) && host.Job == g; });
                bk.DxF = new float[] { 9, 13 }; bk.DyF = new float[] { 15, 4 };   // ...shut, on the ground, once he's asleep
            }
            if (t < allAsleep + 80)
            {
                if (t % 75 == 40) Say(host, StoryBits[(t / 75) % StoryBits.Length], 50);
                if (t % 150 == 100) host.FaceDir = -host.FaceDir;          // looks round at everyone
                if (t % 90 == 60)
                {
                    var q = Someone(g, false);
                    if (q != null && q.Pose == 2) Say(q, rnd.Next(3) == 0 ? BubbleArt.Bang : BubbleArt.Heart, 40);   // ooh!
                }
            }
            for (int i = 0; i < g.Order.Count; i++)
            {
                var q = g.Order[i];
                if (t == 260 + gap * i) SetPose(q, 3);
                if (t == 260 + gap * i + 60) { SetPose(q, 4); Say(q, BubbleArt.Zzz, 60); }
            }
            if (t == allAsleep + 80) { SetPose(host, 15); Say(host, BubbleArt.Cloud, 50); }        // *yaaawn*
            if (t == allAsleep + 170) SetPose(host, 3);
            if (t == allAsleep + 230) { SetPose(host, 4); Say(host, BubbleArt.Zzz, 70); }
            if (t > allAsleep + 230 && t % 80 == 0) { var q = Someone(g, true); if (q != null) Say(q, BubbleArt.Zzz, 50); }
            if (t == allAsleep + 560)
            {   // Pip's awake first: hey, how does it end?
                var pip = g.Crew.Find(q => q.Me.Small) ?? Someone(g, false);
                if (pip != null) { SetPose(pip, 2); Say(pip, BubbleArt.Question, 60); }
            }
            if (t == allAsleep + 640) foreach (var q in g.Crew) { SetPose(q, 1); if (rnd.Next(2) == 0) Say(q, BubbleArt.Bang, 40); }
            if (t == allAsleep + 680) Say(host, BubbleArt.Heart, 50);
            if (t >= allAsleep + 740) EndGig(g);
        }

        // ---- Waddles' sing-along: swaying together, notes floating up; Pip sings it loud (and off-key)
        void SingAlong(Gig g)
        {
            int t = g.T;
            var host = g.Host;
            var pip = g.Crew.Find(q => q.Me.Small && q != host);
            if (t == 1)
            {
                foreach (var q in g.Crew) SetPose(q, q == host ? 5 : 6);
                Place(aStand, PropArt.StandW, PropArt.StandH, host.X + 16, g.Floor, null, delegate { return gigs.Contains(g); });
            }
            if (t < 880)
            {
                if (t % 16 == 0) Note(Someone(g, true));
                if (t % 55 == 20) Say(Someone(g, true), BubbleArt.Note, 45);
            }
            if (pip != null)
            {
                if (t == 380)
                {   // LA LA LAAA
                    SetPose(pip, 1); pip.HopV = -3.6f; Say(pip, BubbleArt.Note, 60);
                    for (int k = 0; k < 4; k++) Note(pip);
                }
                if (t == 395)
                    foreach (var q in g.Crew)
                        if (q != pip && q != host) { SetPose(q, 1); q.FaceDir = pip.X >= q.X ? 1 : -1; if (rnd.Next(2) == 0) Say(q, BubbleArt.Question, 45); }
                if (t == 470) { Say(host, BubbleArt.Heart, 50); SetPose(pip, 6); }                // that's lovely, dear
                if (t == 500)
                    foreach (var q in g.Crew)
                        if (q != host) { SetPose(q, 6); q.FaceDir = q.TargetX <= g.Center ? 1 : -1; }
            }
            if (t == 880)
                foreach (var q in g.Crew) { SetPose(q, 1); q.HopV = -3.2f; Say(q, BubbleArt.Heart, 45); }   // big finish
            if (t == 900) for (int k = 0; k < 3; k++) Note(host);
            if (t >= 960) EndGig(g);
        }

        // ---- Wobble's snow fort: the others bring the snow, he packs it in... and it comes down on him
        void FortBuilding(Gig g)
        {
            int t = g.T;
            var host = g.Host;
            if (t == 1)
            {
                g.Fort = new SpriteWindow(SnowArt.FortW, SnowArt.FortH, true);
                g.Fort.Show();
                g.FortStage = 0;
                SetPose(host, 7);
                Say(host, BubbleArt.Wrench, 50);
                foreach (var q in g.Crew) if (q != host) { SetPose(q, 7); q.Timer = 40 + rnd.Next(60); }
                Place(aTools, PropArt.ToolW, PropArt.ToolH, host.X - 20, g.Floor, null, delegate { return gigs.Contains(g); });
            }
            if (t < 1000)
            {
                g.FortStage = Math.Min(3, t / 250);
                if (t % 30 == 0 && host.Pose == 7) Flakes(g.Center - 18, g.Floor - 20, 1);
                foreach (var q in g.Crew)
                {
                    if (q == host) continue;
                    switch (q.GigStep)
                    {
                        case 0:   // patting snow onto the wall
                            if (--q.Timer <= 0) { q.GigStep = 1; SetPose(q, 0); q.TargetX = q.GigB; q.GigV = 1.0f; }
                            break;
                        case 1:   // off to the snow pile
                            if (Math.Abs(q.TargetX - q.X) <= 1.5f) { q.GigStep = 2; SetPose(q, 8); q.Timer = 35 + rnd.Next(20); }
                            break;
                        case 2:   // scooping
                            if (--q.Timer <= 0) { q.GigStep = 3; SetPose(q, 0); q.TargetX = q.GigA; if (rnd.Next(3) == 0) Say(q, BubbleArt.Bang, 30); }
                            break;
                        default:  // back with it
                            if (Math.Abs(q.TargetX - q.X) <= 1.5f)
                            {
                                q.GigStep = 0; SetPose(q, 7); q.FaceDir = q.X < g.Center ? 1 : -1; q.Timer = 40 + rnd.Next(40);
                                Flakes(q.X + q.FaceDir * 10, g.Floor - 12, 2);
                            }
                            break;
                    }
                }
            }
            if (t == 1000)
            {   // done! everyone back to admire it
                foreach (var q in g.Crew) if (q != host) { q.GigStep = 9; q.TargetX = q.GigA; q.FaceDir = q.GigA < g.Center ? 1 : -1; SetPose(q, 14); }
                SetPose(host, 1); host.HopV = -3.6f; Say(host, BubbleArt.Star, 60);
            }
            if (t == 1040) foreach (var q in g.Crew) if (q != host && rnd.Next(2) == 0) Say(q, BubbleArt.Star, 45);
            if (t == 1130) { SetPose(host, 7); Say(host, BubbleArt.Wrench, 40); }                   // just one last touch...
            if (t == 1190)
            {   // CRUMBLE
                g.FortStage = 4;
                Flakes(g.Center, g.Floor - 30, 10);
                Flakes(host.X, host.Y - 30, 4);
                SetPose(host, 13); Say(host, BubbleArt.Bang, 60); host.HatAskew = true;
                foreach (var q in g.Crew) if (q != host) { SetPose(q, 1); q.HopV = -3f; Say(q, BubbleArt.Bang, 40); }
            }
            if (t == 1270) foreach (var q in g.Crew) if (q != host) { SetPose(q, 14); if (rnd.Next(2) == 0) Say(q, BubbleArt.Heart, 45); }   // still, it was a great fort
            if (t == 1330) { SetPose(host, 16); Say(host, BubbleArt.Grr, 40); }
            if (t == 1400) { SetPose(host, 1); Say(host, BubbleArt.Heart, 50); }
            if (g.Fort != null && (g.FortStage != g.FortShown || t % 30 == 0))
            {
                g.FortShown = g.FortStage;
                g.Fort.Draw(screenDC, memDC, fortHbm[g.FortStage], (int)g.Center - SnowArt.FortW / 2, g.Floor - SnowArt.FortH + 2);
            }
            if (t >= 1480) EndGig(g);
        }

        // ---- Puddle's slide train: all aboard, one long belly-slide... Wobble at the back doesn't quite stop
        void SlideTrain(Gig g)
        {
            int t = g.T, d = g.Dir;
            var host = g.Host;
            var wob = g.Crew.Find(q => q.Name == "Wobble" && q != host);
            switch (g.Step)
            {
                case 0:
                    if (t == 1)
                    {
                        SetPose(host, 17); Say(host, BubbleArt.Bang, 50);                                  // all aboard!
                        g.EaselX = host.X + d * 30;                                                        // (the ramp)
                        Place(aRamp, PropArt.RampW, PropArt.RampH, g.EaselX, g.Floor, null, delegate { return gigs.Contains(g); }, false, d < 0);
                    }
                    if (t == 30) foreach (var q in g.Crew) if (q != host) { SetPose(q, 1); q.HopV = -2.6f; }
                    if (t == 70) { foreach (var q in g.Crew) g.Seat[q] = q.X; Go(g, d, 3.2f, 9); PastRamp(g, d); g.Step = 1; }   // (remember the start line)
                    break;
                case 1:
                    if (t % 12 == 0) Flakes(host.X - d * 8, host.Y - 4, 1);
                    if (AllThere(g) && AllLanded(g))
                    {
                        foreach (var q in g.Crew) { SetPose(q, 1); if (q != wob) q.HopV = -3f; }
                        Say(host, BubbleArt.Star, 50);
                        if (wob != null)
                        {   // ...and he keeps going, face first
                            SetPose(wob, 10);
                            Say(wob, BubbleArt.Bang, 45);
                        }
                        g.Step = 2; g.Mark = t;
                    }
                    break;
                case 2:
                    if (wob != null && t - g.Mark == 60) SetPose(wob, 13);
                    if (t - g.Mark == 70) foreach (var q in g.Crew) if (q != wob && rnd.Next(2) == 0) Say(q, rnd.Next(2) == 0 ? BubbleArt.Heart : BubbleArt.Bang, 40);
                    if (wob != null && t - g.Mark == 130) { SetPose(wob, 1); wob.HatAskew = false; Say(wob, BubbleArt.Heart, 40); }
                    if (t - g.Mark == 160) { Go(g, -d, 1.3f, 0); foreach (var q in g.Crew) { float x0; if (g.Seat.TryGetValue(q, out x0)) q.TargetX = x0; } g.Step = 3; }                              // walk back for another go
                    break;
                case 3:
                    if (AllThere(g)) { foreach (var q in g.Crew) q.FaceDir = d; Say(host, BubbleArt.Bang, 45); g.Step = 4; g.Mark = t; }
                    break;
                case 4:
                    if (t - g.Mark == 40) { Go(g, d, 3.4f, 9); PastRamp(g, d); g.Step = 5; }
                    break;
                case 5:
                    if (t % 12 == 0) Flakes(host.X - d * 8, host.Y - 4, 1);
                    if (AllThere(g) && AllLanded(g))
                    {
                        foreach (var q in g.Crew) { SetPose(q, 1); q.HopV = -3.2f; Say(q, BubbleArt.Heart, 45); }
                        Say(host, BubbleArt.Star, 60);
                        g.Step = 6; g.Mark = t;
                    }
                    break;
                default:
                    if (t - g.Mark >= 100) EndGig(g);
                    break;
            }
            if (g.Step == 1 || g.Step == 5)
                foreach (var q in g.Crew)
                    if (q.Pose == 9 && q.GigStep != g.Step && (q.X - g.EaselX) * d > -4 && (q.X - g.EaselX) * d < 14) { q.GigStep = g.Step; q.HopV = -6.5f; }   // up the ramp... and AWAY
            if (t > 2400) EndGig(g);          // stuck somewhere: that'll do
        }

        bool AllLanded(Gig g) { return g.Crew.TrueForAll(q => q.HopV == 0 && q.HopOff == -q.GigLift); }

        // The slide train keeps going until even the last one in the line has landed well past the ramp.
        void PastRamp(Gig g, int d)
        {
            float need = 0;
            foreach (var q in g.Crew) need = Math.Max(need, 180 - (q.TargetX - g.EaselX) * d);
            if (need <= 0) return;
            var wa = WorkAreaAt(g.Center);
            foreach (var q in g.Crew) need = Math.Min(need, d > 0 ? wa.Right - 30 - q.TargetX : q.TargetX - (wa.Left + 30));
            if (need > 0) foreach (var q in g.Crew) q.TargetX += d * need;
        }

        void Go(Gig g, int d, float v, int pose)
        {
            float shift = d * SlideRun;
            var wa = WorkAreaAt(g.Center);
            foreach (var q in g.Crew) shift = d > 0 ? Math.Min(shift, wa.Right - 30 - q.X) : Math.Max(shift, wa.Left + 30 - q.X);   // the whole train stops at the edge
            foreach (var q in g.Crew) { q.TargetX = q.X + shift; q.GigV = v; q.FaceDir = d; SetPose(q, pose); }
        }

        // ---- Ziggy's concert: guitar solo, the family dancing in front
        void Concert(Gig g)
        {
            int t = g.T;
            var host = g.Host;
            if (t == 1)
            {
                SetPose(host, 11); foreach (var q in g.Crew) if (q != host) SetPose(q, 12);
                host.GigLift = 7; host.HopV = -2.6f;                                                      // up on stage
                Place(aStage, PropArt.StageW, PropArt.StageH, host.X, g.Floor, delegate { return (ticks / 20) % 2; }, delegate { return gigs.Contains(g); });
                var amp = Place(aAmp, PropArt.AmpW, PropArt.AmpH, host.X - 26, g.Floor, delegate { int tt = g.T; return tt > 480 && tt < 600 ? (tt / 4) % 2 : tt % 14 < 3 ? 1 : 0; }, delegate { return gigs.Contains(g); });
                amp.Lift = 7;
            }
            if (t < 1000)
            {
                if (t % 14 == 0) Note(host);
                if (t % 45 == 30) { var q = Someone(g, false); if (q != null) Say(q, rnd.Next(3) == 0 ? BubbleArt.Star : BubbleArt.Heart, 40); }
                if (t % 160 == 80 && (t < 480 || t > 620)) host.FaceDir = -host.FaceDir;
            }
            if (t == 480) { host.HopV = -4.2f; Say(host, BubbleArt.Star, 60); foreach (var q in g.Crew) if (q != host) SetPose(q, 1); }   // the solo!
            if (t > 480 && t < 600)
            {
                if (t % 6 == 0) Note(host);
                foreach (var q in g.Crew) if (q != host && q.HopOff == 0 && q.HopV == 0 && (t + q.Name.Length * 7) % 24 == 0) q.HopV = -3.4f;
                if (host.HopOff == -host.GigLift && host.HopV == 0 && t % 40 == 0) host.HopV = -3.8f;
            }
            if (t == 600) foreach (var q in g.Crew) if (q != host) SetPose(q, 12);
            if (t == 1000)
            {
                SetPose(host, 1); host.HopV = -4f; Say(host, BubbleArt.Star, 60);
                foreach (var q in g.Crew) if (q != host) { SetPose(q, 14); Say(q, BubbleArt.Heart, 50); }
            }
            if (t == 1010) for (int k = 0; k < 4; k++) SpawnFloaty(rnd.Next(2), host.X + rnd.Next(-20, 21), host.Y - HeadOf(host) - 6, (float)(rnd.NextDouble() - 0.5), -1.2f, 0, 70, 40);
            if (t >= 1100) EndGig(g);
        }

        // ---- Pip's copycat: he does a move, everyone copies... mostly
        void Copycat(Gig g)
        {
            int t = g.T;
            var host = g.Host;
            const int Rounds = 7, Len = 150;
            int r = (t - 40) / Len, s = (t - 40) % Len;
            if (t == 1) Place(aBoard, PropArt.BoardW, PropArt.BoardH, host.X - g.Dir * 32, g.Floor, delegate { return g.Sub; }, delegate { return gigs.Contains(g); });
            if (t >= 40 && r < Rounds)
            {
                if (s == 0)
                {
                    int move = r == Rounds - 1 ? 3 : rnd.Next(9);       // the last one's always a spin
                    if (move == g.Last) move = (move + 1 + rnd.Next(8)) % 9;
                    if (r == Rounds - 1) move = 3;
                    g.Last = move; g.Odd = null;
                    SetPose(host, 20 + move); if (move == 6) host.HopV = -3.4f;
                    Say(host, BubbleArt.Bang, 40);
                }
                if (s == 40)
                {
                    var others = g.Crew.FindAll(q => q != host);
                    if (r % 2 == 1 && others.Count > 1 && r < Rounds - 1) g.Odd = others[rnd.Next(others.Count)];
                    foreach (var q in others)
                    {
                        int mv = q == g.Odd ? (g.Last + 1 + rnd.Next(8)) % 9 : g.Last;
                        SetPose(q, 20 + mv); if (mv == 6) q.HopV = -3.4f;
                    }
                    if (g.Odd != null) { Say(g.Odd, BubbleArt.Question, 45); g.Sub++; }          // a mark on the board
                }
                if (s == 80)
                {
                    if (g.Odd != null) { Say(host, BubbleArt.Grr, 40); }       // nooo, like THIS
                    else Say(host, BubbleArt.Heart, 35);
                }
                if (s == 100 && g.Odd != null) { SetPose(g.Odd, 20 + g.Last); Say(g.Odd, BubbleArt.Bang, 30); }
                if (s == 125 && r < Rounds - 1) foreach (var q in g.Crew) SetPose(q, 0);
                if (r == Rounds - 1 && s == 110)
                {   // all that spinning
                    var dizzy = g.Crew.Find(q => q.Name == "Wobble" && q != host) ?? Someone(g, false);
                    if (dizzy != null) { SetPose(dizzy, 13); Say(dizzy, BubbleArt.Question, 50); }
                    foreach (var q in g.Crew) if (q != dizzy) SetPose(q, 0);
                }
            }
            int end = 40 + Rounds * Len;
            if (t == end) { SetPose(host, 1); host.HopV = -3.6f; Say(host, BubbleArt.Heart, 50); foreach (var q in g.Crew) if (q != host) { SetPose(q, 14); } }
            if (t >= end + 90) EndGig(g);
        }

        Penguin Named(Gig g, string name) { return g.Crew.Find(q => q.Name == name && q != g.Host); }

        // ---- Captain Bubbles' drill practice
        void Drill(Gig g)
        {
            int t = g.T;
            var host = g.Host;
            var line = g.Crew.FindAll(q => q != host);
            if (t == 1)
            {
                SetPose(host, 35); foreach (var q in line) SetPose(q, 35); Say(host, BubbleArt.Bang, 50);
                Place(aPole, PropArt.PoleW, PropArt.PoleH, host.X - g.Dir * 30, g.Floor,
                      delegate { int tt = g.T, down = 60 + 5 * 130 + 10; return tt < down ? Math.Min(4, tt / 14) : Math.Max(0, 4 - (tt - down) / 14); },   // up it goes... and down at "dismissed"
                      delegate { return gigs.Contains(g); }, false, g.Dir < 0);
            }
            int c = (t - 60) / 130, s = (t - 60) % 130;
            if (t < 60 || c > 5) { if (t >= 60 + 6 * 130 + 40) EndGig(g); return; }
            if (s == 0) { Say(host, BubbleArt.Bang, 45); host.HopV = -2f; }                         // ATTEN-TION!
            switch (c)
            {
                case 0:   // salute
                    if (s == 20) { SetPose(host, 17); foreach (var q in line) SetPose(q, 25); }
                    if (s == 100) { SetPose(host, 35); foreach (var q in line) SetPose(q, 35); }
                    break;
                case 1:   // quick march (on the spot)
                    if (s == 20) { SetPose(host, 30); foreach (var q in line) SetPose(q, 30); }
                    if (s == 110) { SetPose(host, 35); foreach (var q in line) SetPose(q, 35); }
                    break;
                case 2:   // about... turn! (Pearl turns the wrong way)
                    if (s == 20)
                    {
                        g.Odd = Named(g, "Pearl") ?? (line.Count > 1 ? line[rnd.Next(line.Count)] : null);
                        foreach (var q in line) if (q != g.Odd) q.FaceDir = g.Dir;
                        if (g.Odd != null) { g.Odd.FaceDir = -g.Dir; g.Odd.HopV = -2.4f; Say(g.Odd, BubbleArt.Question, 45); }
                    }
                    if (s == 60 && g.Odd != null) Say(host, BubbleArt.Grr, 40);
                    if (s == 85 && g.Odd != null) { g.Odd.FaceDir = g.Dir; Say(g.Odd, BubbleArt.Bang, 30); }
                    break;
                case 3:   // and back
                    if (s == 20) foreach (var q in line) q.FaceDir = -g.Dir;
                    if (s == 70) { var b = Named(g, "Bolt"); if (b != null) Say(b, BubbleArt.Star, 40); }
                    break;
                case 4:   // Mochi's dozed off on her feet
                {
                    var m = Named(g, "Mochi") ?? (line.Count > 0 ? line[line.Count - 1] : null);
                    if (m == null) break;
                    if (s == 1) { SetPose(m, 36); Say(m, BubbleArt.Zzz, 60); }
                    if (s == 60) { host.HopV = -3.6f; Say(host, BubbleArt.Grr, 50); }
                    if (s == 75) { SetPose(m, 35); m.HopV = -3f; Say(m, BubbleArt.Bang, 40); }
                    break;
                }
                default:  // dismissed!
                    if (s == 10) SetPose(host, 17);
                    if (s == 40) foreach (var q in line) SetPose(q, 25);
                    if (s == 100)
                    {
                        Say(host, BubbleArt.Star, 50);
                        foreach (var q in line) { SetPose(q, 1); q.HopV = -3.2f; if (rnd.Next(2) == 0) Say(q, BubbleArt.Heart, 40); }
                    }
                    break;
            }
        }

        // ---- Juniper's knitting circle
        void Knitting(Gig g)
        {
            int t = g.T;
            var host = g.Host;
            var bolt = Named(g, "Bolt"); var bub = Named(g, "Bubbles"); var mochi = Named(g, "Mochi"); var doodle = Named(g, "Doodle");
            if (t == 1)
            {
                foreach (var q in g.Crew) SetPose(q, q == doodle ? 32 : q == mochi ? 33 : 31);   // Doodle sketches instead; Mochi brought snacks
                float bx = host.X + 18;
                Place(aBasket, PropArt.BasketW, PropArt.BasketH, bx, g.Floor, null, delegate { return gigs.Contains(g); });
                if (bolt != null)
                {   // a ball of yarn makes a break for it... straight to Bolt
                    float to = bolt.X + (bx > bolt.X ? 10 : -10);
                    var ball = Place(aYarn, PropArt.YarnW, PropArt.YarnH, bx, g.Floor, null, delegate { return gigs.Contains(g) && g.T < 440; }, false, false, 10);
                    Func<float> pos = delegate
                    {
                        int tt = g.T;
                        if (tt < 250) return bx;
                        if (tt < 280) return bx + (to - bx) * (tt - 250) / 30f;
                        if (tt < 400) return to;
                        return to + (bx - to) * Math.Min(1f, (tt - 400) / 40f);
                    };
                    ball.MoveX = pos;
                    ball.Frame = delegate { return ((int)(pos() / 2) % 8 + 8) % 8; };
                    ball.Alive = delegate { return gigs.Contains(g) && g.T >= 250 && g.T < 440; };
                }
            }
            if (t < 800 && t % 70 == 35) { var q = Someone(g, true); if (q != null && q.Pose == 31) Say(q, rnd.Next(3) == 0 ? BubbleArt.Note : BubbleArt.Heart, 40); }
            if (bolt != null)
            {   // too fast: all tangled up
                if (t == 280) { SetPose(bolt, 13); Say(bolt, BubbleArt.Question, 50); }
                if (t == 330) Say(host, BubbleArt.Heart, 45);
                if (t == 400) { SetPose(bolt, 31); Say(bolt, BubbleArt.Bang, 35); }
            }
            if (bub != null)
            {   // dropped a stitch: hmph
                if (t == 500) { SetPose(bub, 16); Say(bub, BubbleArt.Grr, 45); }
                if (t == 560) Say(host, BubbleArt.Heart, 45);
                if (t == 600) SetPose(bub, 31);
            }
            if (mochi != null && t == 640) { SetPose(mochi, 4); Say(mochi, BubbleArt.Zzz, 60); }
            if (doodle != null && t == 450) Say(doodle, BubbleArt.Star, 40);
            if (t == 820)
            {   // finished! a scarf
                SetPose(host, 1); host.HopV = -3.4f; Say(host, BubbleArt.Star, 60);
                foreach (var q in g.Crew) if (q != host && q != mochi) { SetPose(q, 14); if (rnd.Next(2) == 0) Say(q, BubbleArt.Heart, 45); }
            }
            if (t == 870 && mochi != null) { SetPose(mochi, 14); Say(mochi, BubbleArt.Bang, 30); }
            if (t >= 940) EndGig(g);
        }

        // ---- Bolt's workout: star jumps, squats, stretches, running on the spot
        void Workout(Gig g)
        {
            int t = g.T;
            var host = g.Host;
            var mochi = Named(g, "Mochi"); var jun = Named(g, "Juniper");
            const int Len = 170;
            int seg = (t - 30) / Len, s = (t - 30) % Len;
            if (t == 1) { SetPose(host, 37); Say(host, BubbleArt.Bang, 45); }
            if (t >= 30 && seg < 4)
            {
                if (s == 0)
                {
                    Say(host, BubbleArt.Bang, 40);
                    int pose = seg == 0 ? 41 : seg == 1 ? 38 : seg == 2 ? 24 : 42;
                    foreach (var q in g.Crew)
                        if (q.Pose != 33) SetPose(q, q == jun && pose == 42 ? 30 : pose);         // Juniper jogs gently
                    if (seg == 1)
                        foreach (var q in g.Crew)
                        {
                            var qq = q;
                            if (qq.Pose == 38) Hold(qq, aBell, PropArt.BellW, PropArt.BellH, 8, 11, null, delegate { return gigs.Contains(g) && qq.Job == g && qq.Pose == 38; });
                        }
                }
                if (seg == 0 && s % 24 == 0) foreach (var q in g.Crew) if (q.Pose == 41 && q.HopOff == 0) q.HopV = -3.2f;
                if (seg == 3 && s % 50 == 25) Flakes(Someone(g, true).X, g.Floor - 4, 1);
                if (mochi != null && seg == 1 && s == 70) { SetPose(mochi, 33); Say(mochi, BubbleArt.Fish, 50); }   // snack break
                if (mochi != null && seg == 1 && s == 100) Say(host, BubbleArt.Grr, 40);
                if (s == 120 && seg != 1) { var q = Someone(g, false); if (q != null && q.Pose != 33) Say(q, BubbleArt.Cloud, 40); }   // phew
            }
            int end = 30 + 4 * Len;
            if (t == end)
            {   // Bolt flexes; everyone else flops down
                SetPose(host, 37); Say(host, BubbleArt.Star, 60); host.HopV = -3f;
                Hold(host, aBell, PropArt.BellW, PropArt.BellH, 8, 24, null, delegate { return gigs.Contains(g) && host.Job == g; });   // and the dumbbell, held up high
                foreach (var q in g.Crew) if (q != host && q.Pose != 33) { SetPose(q, 2); Say(q, BubbleArt.Cloud, 50); }
            }
            if (t == end + 60 && mochi != null) Say(mochi, BubbleArt.Heart, 40);
            if (t >= end + 120) EndGig(g);
        }

        // ---- Doodle's portrait sitting: everyone holds a pose while it comes together on the easel
        void Portrait(Gig g)
        {
            int t = g.T;
            var host = g.Host;
            var sitters = g.Crew.FindAll(q => q != host);
            var pearl = Named(g, "Pearl"); var bolt = Named(g, "Bolt"); var mochi = Named(g, "Mochi"); var bub = Named(g, "Bubbles");
            if (t == 1)
            {
                var hats = new Color[sitters.Count]; var small = new bool[sitters.Count];
                var ordered = new List<Penguin>(sitters);
                ordered.Sort((a, b) => a.X.CompareTo(b.X));
                for (int i = 0; i < ordered.Count; i++)
                {
                    small[i] = ordered[i].Me.Small;
                    switch (ordered[i].Name)
                    {
                        case "Bubbles": hats[i] = Color.FromArgb(40, 60, 130); break;
                        case "Juniper": hats[i] = Color.FromArgb(150, 90, 175); break;
                        case "Bolt": hats[i] = Color.FromArgb(225, 50, 50); break;
                        case "Mochi": hats[i] = Color.FromArgb(250, 140, 180); break;
                        case "Pearl": hats[i] = Color.FromArgb(245, 150, 180); break;   // her pink bonnet
                        default: hats[i] = Color.Transparent; break;
                    }
                }
                g.Pics = new IntPtr[4];
                for (int i = 0; i < 4; i++) using (var b = SnowArt.RenderEasel(i, hats, small)) g.Pics[i] = Art.ToHBitmap(b);
                g.Easel = new SpriteWindow(SnowArt.EaselW, SnowArt.EaselH, true);
                g.Easel.Show();
                g.Pic = 0;
                SetPose(host, 32);
                foreach (var q in sitters) SetPose(q, q == bub ? 35 : q == bolt ? 37 : q == mochi ? 34 : 1);
                Say(host, BubbleArt.Bang, 40);                                         // hold still!
                if (pearl != null)
                {   // up on a stool, so she's in the picture
                    Place(aStool, PropArt.StoolW, PropArt.StoolH, pearl.X, g.Floor, null, delegate { return gigs.Contains(g); });
                    pearl.GigLift = 8; pearl.HopV = -2.6f;
                }
            }
            if (t < 880) g.Pic = Math.Min(2, t / 290 + 1);
            if (t < 880 && t % 120 == 60) Say(host, BubbleArt.Star, 35);
            if (pearl != null)
            {   // can't keep still
                if (t == 300) { pearl.HopV = -3.4f; Say(pearl, BubbleArt.Heart, 40); }
                if (t == 330) { pearl.HopV = -3.4f; }
                if (t == 350) Say(host, BubbleArt.Grr, 45);
                if (t == 380) Say(pearl, BubbleArt.Bang, 30);
            }
            if (bolt != null)
            {
                if (t == 520) { SetPose(bolt, 24); Say(bolt, BubbleArt.Star, 40); }   // a better angle
                if (t == 550) Say(host, BubbleArt.Grr, 45);
                if (t == 590) SetPose(bolt, 37);
            }
            if (mochi != null && t == 700) { SetPose(mochi, 36); Say(mochi, BubbleArt.Zzz, 60); }
            if (t == 880)
            {   // done: come and see
                g.Pic = 3;
                SetPose(host, 1); host.HopV = -3f; Say(host, BubbleArt.Star, 60);
                for (int i = 0; i < sitters.Count; i++)
                {
                    var q = sitters[i];
                    SetPose(q, 0); q.GigV = 1.1f; q.GigLift = 0;
                    q.TargetX = GigX(g, g.EaselX + g.Dir * (32 + 26 * i)); q.FaceDir = -g.Dir;
                }
            }
            if (t == 1000) foreach (var q in sitters) { SetPose(q, 14); if (rnd.Next(2) == 0) Say(q, q == bub ? BubbleArt.Star : BubbleArt.Heart, 45); }
            if (t == 1040) { SetPose(host, 28); Say(host, BubbleArt.Grr, 40); }       // hmph, it's alright
            if (t == 1110) { SetPose(host, 1); Say(host, BubbleArt.Heart, 45); }
            if (g.Easel != null && g.Pic >= 0 && (g.Pic != g.PicShown || t % 30 == 0))
            {
                g.PicShown = g.Pic;
                g.Easel.Draw(screenDC, memDC, g.Pics[g.Pic], (int)g.EaselX - SnowArt.EaselW / 2, g.Floor - SnowArt.EaselH + 2);
            }
            if (t >= 1180) EndGig(g);
        }

        // ---- Mochi's taste test: one at a time to the pot; everyone has an opinion; she finishes it off
        void TasteTest(Gig g)
        {
            int t = g.T;
            var host = g.Host;
            g.Order.RemoveAll(q => !g.Crew.Contains(q));
            if (t == 1)
            {
                Place(aTable3, PropArt.Table3W, PropArt.Table3H, g.PotX + g.Dir * 4, g.Floor,
                      delegate { return g.Step >= g.Order.Count ? 3 : g.Step * 3 / Math.Max(1, g.Order.Count); }, delegate { return gigs.Contains(g); });
                SetPose(host, 7);
                foreach (var q in g.Order) SetPose(q, 1);
                g.Step = 0; g.Sub = 0; g.Mark = 60;
            }
            if (g.Pot != null && (t == 2 || t % 30 == 0))
                g.Pot.Draw(screenDC, memDC, bucketHbm, (int)g.PotX - SnowArt.BucketW / 2, g.Floor - SnowArt.BucketH + 2);
            if (t % 40 == 0 && g.Step < g.Order.Count) SpawnFloaty(3, g.PotX + g.Dir * 4 + rnd.Next(-12, 13), g.Floor - 14, 0, -0.4f, 0, 50, 40);   // steam
            if (g.Step < g.Order.Count)
            {
                var q = g.Order[g.Step];
                int s = t - g.Mark;
                switch (g.Sub)
                {
                    case 0:   // up you come
                        if (s >= 0) { q.TargetX = GigX(g, g.PotX + g.Dir * 32); q.GigV = 1.1f; q.FaceDir = -g.Dir; SetPose(q, 0); Say(host, BubbleArt.Fish, 40); g.Sub = 1; }
                        break;
                    case 1:
                        if (Math.Abs(q.TargetX - q.X) <= 1.5f) { SetPose(q, 34); g.Sub = 2; g.Mark = t; }
                        break;
                    case 2:   // ...and the verdict
                        if (s == 70)
                        {
                            switch (q.Name)
                            {
                                case "Bubbles": SetPose(q, 25); Say(q, BubbleArt.Star, 50); break;                  // acceptable!
                                case "Bolt": SetPose(q, 1); q.HopV = -4.2f; Say(q, BubbleArt.Bang, 50); Flakes(q.X, q.Y - 30, 2); break;   // HOT
                                case "Doodle": SetPose(q, 28); Say(q, BubbleArt.Question, 50); break;               // needs salt
                                case "Pearl": SetPose(q, 1); q.HopV = -3f; Say(q, BubbleArt.Hearts, 50); break;
                                default: SetPose(q, 1); Say(q, BubbleArt.Heart, 50); break;
                            }
                            SetPose(host, 1); Say(host, q.Name == "Doodle" ? BubbleArt.Grr : BubbleArt.Heart, 40);
                        }
                        if (s == 90 && q.Name == "Bolt") SetPose(q, 40);
                        if (s == 130) { q.TargetX = q.GigA; SetPose(q, 0); g.Sub = 3; }
                        break;
                    default:
                        if (Math.Abs(q.TargetX - q.X) <= 1.5f) { SetPose(q, 1); q.FaceDir = -g.Dir; SetPose(host, 7); g.Step++; g.Sub = 0; g.Mark = t + 20; }
                        break;
                }
                return;
            }
            // nobody left: more for Mochi
            if (g.Sub == 0) { g.Sub = 1; g.Mark = t; SetPose(host, 34); Say(host, BubbleArt.Hearts, 50); }
            int e = t - g.Mark;
            if (e == 140) { SetPose(host, 36); Say(host, BubbleArt.Zzz, 60); foreach (var q in g.Order) SetPose(q, 14); }
            if (e == 200) foreach (var q in g.Order) if (rnd.Next(2) == 0) Say(q, BubbleArt.Heart, 40);
            if (e >= 300 || t > 3000) EndGig(g);
        }

        // ---- Pearl's hide and seek: she counts, everyone scatters across their side, she finds them one by one
        void HideAndSeek(Gig g)
        {
            int t = g.T;
            var host = g.Host;
            var mochi = Named(g, "Mochi");
            if (t == 1)
            {
                SetPose(host, 39); Say(host, BubbleArt.Bang, 40);
                float lo, hi; Span(out lo, out hi);
                float third = (hi - lo) / 3;
                var wa = WorkAreaAt(g.Center);
                float a = Math.Max(wa.Left + 30, g.Frost ? hi - third + 20 : lo + 20), b = Math.Min(wa.Right - 30, g.Frost ? hi - 20 : lo + third - 20);
                if (b - a < 200) { a = Math.Max(wa.Left + 30, g.Center - 220); b = Math.Min(wa.Right - 30, g.Center + 220); }
                var hiders = g.Crew.FindAll(q => q != host);
                var spots = new List<float>();
                for (int j = 0; j < hiders.Count; j++)
                {
                    float x = a + (b - a) * (j + 0.5f) / hiders.Count;
                    if (Math.Abs(x - g.Center) < 45) x = g.Center + (x >= g.Center ? 45 : -45);
                    spots.Add(x);
                }
                for (int i = spots.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); float tmp = spots[i]; spots[i] = spots[j]; spots[j] = tmp; }
                for (int i = 0; i < hiders.Count; i++)
                {
                    var q = hiders[i];
                    q.GigB = spots[i]; q.TargetX = spots[i]; q.GigV = 1.8f; SetPose(q, 0); q.GigStep = 0; q.Timer = 0;
                    q.FaceDir = rnd.Next(2) == 0 ? 1 : -1;
                }
                hiders.Sort((p, q) => Math.Abs(p.GigB - g.Center).CompareTo(Math.Abs(q.GigB - g.Center)));
                if (mochi != null) { hiders.Remove(mochi); hiders.Add(mochi); }       // she's found last (she's asleep)
                g.Order = hiders;
            }
            const int Count = 400;
            foreach (var q in g.Order)
            {   // building a snow pile to hide in: three pats, then duck down inside it
                if (q.GigStep == 0 && t < Count && Math.Abs(q.TargetX - q.X) <= 1.5f) { q.GigStep = 1; q.Timer = 0; SetPose(q, 7); q.FaceDir = rnd.Next(2) == 0 ? 1 : -1; }
                if (q.GigStep >= 1 && q.GigStep <= 3)
                {
                    if (q.Timer++ == 0)
                    {
                        SpriteWindow w;
                        if (!g.Piles.TryGetValue(q, out w)) { w = new SpriteWindow(SnowArt.PileW, SnowArt.PileH, true); w.Show(); g.Piles[q] = w; }
                        w.Draw(screenDC, memDC, pileHbm[q.GigStep - 1], (int)q.GigB - SnowArt.PileW / 2, g.Floor - SnowArt.PileH + 3);
                        Flakes(q.GigB, g.Floor - 8, 1);
                    }
                    if (q.Timer >= 32)
                    {
                        q.Timer = 0;
                        if (++q.GigStep == 4)
                        {
                            SetPose(q, 8);                                               // in you go
                            SpriteWindow w;
                            if (g.Piles.TryGetValue(q, out w)) Native.SetWindowPos(w.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0013);
                        }
                    }
                }
                if (q.GigStep == 4 && q == mochi && t % 140 == 70) Say(q, BubbleArt.Zzz, 60);   // so cosy in here...
            }
            if (t < Count)
            {
                if (t % 50 == 25) Say(host, BubbleArt.Note, 35);                         // ...three, four, five...
                return;
            }
            if (t == Count)
            {
                foreach (var q in g.Order)
                    if (q.GigStep < 4)
                    {   // didn't finish in time: just duck down where they are
                        q.GigStep = 4; SetPose(q, 8); q.TargetX = q.X; q.GigB = q.X;
                        SpriteWindow w;
                        if (!g.Piles.TryGetValue(q, out w)) { w = new SpriteWindow(SnowArt.PileW, SnowArt.PileH, true); w.Show(); g.Piles[q] = w; }
                        w.Draw(screenDC, memDC, pileHbm[2], (int)q.GigB - SnowArt.PileW / 2, g.Floor - SnowArt.PileH + 3);
                    }
            }
            if (t == Count) { SetPose(host, 1); host.HopV = -3.4f; Say(host, BubbleArt.Bang, 45); g.Step = 0; g.Sub = 0; g.Mark = t; host.GigV = 1.3f; }
            g.Order.RemoveAll(q => !g.Crew.Contains(q));
            if (g.Step < g.Order.Count)
            {
                var q = g.Order[g.Step];
                switch (g.Sub)
                {
                    case 0:
                        if (t - g.Mark < 30) break;
                        for (int j = g.Step + 1; j < g.Order.Count; j++)
                        {   // whoever's nearest next (Mochi always last)
                            var o = g.Order[j];
                            if (o != mochi && (q == mochi || Math.Abs(o.X - host.X) < Math.Abs(q.X - host.X))) { g.Order[j] = q; g.Order[g.Step] = o; q = o; }
                        }
                        SetPose(host, 0);
                        host.TargetX = GigX(g, q.X + (q.X >= host.X ? -30 : 30));
                        g.Sub = 1;
                        break;
                    case 1:
                        if (Math.Abs(host.TargetX - host.X) <= 1.5f)
                        {
                            host.FaceDir = q.X >= host.X ? 1 : -1;
                            if (q == mochi) { Say(host, BubbleArt.Question, 50); g.Sub = 2; g.Mark = t; break; }   // ...where is she?
                            g.Sub = 3; g.Mark = t;
                        }
                        break;
                    case 2:   // looking round... oh, there!
                        if (t - g.Mark == 40) host.FaceDir = -host.FaceDir;
                        if (t - g.Mark == 80) { host.FaceDir = -host.FaceDir; g.Sub = 3; g.Mark = t; }
                        break;
                    default:  // found you!
                        if (t - g.Mark == 1)
                        {   // the pile bursts and out they pop
                            Say(host, BubbleArt.Star, 40);
                            SpriteWindow w;
                            if (g.Piles.TryGetValue(q, out w)) { w.Close(); g.Piles.Remove(q); }
                            Flakes(q.GigB, g.Floor - 14, 8);
                            SetPose(q, 1); q.HopV = -3.8f; Say(q, BubbleArt.Bang, 40);
                        }
                        if (t - g.Mark == 40)
                        {   // back to base
                            q.TargetX = q.GigA; q.FaceDir = q.GigA <= g.Center ? 1 : -1; q.GigV = 1.2f; SetPose(q, 14);
                            g.Step++; g.Sub = 0; g.Mark = t;
                        }
                        break;
                }
                return;
            }
            if (g.Sub != 9) { g.Sub = 9; g.Mark = t; host.TargetX = g.Center; host.FaceDir = 1; SetPose(host, 0); }
            if (g.Sub == 9 && Math.Abs(host.TargetX - host.X) <= 1.5f && g.Mark > 0 && t - g.Mark > 1 && host.Pose == 0)
            {
                g.Mark = t;
                foreach (var q in g.Crew) { SetPose(q, 1); q.HopV = -3.2f; if (q == host || rnd.Next(2) == 0) Say(q, BubbleArt.Heart, 45); }
                host.Pose = 1;
                g.Mark = -t;                                                       // remember when we cheered
            }
            if (g.Mark < 0 && t + g.Mark >= 90) EndGig(g);
            if (t > 4000) EndGig(g);
        }

        // ---- family huddle

        void StartHuddle()
        {
            if (GroupBusy() || ticks < shooUntil) return;
            var crew = PickGroup(12, null, true);
            if (crew == null) return;
            var wa = WorkAreaAt(crew[0].X);
            float c = Clamp(crew.Exists(IsFrost) && crew.Exists(IsCore) ? MiddleSpot(140) : crew[0].X, wa.Left + 140, wa.Right - 140);
            c = TurfX(c, crew.Count * 11 + 20, crew);
            var h = new Huddle { Order = PipInMiddle(crew), Center = c, Timer = 1100 };
            for (int i = 0; i < h.Order.Count; i++)
            {
                float x = HuddleSlot(h, i);
                SendTo(h.Order[i], h, x, x <= c ? 1 : -1, HUDDLE);
            }
            Say(crew[0], BubbleArt.Heart, 50);
            huddle = h;
        }

        static float HuddleSlot(Huddle h, int i) { return h.Center + (i - (h.Order.Count - 1) / 2f) * 21f; }

        void UpdateHuddle()
        {
            var h = huddle;
            if (h == null) return;
            h.Order.RemoveAll(q => q.Job != h);
            if (h.Napper != null && h.Napper.Job != h) h.Napper = null;
            if (h.Order.Count < 2) { EndHuddle(); return; }
            bool settled = h.Order.TrueForAll(q => q.State == HUDDLE && Math.Abs(q.TargetX - q.X) <= 1.5f);
            if (settled) h.T++;
            if (h.ShakeOff > 0)
            {   // all done: shake the snow off, a little hop, and off we go
                h.ShakeOff--;
                if (h.ShakeOff == 18)
                    foreach (var q in h.Order)
                    {
                        q.HopV = -2.8f;
                        for (int k = 0; k < 3; k++)
                            SpawnFloaty(2, q.X, q.Y - HeadOf(q) + 4, (float)(rnd.NextDouble() * 3 - 1.5), -1.6f - (float)rnd.NextDouble(), 0.08f, 45, 40);
                        if (rnd.Next(2) == 0) Say(q, BubbleArt.Heart, 45);
                    }
                if (h.ShakeOff == 0) EndHuddle();
                return;
            }
            if (--h.Timer <= 0)
            {
                if (h.T < 120) { EndHuddle(); return; }
                h.ShakeOff = 40;
                foreach (var q in h.Order) q.Shiver = 0;
                if (h.Napper != null) { Say(h.Napper, BubbleArt.Bang, 40); h.Napper = null; }   // huh? oh, we're done
                return;
            }
            if (settled && h.T > 30)
            {
                float floor = h.Order[0].Y, span = h.Order.Count * 9 + 70;
                if (ticks % 11 == 0)                     // snow drifting down around the huddle
                    SpawnFloaty(2, h.Center + (float)(rnd.NextDouble() * 2 - 1) * span, floor - 125 - rnd.Next(40),
                                0, 0.5f, 0, 240, 40);
                if (ticks % 45 == 0)
                {   // warm breath in the cold air
                    var q = h.Order[rnd.Next(h.Order.Count)];
                    if (q != h.Napper)
                        SpawnFloaty(3, q.X + q.Dir * HeadOf(q) * 0.3f, q.Y - HeadOf(q) * 0.72f, q.Dir * 0.25f, -0.35f, 0, 45, 40);
                }
                var pip = h.Order.Find(q => q.Me.Small);
                if (pip != null && h.T % 260 == 130 && pip.HopOff == 0)
                {   // Pip pops up in the middle for a look round
                    pip.HopV = -3.4f;
                    Say(pip, BubbleArt.Heart, 45);
                    SpawnHeart(pip.X, pip.Y - HeadOf(pip) - 6);
                }
                if (h.T == 150) Witness(8, h.Center);
                if (h.Napper == null && h.T == 320)
                {
                    var peb = h.Order.Find(q => q.Name == "Pebble");
                    if (peb != null) { h.Napper = peb; peb.Shiver = 0; Say(peb, BubbleArt.Zzz, 60); }   // so warm in here...
                }
            }
            if (h.Timer % 400 == 60 && settled)
            {   // whoever is on the cold outside starts to shiver... their turn to go in next
                var outside = h.Order[h.FromLeft ? 0 : h.Order.Count - 1];
                if (!outside.Me.Small && outside != h.Napper) outside.Shiver = 50;
            }
            if (h.Timer % 400 == 0 && settled)
            {   // the one on the outside shuffles in next to the middle
                int end = h.FromLeft ? 0 : h.Order.Count - 1;
                var outside = h.Order[end];
                if (!outside.Me.Small && outside != h.Napper)
                {
                    h.Order.RemoveAt(end);
                    h.Order.Insert(h.Order.Count / 2 + (h.FromLeft ? 1 : 0), outside);
                }
                h.FromLeft = !h.FromLeft;
                var pip = h.Order.Find(q => q.Me.Small);
                if (pip != null) { h.Order.Remove(pip); h.Order.Insert(h.Order.Count / 2, pip); }   // Pip stays in the warm middle
                for (int i = 0; i < h.Order.Count; i++)
                {
                    var q = h.Order[i];
                    q.TargetX = HuddleSlot(h, i);
                    q.FaceDir = q.TargetX <= h.Center ? 1 : -1;
                }
            }
            if (settled && ticks % 110 == 0)
            {
                var q = h.Order[rnd.Next(h.Order.Count)];
                if (q != h.Napper && q.Shiver == 0) Say(q, BubbleArt.Heart, 40);
            }
        }

        void EndHuddle()
        {
            var h = huddle;
            if (h == null) return;
            huddle = null;
            foreach (var q in h.Order)
                if (q.Job == h) { q.Job = null; q.Tick = 0; q.Shiver = 0; q.HopOff = 0; q.HopV = 0; q.State = LOOK; q.Timer = 30 + rnd.Next(30); }
        }

        // ---- family photo

        void StartPhoto()
        {
            if (GroupBusy() || ticks < shooUntil) return;
            var crew = PickGroup(12, null, true);
            if (crew == null) return;
            var wa = WorkAreaAt(crew[0].X);
            bool both = crew.Exists(IsFrost) && crew.Exists(IsCore);
            float c = Clamp(both ? MiddleSpot(240) : crew[0].X, wa.Left + 220, wa.Right - 220);
            c = TurfX(c, crew.Count * 16 + 30, crew);
            var ph = new Photo { Crew = crew, Timer = 450, PebbleNaps = rnd.Next(2) == 0 };
            if (both)
            {   // both families: Pip and Pearl in the middle, the dads either side of them, everyone else on their own side
                var fam = crew.FindAll(q => !IsFrost(q)); var fro = crew.FindAll(IsFrost);
                foreach (var team in new[] { fam, fro })
                {
                    int side = team == fam ? -1 : 1;
                    var kid = team.Find(q => q.Me.Small);
                    var dad = team.Find(q => q.Name == "Ziggy" || q.Name == "Bubbles");
                    var line = new List<Penguin>();
                    if (kid != null) line.Add(kid);
                    if (dad != null) line.Add(dad);
                    foreach (var q in team) if (q != kid && q != dad) line.Add(q);
                    for (int i = 0; i < line.Count; i++) SendTo(line[i], ph, c + side * (15 + i * 30), -side, PHOTO);
                }
                photo = ph;
                return;
            }
            var z = crew.Find(IsHead);
            var pip = crew.Find(q => q.Me.Small);
            {   // every other photo, someone takes it: Wobble for the family, Doodle for the Floppers
                int turn = frostTurn ? fPhotoTurn++ : photoTurn++;
                var snap = turn % 2 == 1 && crew.Count >= 4 ? crew.Find(q => q.Name == (frostTurn ? "Doodle" : "Wobble")) : null;
                if (snap != null && snap != z && snap != pip)
                {
                    ph.Snapper = snap;
                    int side = frostTurn ? -1 : 1;                                    // out front, towards the middle of the screen
                    int ranks = (crew.Count - 2 + 1) / 2;
                    SendTo(snap, ph, Clamp(c + side * (ranks * 32 + 80), wa.Left + 30, wa.Right - 30), -side, PHOTO);
                }
            }
            var rest = crew.FindAll(q => q != z && q != pip && q != ph.Snapper);
            rest.Sort((a, b) => (IsCore(b) ? 1 : 0).CompareTo(IsCore(a) ? 1 : 0));   // family nearest the middle
            float mid = c;
            if (z != null) SendTo(z, ph, c, -1, PHOTO);                              // Ziggy in the middle...
            if (pip != null) SendTo(pip, ph, c - 24, 1, PHOTO);                       // ...little brother by his side
            for (int i = 0; i < rest.Count; i++)
            {
                int side = i % 2 == 0 ? 1 : -1, rank = i / 2 + 1;
                float x = mid + side * rank * 32 + (side < 0 && pip != null ? -24 : 0);
                SendTo(rest[i], ph, x, -side, PHOTO);
            }
            photo = ph;
        }

        void UpdatePhoto()
        {
            var ph = photo;
            if (ph == null) return;
            ph.Crew.RemoveAll(q => q.Job != ph);
            if (ph.Crew.Count < 2) { EndPhoto(); return; }
            switch (ph.Phase)
            {
                case 0:     // gathering
                    if (ph.Crew.TrueForAll(q => q.State == PHOTO) || --ph.Timer <= 0)
                    {
                        ph.Phase = 1; ph.Timer = 70;
                        if (ph.Snapper != null && ph.Snapper.Job == ph)
                        {
                            ph.Timer = 150;
                            ph.Cam = new SpriteWindow(SnowArt.CamW, SnowArt.CamH, true);
                            ph.Cam.Show();
                            Say(ph.Snapper, BubbleArt.Bang, 60);                       // "say cheese!"
                            if (ph.Snapper.Name == "Wobble") ph.Snapper.FaceDir = -ph.Snapper.FaceDir;   // ...pointing it the wrong way
                        }
                        else
                        {
                            ph.Snapper = null;
                            var z = ph.Crew.Find(q => q.Me.Leader) ?? ph.Crew[0];
                            Say(z, BubbleArt.Bang, 60);                                // "everyone, say cheese!"
                        }
                    }
                    return;
                case 1:     // holding still...
                {
                    var sn = ph.Snapper != null && ph.Snapper.Job == ph ? ph.Snapper : null;
                    if (sn != null)
                    {
                        if (sn.Name == "Wobble")
                        {
                            if (ph.Timer == 120) { var q = ph.Crew.Find(o => o != sn); if (q != null) Say(q, BubbleArt.Question, 45); }
                            if (ph.Timer == 95) { sn.FaceDir = -sn.FaceDir; Say(sn, BubbleArt.Bang, 35); }   // oh! other way
                        }
                        else if (ph.Timer == 115)
                        {   // Doodle: chin up, hold STILL
                            var q = ph.Crew.Find(o => o.Me.Small && o != sn) ?? ph.Crew.Find(o => o != sn);
                            if (q != null) { q.HopV = -3f; Say(q, BubbleArt.Heart, 35); }
                            Say(sn, BubbleArt.Grr, 45);
                        }
                        if (ph.Cam != null)
                            ph.Cam.Draw(screenDC, memDC, camHbm[sn.Dir > 0 ? 1 : 0], (int)sn.X + sn.Dir * 9 - SnowArt.CamW / 2, (int)(sn.Y - HeadOf(sn) * 0.62f) - SnowArt.CamH / 2);
                    }
                    if (--ph.Timer <= 0) { ph.Phase = 2; ph.Timer = 18; ShowFlash(ph); if (sn != null) Say(sn, BubbleArt.Star, 50); }
                    return;
                }
                case 2:     // FLASH
                    if (ph.Flash != null)
                        ph.Flash.Draw(screenDC, memDC, ph.FlashBmp, ph.FX, ph.FY, (byte)(230 * ph.Timer / 18));
                    if (--ph.Timer <= 0)
                    {
                        HideFlash(ph);
                        ph.Phase = 3; ph.Timer = 70;
                        foreach (var q in ph.Crew)
                            if (q.Name == "Pebble" && ph.PebbleNaps) Say(q, BubbleArt.Bang, 50);   // huh? was that the photo?
                            else { Say(q, BubbleArt.Heart, 55); if (rnd.Next(2) == 0) q.HopV = -3f; }
                    }
                    return;
                default:    // everyone happy
                    if (--ph.Timer <= 0) EndPhoto();
                    return;
            }
        }

        void ShowFlash(Photo ph)
        {
            float lo = float.MaxValue, hi = float.MinValue, floorY = 0;
            foreach (var q in ph.Crew) { if (q == ph.Snapper) continue; lo = Math.Min(lo, q.X); hi = Math.Max(hi, q.X); floorY = q.Y; }
            int w = (int)(hi - lo) + 160, h = 150;
            using (var b = new Bitmap(Zoom.Px(w), Zoom.Px(h), PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(b)) g.Clear(Color.White);
                ph.FlashBmp = Art.ToHBitmap(b);
            }
            ph.Flash = new SpriteWindow(w, h, true);
            ph.Flash.Show();
            ph.FX = (int)lo - 80; ph.FY = (int)floorY - h + 10;
        }

        void HideFlash(Photo ph)
        {
            if (ph.Flash != null) { ph.Flash.Close(); ph.Flash = null; }
            if (ph.Cam != null) { ph.Cam.Close(); ph.Cam = null; }
            if (ph.FlashBmp != IntPtr.Zero) { Native.DeleteObject(ph.FlashBmp); ph.FlashBmp = IntPtr.Zero; }
        }

        void EndPhoto()
        {
            var ph = photo;
            if (ph == null) return;
            photo = null;
            HideFlash(ph);
            foreach (var q in ph.Crew)
                if (q.Job == ph) { q.Job = null; q.HopOff = 0; q.HopV = 0; q.Tick = 0; q.State = LOOK; q.Timer = 30; }
        }

        // ---- family dinner

        const float Seat = 32f;             // a fish each, elbow room at the table

        void StartDinner()
        {
            if (GroupBusy() || ticks < shooUntil) return;
            var crew = PickGroup(12);
            if (crew == null) return;
            var cook = PickCook(crew);
            var diners = crew.FindAll(q => q != cook);
            if (diners.Count == 0) return;
            diners.Sort((a, b) => a.X.CompareTo(b.X));
            var z = diners.Find(IsHead);
            var pip = diners.Find(q => q.Me.Small);
            if (z != null && pip != null) { diners.Remove(z); diners.Insert(diners.IndexOf(pip) + 1, z); }   // Ziggy sits next to his little brother
            var wa = WorkAreaAt(cook.X);
            float rowW = (diners.Count - 1) * Seat;
            float left = Clamp(cook.X + 60, wa.Left + 110, wa.Right - rowW - 40);
            left = TurfX(left + rowW / 2 - 35, rowW / 2 + 85, crew) - rowW / 2 + 35;
            var d = new Dinner { Crew = diners, Cook = cook, Timer = 450, PebbleNaps = rnd.Next(100) < 70 };
            d.BX = left - 40;                                                          // bucket between the cook and the table
            foreach (var q in crew) { q.Fish = 0; q.EatT = 0; q.Dozing = false; q.ThrowAnim = 0; q.Juggle = 0; }
            SendTo(cook, d, left - 70, 1, COOK);
            for (int i = 0; i < diners.Count; i++) SendTo(diners[i], d, left + i * Seat, -1, DINE);
            Say(cook, BubbleArt.Bang, 60);                                             // "dinner's ready!"
            foreach (var q in diners) if (rnd.Next(2) == 0) Say(q, BubbleArt.Heart, 45);
            dinner = d;
            lastDinner = ticks;
        }

        // Each family takes turns at cooking: the mum figure, then the others who fancy it.
        static readonly string[] FamilyCooks = { "Waddles", "Pebble", "Ziggy" }, FrostCooks = { "Juniper", "Mochi", "Bolt" };
        Penguin PickCook(List<Penguin> crew)
        {
            var names = frostTurn ? FrostCooks : FamilyCooks;
            int turn = frostTurn ? fCookTurn : cookTurn;
            for (int k = 0; k < names.Length; k++)
            {
                int i = (turn + k) % names.Length;
                var c = crew.Find(q => q.Name == names[i]);
                if (c == null) continue;
                if (frostTurn) fCookTurn = i + 1; else cookTurn = i + 1;
                return c;
            }
            return crew.Find(IsMum) ?? crew[0];
        }

        void TossFish(Dinner d, Penguin from, Penguin to)
        {
            const int T = 28;
            var b = new Snowball { X = from.X + from.Dir * 10, Y = from.Y - 34, Target = to, From = from, Flight = T };
            b.Vx = (to.X - b.X) / T;
            b.Vy = (to.Y - 30 - b.Y) / T - 0.5f * 0.25f * T;
            b.Right = b.Vx >= 0;
            b.Win = new SpriteWindow(SnowArt.FishW, SnowArt.FishH, true);
            b.Win.Show();
            d.Fish.Add(b);
        }

        void UpdateDinner()
        {
            var d = dinner;
            if (d == null) return;
            d.Crew.RemoveAll(q => q.Job != d);
            bool cookHere = d.Cook.Job == d;
            if (d.Crew.Count == 0 || (!cookHere && d.Phase < 2) || ++d.Age > 2600) { EndDinner(); return; }

            for (int i = d.Fish.Count - 1; i >= 0; i--)
            {   // fish in the air
                var b = d.Fish[i];
                b.Vy += 0.25f; b.X += b.Vx; b.Y += b.Vy;
                if (++b.Life >= b.Flight)
                {
                    var t = b.Target;
                    if (t != null && t.Job == d)
                    {
                        if (t.Me.Accessory == Art.HardHat && rnd.Next(100) < 60) { t.Juggle = 44; Say(t, BubbleArt.Bang, 35); }   // Wobble fumbles it...
                        else { t.Fish++; Say(t, rnd.Next(2) == 0 ? BubbleArt.Heart : BubbleArt.Note, 35); }
                    }
                    b.Win.Close(); d.Fish.RemoveAt(i); continue;
                }
                b.Win.Draw(screenDC, memDC, fishHbm[b.Right ? 1 : 0], (int)b.X - SnowArt.FishW / 2, (int)b.Y - SnowArt.FishH / 2);
            }
            if (d.Bucket != null)
            {
                d.Bucket.Draw(screenDC, memDC, aFire[d.Cook.X < d.BX ? 0 : 1][(ticks / 6) % 3], (int)d.BX - PropArt.FireW / 2, d.BY - PropArt.FireH + 2);
                if (ticks % 35 == 0) SpawnFloaty(3, d.BX + rnd.Next(-4, 5), d.BY - PropArt.FireH + 4, 0, -0.45f, 0, 50, 40);   // smoke
            }

            // eating
            bool eating = false;
            var eaters = new List<Penguin>(d.Crew);
            if (cookHere) eaters.Add(d.Cook);
            foreach (var q in eaters)
            {
                if (q.Juggle > 0) { eating = true; if (--q.Juggle == 0) { q.Fish++; Say(q, BubbleArt.Note, 35); } continue; }   // ...got it!
                if (q.Fish <= 0 || q.Dozing) continue;
                eating = true;
                q.EatT++;
                if (d.PebbleNaps && q.Name == "Pebble" && q.EatT == 60) { q.Dozing = true; Say(q, BubbleArt.Zzz, 70); continue; }   // ...zzz
                if (q.EatT >= 130)
                {
                    q.Fish--; q.EatT = 0;
                    if (q.Fish == 0) Say(q, q.Me.Small ? BubbleArt.Note : BubbleArt.Heart, 45);
                }
            }
            foreach (var q in eaters) if (q.Dozing && q.Tick % 200 == 100) Say(q, BubbleArt.Zzz, 60);

            // Ziggy takes a look at his fish... and gives it to Pip
            if (!d.Shared)
            {
                var z = d.Crew.Find(q => q.Me.Leader);
                var pip = d.Crew.Find(q => q.Me.Small);
                if (z == null || pip == null) d.Shared = true;
                else if (z.Fish > 0 && z.EatT == 25)
                {
                    d.Shared = true;
                    z.Fish--; z.EatT = 0;
                    z.Dir = pip.X >= z.X ? 1 : -1;
                    TossFish(d, z, pip);
                    Say(z, BubbleArt.Heart, 55);
                }
            }

            switch (d.Phase)
            {
                case 0:     // everyone to the table
                    if ((d.Cook.State == COOK && d.Crew.TrueForAll(q => q.State == DINE)) || --d.Timer <= 0)
                    {
                        if (d.Cook.State != COOK) { EndDinner(); return; }
                        d.Phase = 1; d.T = 0; d.Serve = 0;
                        d.BY = (int)d.Cook.Y;
                        d.Bucket = new SpriteWindow(PropArt.FireW, PropArt.FireH, true);   // a campfire, a fish roasting over it
                        d.Bucket.Show();
                    }
                    return;
                case 1:     // the cook hands out fish, one each, down the row
                {
                    var c = d.Cook;
                    d.T++;
                    if (c.ThrowAnim > 0)
                    {
                        if (--c.ThrowAnim == 8 && d.Serve < d.Crew.Count) TossFish(d, c, d.Crew[d.Serve++]);
                    }
                    else if (d.Serve < d.Crew.Count && c.Name == "Pebble" && d.T >= 90 && d.T < 220)
                    {   // Pebble nods off at the stove...
                        if (d.T == 90) { c.Dozing = true; Say(c, BubbleArt.Zzz, 70); }
                        if (d.T == 160) { var q = d.Crew[rnd.Next(d.Crew.Count)]; Say(q, BubbleArt.Question, 45); }
                        if (d.T == 219) { c.Dozing = false; Say(c, BubbleArt.Bang, 40); }       // ...oh! dinner!
                    }
                    else if (c.Name == "Mochi" && d.T < 150)
                    {   // Mochi tastes it first. Just to check.
                        if (d.T == 1) { c.Fish = 1; c.EatT = 0; Say(c, BubbleArt.Hearts, 50); }
                        if (d.T == 100) { var q = d.Crew[rnd.Next(d.Crew.Count)]; Say(q, BubbleArt.Grr, 40); }
                        if (d.T == 149) c.Fish = 0;
                    }
                    else if (d.Serve < d.Crew.Count && d.T % (c.Name == "Ziggy" || c.Name == "Bolt" ? 14 : c.Name == "Pebble" ? 45 : 30) == 0) c.ThrowAnim = 16;   // the sporty ones serve at top speed
                    if (d.Serve >= d.Crew.Count && c.ThrowAnim == 0 && d.Fish.Count == 0)
                    { c.Fish = 1; c.EatT = 0; d.Phase = 2; d.T = 0; }                         // and one for the cook
                    return;
                }
                case 2:     // eating
                    d.T++;
                    if (!eating && d.Fish.Count == 0 && d.Shared && d.T > 30)
                    {
                        d.Phase = 3; d.T = 0;
                        foreach (var q in eaters)
                            if (q.Dozing) { q.Dozing = false; q.Fish = 0; Say(q, BubbleArt.Bang, 50); }   // huh? dinner's over?
                            else Say(q, BubbleArt.Heart, 50);
                    }
                    return;
                default:    // full tummies
                    if (++d.T > 70) EndDinner();
                    return;
            }
        }

        void EndDinner()
        {
            var d = dinner;
            if (d == null) return;
            dinner = null;
            foreach (var b in d.Fish) b.Win.Close();
            d.Fish.Clear();
            if (d.Bucket != null) { d.Bucket.Close(); d.Bucket = null; }
            var all = new List<Penguin>(d.Crew);
            if (!all.Contains(d.Cook)) all.Add(d.Cook);
            foreach (var q in all)
            {
                bool dozed = q.Dozing;
                q.Fish = 0; q.EatT = 0; q.Dozing = false; q.ThrowAnim = 0; q.Juggle = 0;
                if (q.Job != d) continue;
                q.Job = null; q.Tick = 0;
                if (dozed) { q.State = YAWN; q.Timer = 60; }
                else { q.State = LOOK; q.Timer = 30 + rnd.Next(20); }
            }
        }

        // ---- little personal habits

        // What's on this penguin's head right now: Pip's propeller spins, Puddle's goggles come down, Wobble's hat goes crooked.
        int AccessoryNow(Penguin p)
        {
            int a = AccessoryBase(p);
            return ticks < p.SantaUntil && a < Art.Festive ? a + Art.Festive : a;
        }

        int AccessoryBase(Penguin p)
        {
            int a = p.Me.Accessory;
            bool lent = scarfOnPip && IsCore(p);
            if (a == Art.Propeller)
            {
                bool fast = p.State == FLY || p.State == SUMMON || p.State == FALL || p.State == RACE || p.State == THROWN;
                bool spin = fast || (Math.Abs(p.X - p.PrevX) > 0.3f && !p.Tiptoe && p.State != SNEAK) || p.HopOff < 0
                    || p.State == DANCE || p.State == GROOVE || p.State == CHEER || p.State == PARTY || p.State == GG
                    || p.State == POSE || p.State == WAVE || p.State == SLIDE || p.State == IDLE || p.State == SHOWOFF;
                int v = a;
                if (spin)
                {
                    int ph = (fast ? ticks : ticks / 2) % 4;
                    v = ph == 0 ? Art.Propeller : ph == 2 ? Art.PropC : Art.PropB;
                }
                return lent ? v - Art.Propeller + Art.PipScarf : v;                // in Waddles' scarf
            }
            if (a == Art.Scarf && lent) return Art.FamBare;                        // lent it to Pip (the pin stays)
            if (a == Art.Goggles && (ticks < p.GogglesUntil || (p.State == RACE && p.Me.SlideMin >= 7f))) return Art.GogglesDown;
            if (a == Art.HardHat && p.HatAskew) return Art.HatTilt;
            if (a == Art.SailorCap && ticks < p.ScarfUntil) return Art.BubScarf;
            return a;
        }

        // A sprite in a mood: drawn the first time it's needed (frames with no open-eyed face just use the plain one).
        readonly Dictionary<int, IntPtr[]> moodHbm = new Dictionary<int, IntPtr[]>();
        IntPtr Sprite(int o, int d, int f, int m)
        {
            if (m == 0) return Sprite(o, d, f);
            int k = (m * Art.Outfits + o) * Art.Frames + f;
            IntPtr[] two;
            if (!moodHbm.TryGetValue(k, out two))
            {
                using (var b = Art.Render(f, o, m))
                {
                    if (!Art.MoodUsed) two = new[] { Sprite(o, 0, f), Sprite(o, 1, f) };
                    else
                    {
                        two = new IntPtr[2];
                        two[0] = Art.ToHBitmap(b);
                        using (var mb = (Bitmap)b.Clone())
                        {
                            if (Art.Mirrorable(f)) mb.RotateFlip(RotateFlipType.RotateNoneFlipX);
                            two[1] = Art.ToHBitmap(mb);
                        }
                    }
                }
                moodHbm[k] = two;
            }
            return two[d];
        }

        // ---- individuality: their own walks and faces

        static readonly string[] GaitNames = { "Pebble", "Waddles", "Wobble", "Puddle", "Ziggy", "Pip", "Bubbles", "Juniper", "Bolt", "Doodle", "Mochi", "Pearl" };
        static readonly int[,] GaitBob = { { 0, 0 }, { 0, -1 }, { -1, 0 }, { -1, 0 }, { 0, -2 }, { -4, 0 }, { 0, -1 }, { 0, 0 }, { -3, 0 }, { 0, -1 }, { -2, 0 }, { -4, 0 } };
        static int GaitOf(Penguin p) { return IsCore(p) || IsFrost(p) ? Array.IndexOf(GaitNames, p.Name) : -1; }
        static bool SoftHeart(string n) { return n == "Waddles" || n == "Juniper" || n == "Pip" || n == "Pearl" || n == "Wobble" || n == "Mochi"; }
        static bool Shy(string n) { return n == "Juniper" || n == "Pip" || n == "Pearl" || n == "Bubbles"; }
        static bool Cool(string n) { return n == "Ziggy" || n == "Doodle"; }
        int hourNow = -1;

        // The face each of them wears when nothing in particular is going on.
        static int RestFace(Penguin p)
        {
            if (!IsCore(p) && !IsFrost(p)) return Art.Plain;
            switch (p.Name)
            {
                case "Pebble": return Art.Sleepy;   case "Waddles": return Art.Soft;      case "Wobble": return Art.Worried;
                case "Puddle": return Art.Bright;   case "Ziggy": return Art.Smug;        case "Pip": return Art.Bright;
                case "Bubbles": return Art.Determined; case "Juniper": return Art.Soft;   case "Bolt": return Art.Grin;
                case "Doodle": return Art.Smug;     case "Mochi": return Art.Blush;       case "Pearl": return Art.Bright;
            }
            return Art.Plain;
        }

        void Feel(Penguin p, int m, int dur) { p.Mood = m; p.MoodUntil = ticks + dur; }

        int MoodNow(Penguin p)
        {
            if (ticks < p.MoodUntil) return p.Mood;
            string n = p.Name;
            switch (p.State)
            {
                case SULK: return Art.Sad;
                case JEALOUS: case GRUMP: return Art.Grumpy;
                case FIGHT: case TUG: case RACE: case AMBUSH: case GUARD: return Art.Determined;
                case CHEER: case PARTY: case DANCE: case HIFIVE: case GROOVE: return Cool(n) ? Art.Smug : Art.Happy;
                case HELD: case THROWN: return n == "Pip" || n == "Pearl" || n == "Bolt" ? Art.Grin : Art.Surprised;   // wheee / whoa
            }
            if ((hourNow >= 22 || hourNow < 6) && hourNow >= 0 && n != "Ziggy" && n != "Bubbles") return Art.Sleepy;   // up past bedtime
            return RestFace(p);
        }

        // What a speech bubble does to the face, in each one's own way.
        void BubbleMood(Penguin p, int icon, int duration)
        {
            string n = p.Name;
            int m;
            switch (icon)
            {
                case BubbleArt.Heart: m = Cool(n) ? Art.Smug : Shy(n) ? Art.Blush : Art.Happy; break;
                case BubbleArt.Hearts: m = Art.Blush; break;
                case BubbleArt.Bang: m = n == "Ziggy" || n == "Bolt" || n == "Bubbles" ? Art.Determined : Art.Surprised; break;
                case BubbleArt.Question: m = n == "Doodle" ? Art.Smug : Art.Worried; break;
                case BubbleArt.Star: m = Cool(n) ? Art.Smug : Art.Happy; break;
                case BubbleArt.Fish: m = n == "Mochi" ? Art.Bright : Art.Happy; break;
                case BubbleArt.Note: case BubbleArt.Phones: m = Art.Happy; break;
                case BubbleArt.Zzz: case BubbleArt.Pillow: m = Art.Sleepy; break;
                case BubbleArt.Grr: m = SoftHeart(n) ? Art.Sad : Art.Grumpy; break;
                case BubbleArt.Cloud: m = Art.Sad; break;
                case BubbleArt.Wrench: m = Art.Determined; break;
                default: return;
            }
            Feel(p, m, duration + 40);
        }

        // Moods on the way out of something: picking themselves up after a tumble, after a pet...
        void MoodShift(Penguin p, int from, int to)
        {
            string n = p.Name;
            bool wasDown = from == FACEPLANT || from == DAZED, isDown = to == FACEPLANT || to == DAZED;
            if (wasDown && !isDown) Feel(p, n == "Doodle" || n == "Bubbles" || n == "Ziggy" ? Art.Grumpy : n == "Bolt" ? Art.Grin : Art.Sad, 90);
            else if (from == PET && to != PET) Feel(p, n == "Doodle" ? Art.Grumpy : n == "Bubbles" ? Art.Blush : n == "Ziggy" ? Art.Smug : Art.Happy, 150);
            else if (from == THROWN && to != HELD) Feel(p, n == "Pip" || n == "Pearl" || n == "Bolt" ? Art.Grin : Art.Surprised, 50);
        }

        // A sprite, drawing the accessory variants the first time they're needed.
        IntPtr Sprite(int o, int d, int f)
        {
            if (hbm[o, d, f] == IntPtr.Zero)
                using (var b = Art.Render(f, o))
                {
                    hbm[o, 0, f] = Art.ToHBitmap(b);
                    using (var m = (Bitmap)b.Clone())
                    {
                        if (Art.Mirrorable(f)) m.RotateFlip(RotateFlipType.RotateNoneFlipX);
                        hbm[o, 1, f] = Art.ToHBitmap(m);
                    }
                }
            return hbm[o, d, f];
        }

        int IdleFrame(Penguin p)
        {
            int t = p.Tick;
            switch (IdleName(p))
            {
                case "Pebble":  return t % 70 < 55 ? Art.Doze : Art.Stand;                       // nodding off... jerk awake
                case "Waddles": return (t / 16) % 2 == 0 ? Art.HumA : Art.HumB;                  // humming, swaying
                case "Wobble":  return (t / 10) % 2 == 0 ? Art.BalanceA : Art.BalanceB;          // whoa, whoa
                case "Puddle":  return t > 12 && t < 70 ? Art.Stretch : Art.Stand;               // a big stretch
                case "Ziggy":   { int k = (t / 8) % 4; return k == 1 ? Art.TapA : k == 3 ? Art.Nod : Art.Stand; }   // foot tapping
                case "Pip":     return p.HopOff < 0 ? Art.ArmsUp : Art.Stand;                    // bouncing
                case "Bubbles": return t % 90 < 60 ? Art.Salute : Art.Attention;                 // keeping a lookout
                case "Juniper": return (t / 7) % 2 == 0 ? Art.KnitA : Art.KnitB;                 // knitting
                case "Bolt":    return (t / 22) % 2 == 0 ? Art.LungeA : Art.LungeB;             // stretching out, lunge by lunge
                case "Doodle":  return t < 26 ? Art.Adjust : Art.Tease;                          // beret just so... hmph
                case "Mochi":   return (t / 12) % 2 == 0 ? Art.EatA : Art.EatB;                  // a little snack
                case "Pearl":   return p.HopOff < 0 ? Art.WaveA : Art.Stand;                     // bouncing
            }
            return Art.Stand;
        }

        // Wobble walks smack into the wall. Hat goes crooked.
        bool Bonk(Penguin p)
        {
            if (p.Me.Accessory != Art.HardHat || p.State != WALK || p.Job != null || rnd.Next(3) != 0) return false;
            p.HatAskew = true;
            p.FixWall = true; p.FaceDir = -p.Dir;              // the wall's that way
            p.State = DAZED; p.Timer = 30; p.Tick = 0;
            Say(p, BubbleArt.Bang, 40);
            return true;
        }

        // ---- more little habits

        static string IdleName(Penguin p) { return p.CopyName ?? p.Name; }

        Penguin Core(string name) { return penguins.Find(q => q.Name == name); }
        Penguin Leader() { return penguins.Find(q => q.Me.Leader && IsCore(q)); }
        Penguin Little() { return penguins.Find(q => q.Me.Small && IsCore(q)); }

        static bool SameFloor(Penguin a, Penguin b) { return a.OnFloor && b.OnFloor && Math.Abs(a.Y - b.Y) <= 1; }

        // Anyone still busy with something of their own (a habit, a get-together, a moment with a friend)?
        // Group activities wait for them to finish.
        bool StillBusy() { return penguins.Exists(InHabit) || PersonalMoment(); }

        // A group activity is waiting to start: nobody begins anything new of their own meanwhile.
        bool GroupDue() { return forceTry != null || (cyclePhase % 2 == 1 && !phaseLive && ticks - phaseAt >= RestTicks); }

        // Someone's in the middle of a moment of their own: don't start a group activity on top of it.
        bool PersonalMoment()
        {
            if (inspect != null) return true;
            if (meetings.Count > 0) return true;
            foreach (var p in penguins)
            {
                if (!IsCore(p) && !IsFrost(p)) continue;
                if (p.Visits != null) return true;
                switch (p.State)
                {
                    case PET: case HIFIVE: case TOGETHER: case NAPWITH: case STARE: case BLINK: case SULK: case TEASE: case MAKEUP:
                    case SHAKEHANDS: case CATCH: case HELP: case HOPUP: case AMBUSH: case JEALOUS: case GOGGLE: case HATFIX: case SLEEPWALK:
                    case PILLOW: case GRUMP: case SCARF: case VISIT: case REPAIR: case SHOWOFF: case CLAP:
                    case CHECKPIP: case SNEAK: case STARTLE: case HOLD: case ICEFISH: case FISHWATCH: case MEET:
                    case WARMUP: case ANGEL: case FORAGE: case SHARE: case SNATCH: case RINK: case COURSE: case COCOA: case SKETCH:
                        return true;
                    case RIDE: if (p.Timer < 100000) return true; break;               // a piggyback ride
                    case GOTO: if (p.Job is Penguin || p.Job is Meeting) return true; break;   // on the way to a friend
                }
            }
            return false;
        }

        // Stand still and wait for someone who's on the way over.
        void Wait(Penguin p, Penguin visitor, float dist)
        {
            p.State = HOLD; p.Tick = 0; p.Buddy = visitor; p.HoldPet = false;
            p.FaceDir = p.Dir = visitor.X >= p.X ? 1 : -1;
            p.Timer = (int)Clamp(dist / Math.Max(1f, visitor.Speed + 0.6f), 0, 400) + 90;
        }

        // Pip sees Bolt warming up and joins in: star jumps a beat behind, a tiny flex... a sprint, and he's puffed out.
        void Copycat(Penguin bolt)
        {
            var pip = Core("Pip");
            if (pip == null || !Available(pip) || !SameFloor(pip, bolt) || Math.Abs(pip.X - bolt.X) > 420 || rnd.Next(100) >= 60) return;
            int side = pip.X < bolt.X ? -1 : 1;
            pip.HabitPhase = 1; pip.HabitT = 0;
            SendTo(pip, bolt, bolt.X + side * 36, bolt.Dir, WARMUP);
            Say(pip, BubbleArt.Star, 40);
        }

        void CopyBolt(Penguin p, int t)
        {
            var bo = Core("Bolt");
            if (t == 1) { Feel(p, Art.Determined, 150); if (bo != null) p.Dir = bo.Dir; }
            if (p.HopV != 0 || p.HopOff < 0) { p.HopOff += p.HopV; p.HopV += 0.3f; if (p.HopOff >= 0) { p.HopOff = 0; p.HopV = 0; } }
            if (t >= 15 && t < 100 && t % 16 == 0 && p.HopOff == 0) p.HopV = -2.6f;
            if (t == 110 && bo != null && bo.State == WARMUP && Math.Abs(bo.X - p.X) < 120) { Say(bo, BubbleArt.Heart, 45); Feel(bo, Art.Grin, 80); Witness(6, p.X); }
            if (t >= 150 && t < 190) { Move(p, p.Speed + 1.6f); if (p.State != WARMUP) return; }
            if (t == 190) { Say(p, BubbleArt.Zzz, 45); Feel(p, Art.Sleepy, 90); }            // puffed out
            if (t > 260) EndHabit(p);
        }

        // Somebody flops down beside Pearl and makes one too. It comes out a bit of a mess.
        void AngelCompany(Penguin pearl)
        {
            if (rnd.Next(100) >= 55) return;
            foreach (var name in new[] { "Juniper", "Pip", "Wobble", "Doodle" })
            {
                var q = Core(name);
                if (q == null || q == pearl || !Available(q) || !SameFloor(q, pearl) || Math.Abs(q.X - pearl.X) > 450) continue;
                int side = q.X < pearl.X ? -1 : 1;
                float x = pearl.X + side * 44;
                var wa = WorkAreaAt(pearl.X);
                if (x < wa.Left + 30 || x > wa.Right - 30) { side = -side; x = pearl.X + side * 44; }
                q.HabitPhase = 1; q.HabitT = 0;
                SendTo(q, pearl, x, -side, ANGEL);
                Say(q, BubbleArt.Hearts, 40);
                return;
            }
        }

        void SecondAngel(Penguin p, int t)
        {
            if (t == 1) Feel(p, Art.Grin, 200);
            if (t == 130)
            {
                int until = ticks + 1500;
                Place(aAngel, PropArt.AngelW, PropArt.AngelH, p.X, (int)p.Y, delegate { return 1; }, delegate { return ticks < until; }, false, false, 90);
                Witness(3, p.X);
            }
            if (t == 150) Say(p, p.Name == "Wobble" ? BubbleArt.Question : BubbleArt.Star, 45);   // (Wobble isn't sure it worked)
            if (t > 175) EndHabit(p);
        }

        // Mochi's found a fish: a friend smells it too and comes to share... or Ziggy comes and pinches it.
        void FishCompany(Penguin m)
        {
            if (rnd.Next(100) >= 50) return;
            var z = Core("Ziggy");
            if (z != null && rnd.Next(100) < 35 && Available(z) && SameFloor(z, m) && Math.Abs(z.X - m.X) < 600)
            {
                int sz = z.X < m.X ? -1 : 1;
                z.HabitPhase = 0; z.HabitT = 0; z.Buddy = m; z.SlideV = 0;
                SendTo(z, m, m.X + sz * 22, -sz, SNATCH);
                m.Buddy = z; m.HabitPhase = 8; m.HabitT = 0;
                return;
            }
            Penguin best = null;
            foreach (var q in penguins)
            {
                if (q == m || q == z || !(IsCore(q) || IsFrost(q)) || !Available(q) || !SameFloor(q, m) || Math.Abs(q.X - m.X) > 350) continue;
                if (best == null || (Friends(q, m) && !Friends(best, m))
                    || (Friends(q, m) == Friends(best, m) && Math.Abs(q.X - m.X) < Math.Abs(best.X - m.X))) best = q;
            }
            if (best == null) return;
            int side = best.X < m.X ? -1 : 1;
            best.HabitPhase = 0; best.HabitT = 0;
            SendTo(best, m, m.X + side * 30, -side, SHARE);
            Say(best, BubbleArt.Fish, 40);
            m.Buddy = best; m.HabitPhase = 8; m.HabitT = 0;
        }

        // Through the spyglass: Ziggy (a glare each, and he pulls a face back), or you (a salute).
        void Spot(Penguin p, int bit)
        {
            var z = Core("Ziggy");
            if ((p.Timer & 1) == 0 && z != null && SameFloor(z, p) && Math.Abs(z.X - p.X) < 700 && (z.X - p.X) * p.Dir > 0 && Available(z))
            {
                p.Timer |= 1;
                Say(p, BubbleArt.Grr, 50); Feel(p, Art.Grumpy, 120);
                z.State = TEASE; z.Tick = 0; z.Timer = 60; z.BumpCool = 250; z.Dir = p.X >= z.X ? 1 : -1;
                Say(z, BubbleArt.Grr, 45);
                return;
            }
            var cp = Zoom.CursorPos;
            if (Math.Abs(cp.X - p.X) < 500 && (cp.X - p.X) * p.Dir > -20 && cp.Y < p.Y + 10) { p.Timer |= bit; Feel(p, Art.Happy, 60); }
        }

        // Bolt sees the captain set off and falls in behind him.
        void FallIn(Penguin cap)
        {
            var b = Core("Bolt");
            if (b == null || !Available(b) || !SameFloor(b, cap) || Math.Abs(b.X - cap.X) > 350) return;
            StartHabit(b, COURSE); b.HabitPhase = 1; b.Buddy = cap;
            Say(b, BubbleArt.Bang, 35);
        }

        void FirstMate(Penguin p, int t)
        {
            var cap = p.Buddy;
            if (cap == null || cap.State != COURSE || cap.HabitPhase != 0) { p.Buddy = null; EndHabit(p); return; }
            float tx = cap.X - cap.Dir * 30;
            if (Math.Abs(tx - p.X) > 3f)
            {
                p.Dir = tx >= p.X ? 1 : -1;
                Move(p, Math.Min(cap.Speed + 1.3f, Math.Abs(tx - p.X)));
                if (p.State != COURSE) return;
            }
            else p.Dir = cap.Dir;
            if (cap.HabitT == 424) Say(p, BubbleArt.Question, 40);
            if (cap.HabitT == 600) Say(p, BubbleArt.Star, 40);
        }

        // Someone's habit is over and the huddle's still on: come in out of the cold (on the outside, of course).
        void LateToHuddle(Penguin p)
        {
            var h = huddle;
            if (h == null || h.ShakeOff > 0 || h.Timer < 250 || h.Order.Contains(p) || !p.OnFloor || p.Rider != null || p.Base != null) return;
            if (!(IsCore(p) && h.Order.Exists(IsCore)) && !(IsFrost(p) && h.Order.Exists(IsFrost))) return;
            if (h.FromLeft) h.Order.Insert(0, p); else h.Order.Add(p);
            for (int i = 0; i < h.Order.Count; i++)
            {
                var q = h.Order[i];
                q.TargetX = HuddleSlot(h, i);
                q.FaceDir = q.TargetX <= h.Center ? 1 : -1;
            }
            SendTo(p, h, p.TargetX, p.FaceDir, HUDDLE);
            Say(p, BubbleArt.Heart, 40);
        }

        // Wobble walks onto Puddle's ice. Of course he does. (Nobody else minds it.)
        void IceCheck()
        {
            if (ticks >= iceUntil || iceSlipped) return;
            var w = Core("Wobble");
            if (w == null || w.State != WALK || !w.OnFloor || w.Job != null || Math.Abs(w.Y - iceY) > 1 || Math.Abs(w.X - iceX) > 24) return;
            iceSlipped = true;
            w.State = FACEPLANT; w.Timer = 50; w.Tick = 0; Say(w, BubbleArt.Bang, 40);
            Witness(0, w.X);
            var pu = Core("Puddle");
            if (pu == null || !Available(pu) || !SameFloor(pu, w) || Math.Abs(pu.X - w.X) > 400) return;
            pu.Dir = w.X >= pu.X ? 1 : -1;
            if (rnd.Next(3) == 0) { pu.State = CLAP; pu.Tick = 0; pu.Timer = 85; pu.FaceDir = pu.Dir; }   // 10 out of 10
            else { Feel(pu, Art.Grin, 120); Say(pu, BubbleArt.Star, 45); }
        }

        // Up to three for cocoa: Waddles, Mochi and Pearl first, then whoever's nearest. (Next door only if the families get on.)
        int InviteCocoa(Penguin j)
        {
            var near = penguins.FindAll(q => q != j && (IsCore(q) || IsFrost(q)) && Available(q) && SameFloor(q, j) && Math.Abs(q.X - j.X) < 350
                                            && (IsFrost(q) || q.Name == "Waddles" || Friendly()));
            near.Sort((a, b) =>
            {
                int fa = a.Name == "Waddles" || a.Name == "Mochi" || a.Name == "Pearl" ? 0 : 1, fb = b.Name == "Waddles" || b.Name == "Mochi" || b.Name == "Pearl" ? 0 : 1;
                return fa != fb ? fa.CompareTo(fb) : Math.Abs(a.X - j.X).CompareTo(Math.Abs(b.X - j.X));
            });
            int n = 0;
            var wa = WorkAreaAt(j.X);
            foreach (var q in near)
            {
                if (n >= 3 || n >= cocoaLeft) break;
                float x = j.X + j.Dir * (46 + n * 22);
                if (x < wa.Left + 20 || x > wa.Right - 20) x = j.X - j.Dir * (30 + n * 22);
                StartHabit(q, COCOA); q.HabitPhase = 1; q.Buddy = j;
                SendTo(q, j, x, j.X >= x ? 1 : -1, COCOA);
                n++;
            }
            return n;
        }

        // A guest: wait for a mug, sip, sip... (Mochi always comes back for seconds)
        void CocoaGuest(Penguin p, int t)
        {
            var j = p.Buddy;
            if (j == null || (j.State != COCOA && t < 30)) { p.Buddy = null; EndHabit(p); return; }
            if (t == 1) p.Dir = j.X >= p.X ? 1 : -1;
            if (t == 30) { cocoaLeft = Math.Max(0, cocoaLeft - 1); Say(p, BubbleArt.Heart, 40); Feel(p, Art.Happy, 200); }
            if (p.Name == "Mochi")
            {
                if (t == 330) { Say(p, BubbleArt.Question, 45); Feel(p, Art.Bright, 90); }             // ...is there more?
                if (t == 370 && j.State == COCOA) { Say(j, BubbleArt.Heart, 40); Feel(p, Art.Blush, 150); }
                if (t > 500) { Feel(p, Art.Soft, 1800); p.Buddy = null; EndHabit(p); }
                return;
            }
            if (t > 330) { Feel(p, Art.Soft, 1800); p.Buddy = null; EndHabit(p); }                   // warm all the way through, for a while
        }

        // Something worth drawing happened near Doodle: she'll sketch it when she's free (if it's soon).
        void Witness(int subject, float x)
        {
            var d = Core("Doodle");
            if (d == null || d.State == OFF || d.State == HELD || Math.Abs(d.X - x) > 700) return;
            if (sketchWant >= 0 && ticks < sketchUntil && sketchbook.Contains(subject)) return;   // she's already got one in mind
            sketchWant = subject; sketchUntil = ticks + 2400; sketchX = x;
        }

        void TrySketch()
        {
            if (sketchWant < 0) return;
            if (ticks >= sketchUntil) { sketchWant = -1; return; }
            var d = Core("Doodle");
            if (d == null || !Available(d) || !IsFrost(d) || GroupBusy() || GroupDue() || ticks < shooUntil || ticks < sketchNext) return;
            StartHabit(d, SKETCH); d.Timer = sketchWant; d.TargetX = sketchX; sketchNext = ticks + 7200;   // (a breather between sketches: ~4 min)
            sketchWant = -1;
        }

        void StartHabit(Penguin p, int state)
        {
            p.State = state; p.Tick = 0; p.HabitPhase = 0; p.HabitT = 0; p.Timer = 0;
            p.HabitNext = ticks + 7200;                        // about 4 min before their next one (so it stays a treat)
            p.FaceDir = p.Dir; p.HopOff = 0; p.HopV = 0;
        }

        void EndHabit(Penguin p)
        {
            p.State = WALK; p.Tick = 0; p.HabitPhase = 0; p.HabitT = 0; p.HopOff = 0; p.HopV = 0;
            LateToHuddle(p);
        }

        // Pebble's bedtime ritual: find a spot (next to Waddles, if she's about), fluff the pillow, turn round twice... zzz
        void PillowTime(Penguin p)
        {
            var w = Core("Waddles");
            if (w != null && w != p && SameFloor(w, p) && w.Job == null && StandsOnSurface(w) && Math.Abs(w.X - p.X) < 500 && Math.Abs(w.X - p.X) > 40)
            {
                int side = p.X < w.X ? -1 : 1;
                SendTo(p, w, w.X + side * 30, -side, PILLOW);
                return;
            }
            p.State = PILLOW; p.Tick = 0; p.FaceDir = p.Dir;
        }

        // Waddles lends Pip her scarf for a while...
        void TryScarf()
        {
            if (scarfOnPip || ticks - scarfSince < 4000) return;
            var w = Core("Waddles");
            var pip = Little();
            if (w == null || pip == null || !Available(w) || !Available(pip) || !SameFloor(w, pip)) return;
            float dx = Math.Abs(w.X - pip.X);
            if (dx > 600) return;
            int side = w.X < pip.X ? -1 : 1;
            SendTo(w, pip, pip.X + side * 24, -side, SCARF);
            Wait(pip, w, dx);
            Say(w, BubbleArt.Hearts, 50);
        }

        // ...and Pip brings it back.
        void ScarfBack()
        {
            if (!scarfOnPip) return;
            var w = Core("Waddles");
            var pip = Little();
            if (w == null || pip == null || ticks - scarfSince > 7000) { scarfOnPip = false; scarfSince = ticks; return; }   // it found its way home
            if (ticks - scarfSince < 1800 || GroupBusy() || !Available(pip) || !SameFloor(w, pip) || w.Job != null || w.Rider != null) return;
            if (!(w.State == WALK || w.State == LOOK || w.State == IDLE)) return;
            float dx = Math.Abs(w.X - pip.X);
            if (dx > 700) return;
            int side = pip.X < w.X ? -1 : 1;
            SendTo(pip, w, w.X + side * 24, -side, SCARF);
            Wait(w, pip, dx);
        }

        // Waddles does the rounds: a high five (or a hug, for Pebble) for everyone nearby.
        void TryRounds()
        {
            var w = Core("Waddles");
            if (w == null || !Available(w)) return;
            var list = penguins.FindAll(q => q != w && IsCore(q) && SameFloor(q, w) && q.Job == null && q.Rider == null && q.Base == null
                && Math.Abs(q.X - w.X) < 800 && (q.State == WALK || q.State == LOOK || q.State == IDLE || q.State == SLEEP));
            if (list.Count < 2) return;
            var route = new List<Penguin>();
            float x = w.X;
            while (list.Count > 0)
            {   // the nearest one, then the nearest to that one...
                Penguin best = null;
                foreach (var q in list) if (best == null || Math.Abs(q.X - x) < Math.Abs(best.X - x)) best = q;
                route.Add(best); list.Remove(best); x = best.X;
            }
            w.Visits = route;
            Say(w, BubbleArt.Hearts, 60);
            NextVisit(w);
        }

        void NextVisit(Penguin w)
        {
            while (w.Visits != null && w.Visits.Count > 0)
            {
                var q = w.Visits[0];
                w.Visits.RemoveAt(0);
                if (!penguins.Contains(q) || q.Job != null || !SameFloor(q, w) || Math.Abs(q.X - w.X) > 900) continue;
                if (!(q.State == WALK || q.State == LOOK || q.State == IDLE || q.State == SLEEP || q.State == HOLD)) continue;
                int side = w.X < q.X ? -1 : 1;
                float dx = Math.Abs(q.X - w.X);
                var rest = w.Visits;
                SendTo(w, q, q.X + side * 26, -side, VISIT);
                w.Visits = rest;
                if (q.State != SLEEP) Wait(q, w, dx);
                return;
            }
            w.Visits = null;
            w.State = WAVE; w.Timer = 45; w.Tick = 0;                            // that's everyone
            Say(w, BubbleArt.Hearts, 50);
        }

        // Wobble goes to fix up the snowman.
        void TryFixSnowman()
        {
            var s = snow;
            if (s == null || s.Stage != 4 || s.Melting) return;
            var w = penguins.Find(q => q.Me.Accessory == Art.HardHat && IsCore(q));
            if (w == null || !Available(w)) return;
            int fy = FloorAt((int)s.X);
            if (fy == int.MinValue || Math.Abs(fy - (int)w.Y) > 1 || Math.Abs(s.X - w.X) > 800) return;
            int side = w.X < s.X ? -1 : 1;
            SendTo(w, w, s.X + side * 30, -side, REPAIR);
            Say(w, BubbleArt.Wrench, 45);
        }

        // Puddle, after a good slide: a twirl... and ta-da! Her biggest fan applauds.
        void ShowOff(Penguin p)
        {
            p.State = SHOWOFF; p.Tick = 0; p.Timer = 95; p.FaceDir = p.Dir;
            foreach (var q in penguins)
            {
                if (!Family.Admires(q.Name, p.Name) || !Available(q) || !SameFloor(q, p) || Math.Abs(q.X - p.X) > 350) continue;
                q.State = CLAP; q.Tick = 0; q.Timer = 85; q.FaceDir = q.Dir = p.X >= q.X ? 1 : -1;
            }
        }

        bool SleeperNear(Penguin p)
        {
            foreach (var q in penguins)
                if (q != p && (q.State == SLEEP || q.State == BED || q.State == NAPWITH) && SameFloor(q, p) && Math.Abs(q.X - p.X) < 75) return true;
            return false;
        }

        // ---- ice fishing

        const int HoleOff = 24;     // pixels from the penguin's middle to the hole's (matches Art.HoleX)

        // Someone free on the floor sits down to fish right where they are. Pebble and Waddles like it most.
        void TryFishing()
        {
            var pool = new List<Penguin>();
            foreach (var q in penguins)
            {
                if (!IsCore(q) || !Available(q) || q.Rider != null) continue;
                pool.Add(q);
                if (q.Name == "Pebble" || q.Name == "Waddles") pool.Add(q);
            }
            if (pool.Count == 0) return;
            var p = pool[rnd.Next(pool.Count)];
            int y = (int)p.Y;
            for (int k = HoleOff - 14; k <= HoleOff + 14; k += 7)
                if (FloorAt((int)p.X + p.Dir * k) != y) { p.Dir = -p.Dir; break; }    // no flat ice that way: face the other way
            for (int k = HoleOff - 14; k <= HoleOff + 14; k += 7)
                if (FloorAt((int)p.X + p.Dir * k) != y) return;
            p.State = ICEFISH; p.Tick = 0; p.FaceDir = p.Dir;
            p.FishPhase = 0; p.FishT = 0; p.Catches = 0; p.FishNap = false;
            p.Timer = p.Me.Leader ? 260 : 500 + rnd.Next(350);
            p.Hole = new FishHole { Win = new SpriteWindow(SnowArt.HoleW, SnowArt.HoleH, true) };
            p.Hole.Win.Show();

            // the little brother comes to watch (or Waddles does, if it's Pip fishing)
            var fan = p.Me.Small ? Core("Waddles") : Little();
            if (fan != null && fan != p && Available(fan) && SameFloor(fan, p) && Math.Abs(fan.X - p.X) < 500)
            {
                float sx = p.X - p.Dir * 26;
                int fy = FloorAt((int)sx);
                if (fy == y) SendTo(fan, p, sx, p.Dir, FISHWATCH);
            }
        }

        void EndFishing(Penguin p, bool happy)
        {
            CloseHole(p);
            p.FishPhase = 0; p.FishT = 0; p.FishNap = false; p.Tick = 0;
            if (happy) { p.State = DANCE; p.Timer = 45; Say(p, BubbleArt.Note, 40); }    // a good day's fishing
            else p.State = WALK;
        }

        void CloseHole(Penguin p)
        {
            if (p.Hole == null) return;
            p.Hole.Win.Close();
            p.Hole = null;
        }

        void DrawHole(Penguin p)
        {
            var h = p.Hole;
            if (h == null) return;
            int kind = 1, a = 255;
            switch (p.FishPhase)
            {
                case 0: kind = 0; a = Math.Min(255, 40 + p.FishT * 5); break;            // the hole opening up
                case 2: kind = (p.FishT / 4) % 2 == 0 ? 2 : 1; break;                    // splashing
                case 3: kind = 0; break;                                                  // fish out, line in
                default: if (!p.FishNap && (p.FishT / 40) % 3 == 2) kind = 2; break;      // a nibble
            }
            int x = (int)p.X + p.FaceDir * HoleOff - SnowArt.HoleW / 2, y = (int)p.Y - SnowArt.HoleH / 2;
            if (kind != h.Key || x != h.X || y != h.Y || a != h.A)
            {
                h.Win.Draw(screenDC, memDC, holeHbm[kind], x, y, (byte)a);
                h.Key = kind; h.X = x; h.Y = y; h.A = a;
            }
        }

        // Ziggy wanders over to see how his little brother's doing.
        bool TryCheckPip()
        {
            var z = Leader();
            var pip = Little();
            if (z == null || pip == null || !Available(z) || !SameFloor(z, pip) || pip.Job != null || pip.Rider != null || pip.Base != null) return false;
            if (!(pip.State == WALK || pip.State == LOOK || pip.State == IDLE || pip.State == SLEEP)) return false;
            float dx = Math.Abs(z.X - pip.X);
            if (dx < 200 || dx > 1000) return false;                                  // close by already / too far to bother
            int side = z.X < pip.X ? -1 : 1;
            SendTo(z, pip, pip.X + side * 16, -side, CHECKPIP);
            if (pip.State != SLEEP) Wait(pip, z, dx);
            Say(z, BubbleArt.Question, 45);                                      // where's Pip got to?
            return true;
        }

        // Ziggy has his headphones on... Pip sneaks up on him.
        bool TrySneak()
        {
            var z = Leader();
            var pip = Little();
            if (z == null || pip == null || !Available(pip) || !SameFloor(z, pip) || z.Job != null || z.Rider != null || z.Base != null) return false;
            if (!(z.State == LISTEN || z.State == IDLE || z.State == LOOK || (z.State == WALK && z.OnFloor))) return false;   // he stops to put his headphones on
            float dx = Math.Abs(z.X - pip.X);
            if (dx < 50 || dx > 450) return false;
            z.State = LISTEN; z.Tick = 0;
            z.Timer = Math.Max(z.Timer, Math.Min(700, (int)(dx / 0.8f) + 160));
            z.Dir = pip.X < z.X ? 1 : -1;                                        // looking the other way
            Say(z, BubbleArt.Phones, 50);
            pip.State = SNEAK; pip.Tick = 0; pip.Job = z; pip.Timer = 0; pip.Attn = 0;
            return true;
        }

        // Ziggy calls the troops to attention and walks down the line.
        bool TryInspect()
        {
            var z = Leader();
            if (z == null || !Available(z)) return false;
            var troops = penguins.FindAll(q => q != z && IsCore(q) && Available(q) && SameFloor(q, z) && Math.Abs(q.X - z.X) < 700);
            if (troops.Count < 3) return false;
            troops.Sort((a, b) => Math.Abs(a.X - z.X).CompareTo(Math.Abs(b.X - z.X)));
            var wa = WorkAreaAt(z.X);
            float len = 46 + 40 * troops.Count;
            int dir = z.Dir;
            if (z.X + dir * len > wa.Right - 30 || z.X + dir * len < wa.Left + 30) dir = -dir;
            if (z.X + dir * len > wa.Right - 30 || z.X + dir * len < wa.Left + 30) return false;   // no room for a line here
            for (int i = 0; i < troops.Count; i++)
            {
                int fy = FloorAt((int)(z.X + dir * (46 + 40 * i)));
                if (fy == int.MinValue || Math.Abs(fy - (int)z.Y) > 1) return false;
            }
            var ins = new Inspection { Chief = z, Dir = dir };
            for (int i = 0; i < troops.Count; i++)
            {
                var q = troops[i];
                q.Attn = 0;
                SendTo(q, ins, z.X + dir * (46 + 40 * i), -dir, ATTN);
                ins.Line.Add(q);
            }
            z.Job = ins; z.State = INSPECT; z.Tick = 0; z.Dir = dir; z.Attn = 0;
            Say(z, BubbleArt.Bang, 50);                                          // fall in!
            inspect = ins;
            return true;
        }

        void UpdateInspect()
        {
            var ins = inspect;
            if (ins == null) return;
            var z = ins.Chief;
            ins.Line.RemoveAll(q => q.Job != ins);
            if (z.Job != ins || z.State != INSPECT || ins.Line.Count == 0 || GroupBusy() || ++ins.Age > 2400) { EndInspect(); return; }
            ins.T++;
            switch (ins.Phase)
            {
                case 0:   // falling in
                    if (ins.Line.TrueForAll(q => q.State == ATTN) || ins.T > 420)
                    {
                        foreach (var q in ins.Line) if (q.State != ATTN) { q.Job = null; q.State = WALK; q.Tick = 0; }
                        ins.Line.RemoveAll(q => q.Job != ins);
                        if (ins.Line.Count == 0) { EndInspect(); return; }
                        ins.Line.Sort((a, b) => ((a.X - z.X) * ins.Dir).CompareTo((b.X - z.X) * ins.Dir));
                        ins.Todo = new List<Penguin>(ins.Line);
                        ins.Phase = 1; ins.T = 0; ins.Walking = true;
                    }
                    break;
                case 1:   // down the line, one at a time
                {
                    while (ins.Todo.Count > 0 && ins.Todo[0].Job != ins && ins.Walking) ins.Todo.RemoveAt(0);
                    if (ins.Todo.Count == 0) { ins.Phase = 2; ins.T = 0; z.Attn = 0; z.Dir = -ins.Dir; Say(z, BubbleArt.Bang, 45); break; }   // dismissed!
                    var q = ins.Todo[0];
                    if (ins.Walking)
                    {
                        float gx = q.X - ins.Dir * 22 - z.X;
                        if (Math.Abs(gx) > 1.5f) { z.Dir = gx > 0 ? 1 : -1; Move(z, Math.Min(Math.Abs(gx), 1.3f)); ins.T = 0; break; }
                        ins.Walking = false; ins.T = 0; z.Dir = ins.Dir;
                    }
                    InspectOne(ins, z, q);
                    if (ins.T >= 60) { if (q.Job == ins) q.Attn = 0; z.Attn = 0; ins.Todo.RemoveAt(0); ins.Walking = true; ins.T = 0; }
                    break;
                }
                case 2:   // dismissed: a happy hop, and off they go
                    if (ins.T == 18) foreach (var q in ins.Line) q.HopV = -3.5f;
                    if (ins.T >= 50) EndInspect();
                    break;
            }
        }

        // How each of them stands up to inspection.
        void InspectOne(Inspection ins, Penguin z, Penguin q)
        {
            int t = ins.T;
            if (t == 1) z.Attn = 1;                                              // a salute
            if (q.Job != ins) return;
            if (q.Name == "Pebble")
            {   // asleep on his feet... !! awake, sir
                if (t == 1) { q.Attn = 2; Say(q, BubbleArt.Zzz, 40); }
                if (t == 28) { z.Attn = 0; Say(z, BubbleArt.Bang, 30); }
                if (t == 34) { q.Attn = 1; q.HopV = -3f; Say(q, BubbleArt.Bang, 30); }
            }
            else if (q.Me.Accessory == Art.HardHat)
            {   // a smart salute... and over he goes
                if (t == 8) q.Attn = 1;
                if (t == 26 && rnd.Next(100) < 60)
                {
                    q.Job = null; q.Attn = 0; q.State = FACEPLANT; q.Timer = 45; q.Tick = 0;
                    Say(q, BubbleArt.Bang, 40); Say(z, BubbleArt.Question, 35);
                }
                else if (t == 44) Say(z, BubbleArt.Note, 30);
            }
            else if (q.Me.Small)
            {   // the littlest soldier
                if (t == 6) { q.Attn = 1; q.HopV = -3.2f; }
                if (t == 40) Say(z, BubbleArt.Heart, 40);
            }
            else if (q.Me.SlideMin >= 7f)
            {   // strikes a pose instead
                if (t == 10) { q.Attn = 3; Say(q, BubbleArt.Star, 40); }
                if (t == 40) Say(z, BubbleArt.Question, 35);
            }
            else if (q.Name == "Waddles")
            {   // can't help waving
                if (t == 10) { q.Attn = 4; Say(q, BubbleArt.Hearts, 40); }
                if (t == 44) Say(z, BubbleArt.Note, 30);
            }
            else
            {
                if (t == 8) q.Attn = 1;
                if (t == 44) Say(z, BubbleArt.Note, 30);
            }
        }

        void EndInspect()
        {
            var ins = inspect;
            if (ins == null) return;
            inspect = null;
            bool done = ins.Phase == 2;
            foreach (var q in ins.Line)
            {
                if (q.Job != ins) continue;
                q.Job = null; q.Attn = 0; q.HopOff = 0; q.HopV = 0; q.Tick = 0;
                if (done) { q.State = DANCE; q.Timer = 35; Say(q, BubbleArt.Note, 35); }
                else q.State = WALK;
            }
            var z = ins.Chief;
            if (z.Job == ins)
            {
                z.Job = null; z.Attn = 0; z.Tick = 0;
                if (done) { z.State = DANCE; z.Timer = 50; Say(z, BubbleArt.Note, 40); }
                else z.State = WALK;
            }
        }

        // ---- dancing to your music

        bool CanGroove(Penguin p)
        {
            return p.Job == null && p.Base == null && p.Rider == null && p.HopOff == 0 && StandsOnSurface(p)
                && (p.State == WALK || p.State == LOOK || p.State == WAVE || p.State == CURIOUS);
        }

        void SenseMusic()
        {
            float v = AudioMeter.Level(ticks);
            loud[loudI] = v > 0.02f; loudI = (loudI + 1) % loud.Length;
            int n = 0;
            foreach (bool b in loud) if (b) n++;
            loudCount = n;
            if (v > 0.02f) lastLoudTick = ticks;
            if (!music && n >= 70 && movie == null && !videoFg && !GroupBusy() && !StillBusy() && ticks >= shooUntil) StartMusic();   // sound for most of ~3 s
            else if (music && (n <= 10 || movie != null)) StopMusic();                               // ~2.5 s of quiet

            bool beat = v > 0.04f && v > slowLevel * 1.3f && ticks - lastBeat >= 8;
            slowLevel = slowLevel * 0.96f + v * 0.04f;
            if (music && !beat && ticks - lastBeat > 22) beat = true;                                 // keep the groove going in quiet bits
            if (beat) { lastBeat = ticks; if (music) OnBeat(v); }

            if (music && ticks % 15 == 0)
            {   // anyone free joins in; Ziggy takes the decks
                foreach (var q in penguins) if (CanGroove(q)) { q.State = GROOVE; q.Tick = 0; }
                if (dj == null || dj.State != GROOVE) dj = penguins.Find(q => q.Me.Leader && q.State == GROOVE);
            }
            if (music && ticks % 90 == 45)
            {
                var g = penguins.FindAll(q => q.State == GROOVE);
                if (g.Count > 0) Say(g[rnd.Next(g.Count)], BubbleArt.Note, 45);
            }
        }

        void StartMusic()
        {
            music = true; dj = null;
            foreach (var q in penguins) if (CanGroove(q)) { q.State = GROOVE; q.Tick = 0; Say(q, BubbleArt.Note, 40); }
            dj = penguins.Find(q => q.Me.Leader && q.State == GROOVE);
        }

        void StopMusic()
        {
            music = false; dj = null;
            var g = penguins.FindAll(q => q.State == GROOVE);
            foreach (var q in g) { q.State = LOOK; q.Timer = 30 + rnd.Next(30); q.Tick = 0; q.HopOff = 0; q.HopV = 0; }
            if (g.Count > 0) Say(g[rnd.Next(g.Count)], BubbleArt.Heart, 50);
        }

        void OnBeat(float v)
        {
            grooveBeat++;
            float lift = 1f + Math.Min(1f, v * 1.6f) * 2.2f;                                          // louder = bigger bounces
            foreach (var p in penguins)
            {
                if (p.State != GROOVE || p == dj || p.HopOff != 0 || p.Name == "Pebble") continue;
                if (p.Name == "Wobble" && rnd.Next(90) == 0)
                {   // danced a bit too hard
                    p.State = FACEPLANT; p.Timer = 50; p.Tick = 0;
                    Say(p, BubbleArt.Bang, 40);
                    continue;
                }
                p.HopV = -lift * (p.Me.Small ? 1.25f : 1f);
            }
        }

        // ---- movie time

        static readonly string[] Players = {
            "vlc", "mpc-hc", "mpc-hc64", "mpc-be", "mpc-be64", "potplayer", "potplayer64", "potplayermini", "potplayermini64",
            "wmplayer", "mpv", "smplayer", "kmplayer", "gom", "video.ui", "microsoft.media.player", "plex", "kodi", "stremio" };

        static readonly string[] Browsers = {
            "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc", "zen", "librewolf", "waterfox", "floorp", "chromium" };
        static readonly string[] VideoSites = {
            "YouTube", "Netflix", "Twitch", "Disney+", "Prime Video", "Crunchyroll", "Hulu", "Vimeo", "bilibili", "Dailymotion" };

        static string TitleOf(IntPtr h)
        {
            var sb = new StringBuilder(256);
            Native.GetWindowText(h, sb, 256);
            return sb.ToString();
        }

        // A browser showing a video site. Only the active tab's title is checked, for these site names.
        bool IsVideoSite(IntPtr h)
        {
            if (Array.IndexOf(Browsers, ProcessOf(h)) < 0) return false;
            string t = TitleOf(h);
            if (t.IndexOf("YouTube Music", StringComparison.OrdinalIgnoreCase) >= 0) return false;   // that's music: dance!
            foreach (var site in VideoSites)
                if (t.IndexOf(site, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        string ProcessOf(IntPtr h)
        {
            uint pid;
            Native.GetWindowThreadProcessId(h, out pid);
            string n;
            if (procNames.TryGetValue(pid, out n)) return n;
            try { n = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName.ToLowerInvariant(); }
            catch { n = ""; }
            if (procNames.Count > 200) procNames.Clear();
            procNames[pid] = n;
            return n;
        }

        // Only the app's name (and, for Store apps, the window title) is looked at.
        bool IsMediaPlayer(IntPtr h)
        {
            string n = ProcessOf(h);
            if (Array.IndexOf(Players, n) >= 0) return true;
            if (n == "applicationframehost")
            {
                string t = TitleOf(h);
                return t.Contains("Media Player") || t.Contains("Movies & TV") || t.Contains("Films & TV");
            }
            return false;
        }

        void SenseMedia()
        {
            var fg = Native.GetForegroundWindow();
            Rectangle r;
            if (fg == IntPtr.Zero || !GetRect(fg, out r) || r.Width < 200 || r.Height < 150) { videoFg = false; return; }
            bool player = IsMediaPlayer(fg), site = !player && IsVideoSite(fg);
            videoFg = player || site;
            var m = movie;
            if (m != null)
            {   // still watching? (same window, and for a browser still on the video site)
                if (fg == m.Win && (!m.Browser || site)) m.LastSeen = ticks;
                if (m.Browser && MediaSessions.Playing(ProcessOf(m.Win))) lastPlayingTick = ticks;
                return;
            }
            if (GroupBusy() || StillBusy() || ticks < movieCool || ticks < shooUntil) return;
            if (player) StartMovie(fg, r, false);
            else if (site && (MediaSessions.Playing(ProcessOf(fg)) || loudCount >= 45))
            {   // a video's actually playing (muted or not)
                lastPlayingTick = ticks;
                StartMovie(fg, r, true);
            }
        }

        void StartMovie(IntPtr h, Rectangle r, bool browser)
        {
            var crew = PickGroup(12);
            if (crew == null) return;
            if (music) StopMusic();
            var order = PipInMiddle(crew);
            var z = order.Find(q => q.Me.Leader);
            var pip = order.Find(q => q.Me.Small);
            if (z != null && pip != null) { order.Remove(z); order.Insert(order.IndexOf(pip) + 1, z); }   // big brother next to Pip
            float c = r.Left + r.Width / 2f;
            var wa = WorkAreaAt(c);
            float half = (order.Count - 1) * 12f;
            c = Clamp(c, wa.Left + half + 40, wa.Right - half - 40);
            var m = new Movie { Crew = order, Win = h, LastSeen = ticks, Browser = browser };
            for (int i = 0; i < order.Count; i++)
            {
                order[i].Dozing = false;
                float x = c - half + i * 24;
                SendTo(order[i], m, x, x <= c ? 1 : -1, MOVIE);
            }
            Say(order[0], BubbleArt.Bang, 50);                                                       // ooh, a movie!
            movie = m;
        }

        void UpdateMovie()
        {
            var m = movie;
            if (m == null) return;
            m.Crew.RemoveAll(q => q.Job != m);
            m.Age++;
            Rectangle r;
            bool paused = m.Browser && ticks - lastLoudTick > 900 && ticks - lastPlayingTick > 900;   // paused / finished for ~30 s
            if (m.Crew.Count == 0 || !GetRect(m.Win, out r) || ticks - m.LastSeen > 300 || m.Age > 7200 || paused) { EndMovie(); return; }
            if (m.Age % 170 == 0)
            {   // reacting to the film
                var q = m.Crew[rnd.Next(m.Crew.Count)];
                if (q.State == MOVIE && !q.Dozing)
                    switch (rnd.Next(4))
                    {
                        case 0: Say(q, BubbleArt.Bang, 45); q.HopV = -3.5f; break;                 // whoa!
                        case 1: Say(q, BubbleArt.Heart, 45); break;
                        case 2: Say(q, BubbleArt.Question, 40); break;
                        default: Say(q, BubbleArt.Note, 40); break;
                    }
            }
            if (m.Age == 1500)
            {   // Pebble never makes it to the end
                var pb = m.Crew.Find(q => q.Name == "Pebble" && q.State == MOVIE);
                if (pb != null) { pb.Dozing = true; Say(pb, BubbleArt.Zzz, 70); }
            }
        }

        void EndMovie()
        {
            var m = movie;
            if (m == null) return;
            movie = null;
            movieCool = ticks + 3600;                                                                  // ~2 minutes before the next showing
            foreach (var q in m.Crew)
            {
                bool dozed = q.Dozing;
                q.Dozing = false; q.HopOff = 0; q.HopV = 0;
                if (q.Job != m) continue;
                q.Job = null; q.Tick = 0;
                if (dozed) { q.State = YAWN; q.Timer = 60; }
                else { q.State = LOOK; q.Timer = 30 + rnd.Next(30); if (rnd.Next(2) == 0) Say(q, BubbleArt.Heart, 40); }
            }
        }

        // ---- a new window: someone wanders over to have a look

        void CheckNewWindows()
        {
            var fresh = new List<WinInfo>();
            foreach (var w in wins) if (!knownWins.Contains(w.H)) fresh.Add(w);
            knownWins.Clear();
            foreach (var w in wins) knownWins.Add(w.H);
            if (ticks < 60 || fresh.Count == 0 || fresh.Count > 2) return;                           // first look round / switching desktops
            if (GroupBusy() || music || ticks - lastPeek < 450 || ticks < shooUntil) return;
            var nw = fresh[0];
            uint pid;
            Native.GetWindowThreadProcessId(nw.H, out pid);
            if (pid == myPid) return;
            float cx = nw.R.Left + nw.R.Width / 2f;
            Penguin best = null;
            float bd = 900;
            foreach (var p in penguins)
            {
                if (!Available(p)) continue;
                float d = Math.Abs(p.X - cx);
                if (d < bd) { bd = d; best = p; }
            }
            if (best == null) return;
            var wa = WorkAreaAt(cx);
            bool fromLeft = best.X < cx;
            float x = fromLeft ? nw.R.Left - 20 : nw.R.Right + 20;
            if (x < wa.Left + 30 || x > wa.Right - 30) x = fromLeft ? nw.R.Left + 40 : nw.R.Right - 40;
            x = Clamp(x, wa.Left + 30, wa.Right - 30);
            int fy = FloorAt((int)x);
            if (fy == int.MinValue || Math.Abs(fy - (int)best.Y) > 1) return;                        // only strolls over along the floor
            lastPeek = ticks;
            SendTo(best, peekJob, x, x < cx ? 1 : -1, PEEK);
        }

        // ---- screenshot: everyone poses

        void Pose()
        {
            if (ticks - lastPose < 60) return;
            lastPose = ticks;
            foreach (var p in penguins)
            {
                bool free = p.Job == null && p.Base == null && p.Rider == null && p.HopOff == 0 && StandsOnSurface(p)
                    && (p.State == WALK || p.State == LOOK || p.State == CURIOUS || p.State == WATCH || p.State == SWAY
                        || p.State == WAVE || p.State == DANCE || p.State == GROOVE);
                if (!free) continue;
                p.State = POSE; p.Tick = 0; p.Timer = 75; p.HopV = 0;
                p.PoseKind = p.Me.Small ? 1 : rnd.Next(2);
                if (rnd.Next(3) == 0) Say(p, BubbleArt.Heart, 45);
            }
        }

        // ---- bedtime

        void StartBedtime(bool idle)
        {
            if (GroupBusy() || ticks < shooUntil) return;
            // whoever's off in a pair scene of their own comes to bed too (otherwise they'd be left out of it)
            Func<Penguin, bool> ours = delegate (Penguin q) { return frostTurn ? IsFrost(q) : IsCore(q); };
            foreach (var m in meetings.ToArray()) if (m.Kind != Picnic && (ours(m.A) || ours(m.B))) EndMeeting(m);
            foreach (var q in penguins) if (q.Job == pairJob && ours(q)) { q.Job = null; q.State = LOOK; q.Timer = 30; q.Tick = 0; }
            var crew = PickGroup(12);
            if (crew == null) return;
            var order = PipInMiddle(crew);
            var z = order.Find(IsHead);
            var kind = order.Find(IsMum);
            var pip = order.Find(q => q.Me.Small);
            if (z != null) { order.Remove(z); order.Add(z); }                           // Ziggy on the end, keeping watch
            if (kind != null && pip != null) { order.Remove(kind); order.Insert(order.IndexOf(pip) + 1, kind); }   // Waddles next to Pip
            var wa = WorkAreaAt(crew[0].X);
            float half = (order.Count - 1) * 14f;
            float c = TurfX(Clamp(crew[0].X, wa.Left + half + 60, wa.Right - half - 60), half + 20, crew);
            var bt = new Bedtime { Crew = order, Idle = idle, Start = ticks, Frost = !order.Exists(q => q.Name == "Waddles"), C = c, Half = half };
            for (int i = 0; i < order.Count; i++)
            {
                var q = order[i];
                float x = c - half + i * 28;
                int next = q == z ? BEDGUARD : (q == kind && pip != null) ? TUCK : BED;
                int face = q == kind && pip != null ? (pip.X <= x ? -1 : 1) : (x <= c ? 1 : -1);
                SendTo(q, bt, x, q == kind && pip != null ? -1 : face, next);
            }
            Say(order[0], BubbleArt.Zzz, 60);
            bedtime = bt;
            if (!idle) lastNightBed = ticks;
        }

        void UpdateBedtime()
        {
            var bt = bedtime;
            if (bt == null) return;
            bt.Crew.RemoveAll(q => q.Job != bt);
            if (bt.Crew.Count == 0) { CloseCover(bt); bedtime = null; return; }
            BedCover(bt);
            if (bt.Idle ? idleMs < 1500 : ticks - bt.Start > 5400) EndBedtime(true);    // you're back / three minutes is enough
        }

        void EndBedtime(bool waveAfter)
        {
            var bt = bedtime;
            if (bt == null) return;
            bedtime = null;
            CloseCover(bt);
            foreach (var q in bt.Crew)
                if (q.Job == bt) { q.Job = null; q.Tick = 0; q.State = YAWN; q.Timer = 55 + rnd.Next(30); q.WaveAfter = waveAfter; }
        }

        // A blanket over them once they're all lying down: the family's red one with fish on it (Waddles tucks it in),
        // or the Floppers' patchwork quilt (Juniper knitted it).
        void BedCover(Bedtime bt)
        {
            bt.T++;
            if (bt.Floor == int.MinValue)
            {
                int fy = FloorAt((int)bt.C);
                if (fy == int.MinValue) return;
                bt.Floor = fy;
            }
            int w = (int)(bt.Half * 2 + 30), h = PropArt.QuiltH;
            if (bt.Pics == null)
            {
                bt.Pics = new IntPtr[1];
                using (var b = PropArt.Make(w, h, delegate (Graphics g) { if (bt.Frost) PropArt.Quilt(g, w); else PropArt.Blanket(g, w); }))
                    bt.Pics[0] = Art.ToHBitmap(b);
                bt.Cover = new SpriteWindow(w, h, true);
            }
            if (bt.Stage < 0)
            {
                if (bt.T > 60 && (bt.T > 400 || bt.Crew.TrueForAll(q => q.State == BED || q.State == BEDGUARD)))
                {
                    bt.Stage = 0;
                    bt.Cover.Show();
                    var who = bt.Crew.Find(q => q.Name == (bt.Frost ? "Juniper" : "Waddles"));
                    if (who != null) Say(who, BubbleArt.Heart, 50);
                }
                else return;
            }
            if (bt.Shown != bt.Stage || ticks % 30 == 0)
            {
                bt.Shown = bt.Stage;
                bt.Cover.Draw(screenDC, memDC, bt.Pics[0], (int)bt.C - w / 2, bt.Floor - h + 1);
                if (ticks % 60 == 0) Native.SetWindowPos(bt.Cover.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0013);   // over them
            }
        }

        void CloseCover(Bedtime bt)
        {
            if (bt.Cover != null) { bt.Cover.Close(); bt.Cover = null; }
            if (bt.Pics != null) { foreach (var h in bt.Pics) Native.DeleteObject(h); bt.Pics = null; }
        }

        // ---- welcome back

        // Someone just dropped back in: the family waves, and the nearest one runs over to say hi.
        void Welcome(Penguin p)
        {
            if (GroupBusy() || ticks < lastWelcome + 90 || !IsCore(p)) return;
            lastWelcome = ticks;
            Penguin runner = null;
            float best = 600;
            foreach (var q in penguins)
            {
                if (q == p || !IsCore(q) || !Free(q) || Math.Abs(q.Y - p.Y) > 1 || Math.Abs(q.X - p.X) > 600) continue;
                q.State = WAVE; q.Timer = 45; q.Tick = 0; q.Dir = p.X >= q.X ? 1 : -1;
                Say(q, rnd.Next(2) == 0 ? BubbleArt.Heart : BubbleArt.Note, 45);
                float d = Math.Abs(q.X - p.X) - (Friends(q, p) ? 200 : 0);           // a friend, if one's around
                if (d < best) { best = d; runner = q; }
            }
            if (runner != null)
            {
                int side = runner.X < p.X ? -1 : 1;
                SendTo(runner, p, p.X + side * 28, -side, HELP);                      // HELP on arrival = a hello hug
            }
        }

        // You're back at your computer after a while: everyone turns and waves.
        void WelcomeUser()
        {
            if (bedtime != null || fBedtime != null)
            {   // they wake up and wave after a yawn
                EndBedtime(true);
                FrostSide(delegate { EndBedtime(true); });
                return;
            }                       // they wake up and wave after a yawn
            if (GroupBusy()) return;
            int cx = Zoom.CursorPos.X;
            foreach (var q in penguins)
            {
                if (!IsCore(q) || !Free(q)) continue;
                q.State = WAVE; q.Timer = 50 + rnd.Next(25); q.Tick = 0; q.Dir = cx >= q.X ? 1 : -1;
                Say(q, rnd.Next(2) == 0 ? BubbleArt.Heart : BubbleArt.Note, 50);
            }
        }

        // Pip tries to lead a parade like Ziggy. Only Waddles, out of kindness, falls in.
        void TryPipParade()
        {
            var pip = Little();
            if (pip == null || !Available(pip) || GroupBusy() || ticks < shooUntil) return;
            var pr = new Parade { Leader = pip, Kid = true, Timer = 260 + rnd.Next(120) };
            var kind = penguins.Find(q => q.Name == "Waddles" && Available(q) && Math.Abs(q.Y - pip.Y) <= 1 && Math.Abs(q.X - pip.X) < 600);
            if (kind != null) pr.Line.Add(kind);
            pip.Job = pr; pip.State = WALK; pip.Tick = 0;
            Say(pip, BubbleArt.Bang, 60);
            if (kind != null) { kind.Job = pr; kind.State = FOLLOW; kind.Tick = 0; Say(kind, BubbleArt.Heart, 50); }
            foreach (var q in penguins)
                if (q != pip && q != kind && IsCore(q) && Available(q) && Math.Abs(q.X - pip.X) < 400) Say(q, BubbleArt.Question, 45);   // "...huh?"
            parade = pr;
        }

        // Ziggy shows Pip how to belly-slide. Pip copies... and faceplants. Ziggy helps it up.
        bool TrySlideLesson()
        {
            var big = penguins.Find(q => q.Me.Leader);
            var pip = Little();
            if (big == null || pip == null || !Available(big) || !Available(pip)) return false;
            if (Math.Abs(big.Y - pip.Y) > 1 || Math.Abs(big.X - pip.X) > 150) return false;
            big.State = SLIDE; big.Tick = 0; big.SlideV = 6f;
            Say(big, BubbleArt.Note, 45);
            pip.State = LOOK; pip.Timer = 35; pip.Tick = 0; pip.Dir = big.X >= pip.X ? 1 : -1;
            pip.PendingSlide = true; pip.SlideDir = big.Dir; pip.SlideFail = true;
            return true;
        }

        // Pip is asleep: Ziggy comes and stands guard beside it.
        void TryGuard()
        {
            var big = penguins.Find(q => q.Me.Leader);
            var pip = Little();
            if (big == null || pip == null || pip.State != SLEEP || !pip.OnFloor || !Available(big)) return;
            if (Math.Abs(big.Y - pip.Y) > 1 || Math.Abs(big.X - pip.X) > 500 || penguins.Exists(q => q.Job == pip)) return;
            int side = big.X < pip.X ? -1 : 1;
            SendTo(big, pip, pip.X + side * 30, -side, GUARD);
        }

        // Petting someone for a while: its rival comes over, jealous.
        void Jealous(Penguin pet)
        {
            if (!pet.OnFloor) return;
            foreach (var r in penguins)
            {
                if (!Rivals(r, pet) || !Available(r) || Math.Abs(r.Y - pet.Y) > 1 || Math.Abs(r.X - pet.X) > 500) continue;
                int side = r.X < pet.X ? -1 : 1;
                SendTo(r, pet, pet.X + side * 34, -side, JEALOUS);
                Say(r, BubbleArt.Grr, 50);
                return;
            }
        }

        // You flung someone: its friends won't forget it in a hurry. Its rivals think it's hilarious.
        void OnFlung(Penguin p)
        {
            foreach (var q in penguins)
            {
                if (q == p || !IsCore(q) || Math.Abs(q.X - p.X) > 700) continue;
                if (Friends(q, p)) { q.GlareUntil = ticks + 900; Say(q, BubbleArt.Grr, 50); }
                else if (Family.AreRivals(q.Name, p.Name)) Say(q, BubbleArt.Bang, 45);   // still family: "!"
            }
        }

        // Ziggy gives Pip a piggyback ride when they're close together.
        bool TryPiggyback()
        {
            var big = penguins.Find(q => q.Me.Leader);
            var pip = Little();
            if (big == null || pip == null || !Available(big) || !Available(pip) || big.Rider != null) return false;
            if (Math.Abs(big.Y - pip.Y) > 1 || Math.Abs(big.X - pip.X) > 160) return false;
            pip.State = HOPUP; pip.Tick = 0; pip.HopOnto = big;
            pip.HopFromX = pip.X; pip.HopFromY = pip.Y;
            pip.OnFloor = false; pip.Surf = IntPtr.Zero;
            pip.RideFor = 350 + rnd.Next(300);
            Say(pip, BubbleArt.Heart, 50);
            Say(big, BubbleArt.Note, 50);
            return true;
        }

        // Someone fell flat: for Pip, the nearest free big sibling (Ziggy first) comes to help it up;
        // for the others, a nearby friend comes over to comfort them.
        void CallForHelp(Penguin pip)
        {
            Penguin helper = null;
            float best = 350;
            foreach (var q in penguins)
            {
                if (q == pip || !IsCore(q) || !Free(q) || Math.Abs(q.Y - pip.Y) > 1) continue;
                if (!pip.Me.Small && !Friends(q, pip)) continue;              // grown-ups get comforted by their friends
                float d = Math.Abs(q.X - pip.X) - (q.Me.Leader ? 120 : 0);
                if (d < best) { best = d; helper = q; }
            }
            if (helper == null) return;
            int side = helper.X < pip.X ? -1 : 1;
            SendTo(helper, pip, pip.X + side * 26, -side, HELP);
            pip.HelpedBy = helper;
            Say(helper, BubbleArt.Bang, 40);
        }

        // A group hug just because: everyone piles in around Waddles.
        void StartGroupHug()
        {
            if (GroupBusy() || ticks < shooUntil) return;
            var center = penguins.Find(q => q.Name == (frostTurn ? "Juniper" : "Waddles") && Recruitable(q)) ?? penguins.Find(Recruitable);
            if (center != null) StartHug(center, true);
        }

        void StartHug(Penguin center, bool auto = false)
        {
            if (IsFrost(center) && !Friendly() && !frostTurn) return;      // the family only piles onto the neighbours once they're friends
            foreach (var q in penguins)   // the jealous one is welcome too
                if (q.Job == center && (q.State == JEALOUS || (q.State == GOTO && q.NextState == JEALOUS))) { q.Job = null; q.State = WALK; q.Tick = 0; }
            var group = PickGroup(8, center, true);
            if (group == null) return;
            var h = new Hug { Center = center, Crew = group.GetRange(1, group.Count - 1) };
            h.Crew.Sort((a, b) => (Friends(b, center) ? 1 : 0).CompareTo(Friends(a, center) ? 1 : 0));   // friends cuddle closest
            center.Job = h;
            float cx = center.X;
            if (auto) { var wa = WorkAreaAt(center.X); cx = TurfX(Clamp(center.X, wa.Left + 120, wa.Right - 120), group.Count * 13 + 30, group); }   // room on both sides
            int slot = 0;
            foreach (var p in h.Crew)
            {   // huddle in close on both sides, facing the middle
                slot++;
                int side = slot % 2 == 1 ? -1 : 1, rank = (slot + 1) / 2;
                p.HugNap = false; p.Wobbly = false;
                SendTo(p, h, cx + side * (25 + (rank - 1) * 24), -side, HUG);
                Say(p, BubbleArt.Heart, 50);
            }
            if (auto)
            {   // the one in the middle stays put (or flies down to the floor) and hugs too
                h.Auto = true;
                SendTo(center, h, cx, center.Dir, HUG);
                Say(center, BubbleArt.Hearts, 60);
            }
            hug = h;
        }

        void UpdateHug()
        {
            var h = hug;
            if (h == null) return;
            bool going = h.Auto ? h.Center.Job == h && h.T < 700 : h.Center.State == PET && h.Center.Job == h;
            if (!going) { EndHug(); return; }                                    // you stopped petting / it's been a good long hug
            h.Crew.RemoveAll(q => q.Job != h);
            h.T++;
            if (h.Squeeze > 0) h.Squeeze--;
            var inHug = h.Crew.FindAll(q => q.State == HUG);
            if (h.Auto && h.Center.State == HUG) inHug.Add(h.Center);
            if (h.T % 45 == 0 && inHug.Count > 0)
            {
                var q = inHug[rnd.Next(inHug.Count)];
                if (!q.HugNap) Say(q, q.Name == "Waddles" ? BubbleArt.Hearts : BubbleArt.Heart, 40);
            }
            if (h.T % 100 == 60 && inHug.Count >= 2)
            {   // squeeeeze! and little hearts float up
                h.Squeeze = 16;
                foreach (var q in inHug) q.Wobbly = q.Me.Accessory == Art.HardHat && rnd.Next(100) < 35;
                for (int i = 0; i < 3; i++)
                {
                    var q = inHug[rnd.Next(inHug.Count)];
                    SpawnHeart(q.X + rnd.Next(-8, 9), q.Y - HeadOf(q) - 6);
                }
                Say(h.Center, BubbleArt.Hearts, 45);
            }
            if (h.T == 230)
                foreach (var q in inHug)
                    if (q.Name == "Pebble") { q.HugNap = true; Say(q, BubbleArt.Zzz, 60); }   // so cosy... zzz
            if (h.T % 300 == 150)
            {
                var z = inHug.Find(q => q.Me.Leader);
                if (z != null) Say(z, BubbleArt.Note, 35);                                  // "ok, ok!"
            }
        }

        void SpawnHeart(float x, float y) { SpawnFloaty(rnd.Next(2), x, y, 0, -0.75f, 0, 85, 18); }

        void SpawnFloaty(int kind, float x, float y, float vx, float vy, float grav, int life, int cap)
        {
            if (floaties.Count >= cap) return;
            var f = new Floaty { X0 = x, Y = y, Vx = vx, Vy = vy, Grav = grav, Max = life, Kind = kind,
                                 Phase = (float)(rnd.NextDouble() * Math.PI * 2) };
            f.Win = new SpriteWindow(FloatW, FloatH, true);
            f.Win.Show();
            floaties.Add(f);
        }

        void UpdateFloaties()
        {
            for (int i = floaties.Count - 1; i >= 0; i--)
            {
                var f = floaties[i];
                if (++f.Life >= f.Max) { f.Win.Close(); floaties.RemoveAt(i); continue; }
                f.X0 += f.Vx; f.Y += f.Vy; f.Vy += f.Grav;
                bool flake = f.Kind == 2;
                double wob = f.Kind == 3 ? 0 : Math.Sin(f.Life * (flake ? 0.05f : 0.12f) + f.Phase) * (flake ? 7 : 5);
                int x = (int)(f.X0 + wob) - FloatW / 2;
                int left = f.Max - f.Life;
                int a = f.Kind == 3 ? left * 170 / f.Max                                 // breath just melts away
                      : left < 25 ? left * 255 / 25 : flake && f.Life < 10 ? f.Life * 25 : 255;
                f.Win.Draw(screenDC, memDC, floatHbm[f.Kind], x, (int)f.Y - FloatH / 2, (byte)a);
            }
        }

        void ClearFloaties()
        {
            foreach (var f in floaties) f.Win.Close();
            floaties.Clear();
        }

        void EndHug()
        {
            var h = hug;
            if (h == null) return;
            hug = null;
            bool centerIn = h.Auto && h.Center.Job == h;
            if (h.Center.Job == h) h.Center.Job = null;
            var huggers = new List<Penguin>(h.Crew) { h.Center };
            for (int i = 0; i < huggers.Count; i++)
                for (int j = i + 1; j < huggers.Count; j++)
                    if (Family.AreRivals(huggers[i].Name, huggers[j].Name)) MakeTruce(huggers[i], huggers[j], 3000);   // hugged it out
            bool real = h.T > 40;                                   // it got going: finish with a cheer and a burst of hearts
            var all = new List<Penguin>(h.Crew);
            if (centerIn) { all.Add(h.Center); h.Center.Job = h; }
            foreach (var p in all)
            {
                if (p.Job != h) continue;
                p.Job = null; p.Tick = 0; p.Wobbly = false; p.HopOff = 0; p.HopV = 0;
                if (p.HugNap) { p.HugNap = false; p.State = SLEEP; p.Timer = 200 + rnd.Next(150); continue; }   // Pebble sleeps right through it
                if (real && p.State == HUG)
                {
                    p.State = CLAP; p.Timer = 55; p.FaceDir = p.Dir = h.Center.X >= p.X ? 1 : -1;     // yay!
                    if (rnd.Next(2) == 0) SpawnHeart(p.X, p.Y - HeadOf(p) - 6);
                }
                else { p.State = LOOK; p.Timer = 30 + rnd.Next(30); }
                Say(p, BubbleArt.Heart, 45);
            }
            if (real) SpawnHeart(h.Center.X, h.Center.Y - HeadOf(h.Center) - 8);
        }

        // ---- parade

        // Ziggy shouts "!" and everyone free on the same stretch of floor falls in line behind.
        void StartParade()
        {
            if (GroupBusy() || ticks < shooUntil) return;
            var lead = penguins.Find(q => IsHead(q) && IsFrost(q) == frostTurn && q.State != HELD && q.State != OFF);
            if (lead == null) return;
            var group = PickGroup(12, lead);
            if (group == null) return;
            var line = group.GetRange(1, group.Count - 1);                     // nearest at the front
            var pip = line.Find(q => q.Me.TagAlong);
            if (pip != null) { line.Remove(pip); line.Add(pip); }              // little brother trails at the back
            var pr = new Parade { Leader = lead, Line = line, Timer = 550 + rnd.Next(250) };
            parade = pr;
            if (Available(lead)) { lead.Job = pr; lead.State = WALK; lead.Tick = 0; }
            else
            {   // Ziggy comes down to the floor first
                var wa = WorkAreaAt(lead.X);
                SendTo(lead, pr, Clamp(lead.X, wa.Left + 60, wa.Right - 60), lead.Dir, WALK);
            }
            Say(lead, BubbleArt.Bang, 60);
            for (int i = 0; i < line.Count; i++)
            {
                var p = line[i];
                if (Available(p)) { p.Job = pr; p.State = FOLLOW; p.Tick = 0; }
                else SendTo(p, pr, lead.X - lead.Dir * 31 * (i + 1), lead.Dir, FOLLOW);
                Say(p, BubbleArt.Note, 50);
            }
        }

        void EndParade(bool finished)
        {
            var pr = parade;
            if (pr == null) return;
            parade = null;
            var all = new List<Penguin>(pr.Line) { pr.Leader };
            foreach (var p in all)
            {
                if (p.Job != pr) continue;
                p.Job = null; p.Tick = 0; p.Cooldown = 60;
                if (finished) { p.State = DANCE; p.Timer = 70; Say(p, BubbleArt.Note); }   // a little celebration
                else { p.State = LOOK; p.Timer = 40; Puzzled(p); }                           // where did Ziggy go?
            }
            if (pr.Kid && pr.Line.Count == 0 && pr.Leader.Job == null && pr.Leader.State != HELD) Sulk(pr.Leader, -pr.Leader.Dir, penguins.Find(q => q.Name == "Waddles"));   // nobody came... Waddles cheers it up
        }

        void UpdateParade()
        {
            var pr = parade;
            if (pr == null) return;
            var ls = pr.Leader.State;
            if (pr.Leader.Job != pr || (ls != WALK && ls != GOTO && ls != SUMMON)) { EndParade(false); return; }   // leader got picked up / fell
            pr.Line.RemoveAll(q => q.Job != pr);                                                // stragglers drop out
            if (pr.Line.Count == 0 && !pr.Kid) { EndParade(false); return; }
            if (pr.Stunt != 0) { UpdateStunt(pr); return; }
            if (ls == WALK && --pr.Timer <= 0) { EndParade(true); return; }
            if (!pr.Kid && ls == WALK && pr.Line.Count >= 2 && pr.Stunts < 2 && --pr.StuntCool <= 0
                && pr.Line.TrueForAll(q => q.State == FOLLOW))
                StartStunt(pr);
        }

        // ---- something exciting on the march

        const int SlideLen = 150, PileLen = 200;
        const int RushLen = 50;             // pile-up: everyone speeds up this long before Ziggy stops dead
        const int RoomLen = 22;             // leapfrog: the line drops back this long before the jump

        void StartStunt(Parade pr)
        {
            int pick;
            do pick = 1 + rnd.Next(3); while ((pr.Done & (1 << pick)) != 0);
            pr.Done |= 1 << pick;
            pr.Stunt = pick; pr.StuntT = 0; pr.Stunts++; pr.Leaps = 0; pr.Jumper = null; pr.LeapWait = 0;
            pr.StuntCool = 200 + rnd.Next(150);
            foreach (var q in pr.Line) q.PileAt = 0;
            if (pick == 1) Say(pr.Leader, BubbleArt.Bang, 50);                     // "slide!"
            else Say(pick == 2 ? pr.Line[pr.Line.Count - 1] : pr.Leader, BubbleArt.Note, 45);   // leapfrog! / "faster!"
        }

        void UpdateStunt(Parade pr)
        {
            int t = ++pr.StuntT;
            switch (pr.Stunt)
            {
                case 1:     // slide train: Ziggy drops onto his tummy, and one by one everyone follows
                    for (int i = 0; i < pr.Line.Count; i++)
                        if (t == (i + 1) * 6) Say(pr.Line[i], i % 2 == 0 ? BubbleArt.Note : BubbleArt.Heart, 35);   // wheee
                    if (t >= SlideLen + 6 * pr.Line.Count + 10) EndStunt(pr);
                    return;
                case 2:     // leapfrog: the line drops back to make room, then whoever's at the back hops over everyone
                    if (pr.Jumper != null && !pr.Line.Contains(pr.Jumper)) { pr.Jumper = null; pr.LeapWait = 12; }
                    if (pr.Jumper == null)
                    {
                        if (pr.Leaps >= pr.Line.Count) { EndStunt(pr); return; }
                        if (--pr.LeapWait > 0) return;
                        var j = pr.Line[pr.Line.Count - 1];
                        pr.Line.RemoveAt(pr.Line.Count - 1);
                        pr.Line.Insert(0, j);                                             // their spot is now right behind Ziggy
                        pr.Jumper = j; pr.LeapT = 0; pr.Leaps++;
                        return;
                    }
                    if (++pr.LeapT == RoomLen)
                    {   // room made: jump!
                        pr.Jumper.HopV = -6f;
                        if (rnd.Next(2) == 0) Say(pr.Jumper, BubbleArt.Note, 35);
                    }
                    else if (pr.LeapT > RoomLen + 2 && pr.Jumper.HopV == 0 && pr.Jumper.HopOff == 0)
                    { pr.Jumper = null; pr.LeapWait = 12; }                               // landed; next one
                    return;
                default:    // pile-up: everyone speeds up... Ziggy stops dead, and they crash into each other
                    if (t == RushLen) Say(pr.Leader, BubbleArt.Bang, 40);              // stop!
                    if (t == RushLen + 45) Say(pr.Leader, BubbleArt.Note, 50);         // Ziggy can't stop laughing
                    if (t == PileLen - 30) foreach (var q in pr.Line) if (rnd.Next(3) == 0) Say(q, BubbleArt.Note, 40);
                    if (t >= PileLen) EndStunt(pr);
                    return;
            }
        }

        void EndStunt(Parade pr)
        {
            foreach (var q in pr.Line) { q.HopV = 0; q.HopOff = 0; q.PileAt = 0; }
            pr.Stunt = 0; pr.StuntT = 0; pr.Jumper = null;
        }

        void StartSnowman()
        {
            if (GroupBusy() || snow != null || ticks < shooUntil) return;     // one snowman at a time
            var crew = PickGroup(6);
            if (crew == null) return;
            var wa = WorkAreaAt(crew[0].X);
            float site = TurfX(Math.Max(wa.Left + 100, Math.Min(wa.Right - 100, crew[0].X)), 80, crew);
            lastSnowStyle = (lastSnowStyle + 1 + rnd.Next(PropArt.SnowyStyles - 1)) % PropArt.SnowyStyles;   // never the same twice running
            var s = new Snowman { X = site, Crew = crew, Style = lastSnowStyle };
            s.Win = s.Style == 0 ? new SpriteWindow(SnowArt.W, SnowArt.H) : new SpriteWindow(PropArt.SnowyW, PropArt.SnowyH);
            s.Win.MouseDown += delegate(object o, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right) menu.Show(System.Windows.Forms.Cursor.Position);
                else if (!s.Melting) StartMelt(s);        // click the snowman to melt it
            };
            s.Win.Show();
            snow = s;
            for (int i = 0; i < crew.Count; i++)
            {   // alternate sides, further out each pair
                float off = (i % 2 == 0 ? -1 : 1) * (29 + (i / 2) * 26);
                SendTo(crew[i], s, site + off, off < 0 ? 1 : -1, BUILD);
            }
        }

        int lastSnowStyle = -1;
        static readonly int[] SnowyStage = { 0, 1, 2, 2, 3 };    // the build-off's four stages, spread over our five

        void StartMelt(Snowman s)
        {
            s.Melting = true; s.MeltTimer = 0;
            foreach (var p in s.Crew)
                if (p.Job == s) { p.Job = null; p.State = LOOK; p.Timer = 50; p.Tick = 0; }   // aww
            if (s.Stage < 0) RemoveSnowman();
        }

        void RemoveSnowman()
        {
            if (snow == null) return;
            snow.Win.Close();
            foreach (var p in snow.Crew) if (p.Job == snow) { p.Job = null; p.State = WALK; }
            snow = null;
        }

        void UpdateSnowman()
        {
            var s = snow;
            if (s == null) return;
            if (!s.Melting)
            {
                if (s.Stage < 4)
                {
                    int working = 0, onJob = 0;
                    foreach (var p in s.Crew)
                    {
                        if (p.Job != s) continue;
                        onJob++;
                        if (p.State == BUILD) working++;
                    }
                    if (working > 0)
                    {
                        s.Idle = 0;
                        if (s.Stage < 0) s.Stage = 0;
                        s.Progress += 2 + working;                         // more hands help, but it still takes a while
                        if (s.Progress >= 1100) { s.Progress = 0; s.Stage++; }   // (six builders: ~17 s; three: ~27 s)
                        if (s.Stage == 4)
                        {   // finished!  step back and admire it
                            judgeAt = ticks + 220;
                            foreach (var p in s.Crew)
                                if (p.Job == s) { p.Job = null; p.State = ADMIRE; p.Timer = 70; p.Tick = 0; Say(p, BubbleArt.Heart, 65); }
                            s.Life = 6000;   // about 3 minutes
                            Witness(9, s.X);
                        }
                    }
                    else if (onJob == 0 && ++s.Idle > 600) StartMelt(s);   // builders wandered off
                }
                else if (--s.Life <= 0) StartMelt(s);
            }
            else if (++s.MeltTimer > 260) { RemoveSnowman(); return; }

            if (s.Stage < 0) return;
            int stage = s.Melting ? 5 + Math.Min(2, s.MeltTimer / 70) : s.Stage;
            int floor = FloorAt((int)s.X);
            if (floor == int.MinValue) return;
            if (s.Style != 0)
            {   // one of the fancy ones: melts from the top down, fading as it goes
                int k = s.Melting ? 3 - Math.Min(3, s.MeltTimer / 65) : SnowyStage[Math.Min(4, s.Stage)];
                byte a = (byte)(s.Melting ? Math.Max(70, 255 - s.MeltTimer * 2 / 3) : 255);
                int sx = (int)s.X - PropArt.SnowyW / 2, sy = floor - PropArt.SnowyH + 1;
                if (k * 1000 + a != s.LastKey || sx != s.LastX || sy != s.LastY)
                {
                    s.Win.Draw(screenDC, memDC, aSnowy[s.Style][k], sx, sy, a);
                    s.LastKey = k * 1000 + a; s.LastX = sx; s.LastY = sy;
                }
                return;
            }
            int x = (int)s.X - SnowArt.W / 2, y = floor - SnowArt.H;
            if (stage != s.LastKey || x != s.LastX || y != s.LastY)
            {
                s.Win.Draw(screenDC, memDC, snowHbm[stage], x, y);
                s.LastKey = stage; s.LastX = x; s.LastY = y;
            }
        }

        void StartTug(bool asked = false)
        {
            if (GroupBusy() || ticks < shooUntil) return;
            List<Penguin> fam, fro;
            if (CanVersus() && (asked || rnd.Next(4) != 0) && PickVersus(6, out fam, out fro))
            {   // the family on the left end of the rope, the Floppers on the right; the leaders glare across the middle
                float vc = MiddleSpot(190);
                var vt = new Tug { C = vc, C0 = vc, Timer = 900, Versus = true };
                vt.Left.AddRange(fam); vt.Right.AddRange(fro);
                foreach (var team in new[] { vt.Left, vt.Right })
                {
                    int side = team == vt.Left ? -1 : 1;
                    for (int i = 0; i < team.Count; i++)
                    {
                        var p = team[i];
                        p.TugOff = side * (34 + i * 29);
                        SendTo(p, vt, vc + p.TugOff, -side, READY);
                    }
                }
                Say(fam[0], BubbleArt.Grr, 50); Say(fro[0], BubbleArt.Grr, 50);
                tug = vt;
                return;
            }
            var group = PickGroup(8);
            if (group == null) return;
            var wa = WorkAreaAt(group[0].X);
            float c = TurfX(Math.Max(wa.Left + 160, Math.Min(wa.Right - 160, group[0].X)), 160, group);
            var t = new Tug { C = c, C0 = c, Timer = 900 };
            SplitTeams(group, t.Left, t.Right);                                  // friends together, rivals face off
            foreach (var team in new[] { t.Left, t.Right })
            {
                int side = team == t.Left ? -1 : 1;
                for (int i = 0; i < team.Count; i++)
                {
                    var p = team[i];
                    p.TugOff = side * (34 + i * 29);
                    SendTo(p, t, c + p.TugOff, -side, READY);
                }
            }
            tug = t;
        }

        // SNAP: both sides go flying backwards. Nobody wins; everybody laughs.
        void SnapTug(Tug t)
        {
            if (t.Rope != null) t.Rope.Close();
            if (t.RopeBmp != IntPtr.Zero) Native.DeleteObject(t.RopeBmp);
            var all = t.All();
            if (all.Count > 0) Flakes(t.C, all[0].Y - 22, 8);
            foreach (var p in all)
            {
                if (p.Job != t) continue;
                int side = t.Left.Contains(p) ? -1 : 1;
                p.Job = null; Detach(p);
                p.State = THROWN; p.Tick = 0; p.Spin = true; p.AfterLand = FACEPLANT; p.Catcher = null;
                p.Vx = side * (2f + (float)rnd.NextDouble() * 1.5f); p.Vy = -3.5f - (float)rnd.NextDouble();
                p.OnFloor = false; p.Surf = IntPtr.Zero;
                Say(p, BubbleArt.Bang, 45);
            }
            if (t.Versus) Nudge(-3);
            tug = null;
        }

        void EndTug(List<Penguin> winners)
        {
            var t = tug;
            if (t == null) return;
            if (t.Rope != null) t.Rope.Close();
            if (t.RopeBmp != IntPtr.Zero) Native.DeleteObject(t.RopeBmp);
            foreach (var p in t.All())
            {
                if (p.Job != t) continue;
                p.Job = null; p.Tick = 0;
                if (winners == null) { p.State = LOOK; p.Timer = 40; }
                else if (winners.Contains(p)) { p.State = DANCE; p.Timer = 90; Say(p, BubbleArt.Note); }
                else
                {   // pulled over: belly-flop toward the winners
                    p.Dir = winners == t.Right ? 1 : -1;
                    p.State = SLIDE; p.SlideV = 3.5f;
                    Say(p, BubbleArt.Bang, 50);
                }
            }
            if (winners != null) QueueGoodGame(t.All());
            if (winners != null && t.Versus) Nudge(-2);                         // a good game, all the same
            tug = null;
        }

        void UpdateTug()
        {
            var t = tug;
            if (t == null) return;
            var all = t.All();
            foreach (var p in all) if (p.Job != t) { EndTug(null); return; }   // someone was taken away

            if (t.Phase == 0)
            {   // gathering at the rope
                if (all.TrueForAll(q => q.State == READY))
                {
                    t.Phase = 1; t.Timer = 1100;
                    t.Snap = rnd.Next(4) == 0; t.SnapAt = 1100 - (220 + rnd.Next(300));
                    float minOff = 0, maxOff = 0;
                    foreach (var p in all) { p.State = TUG; p.Tick = 0; minOff = Math.Min(minOff, p.TugOff); maxOff = Math.Max(maxOff, p.TugOff); }
                    t.RopeOff = (int)minOff + 8;
                    int w = (int)(maxOff - minOff) - 16;
                    using (var b = SnowArt.RenderRope(w)) t.RopeBmp = Art.ToHBitmap(b);
                    t.Rope = new SpriteWindow(w, 12);
                    t.Rope.Cursor = Cursors.Default;
                    t.Rope.Show();
                }
                else if (--t.Timer <= 0) EndTug(null);
                return;
            }

            // pulling: each side's strength wobbles, clicks give a boost
            if (ticks % 12 == 0)
            {
                t.SL = 0; foreach (var p in t.Left) t.SL += 0.6f + (float)rnd.NextDouble() * 0.8f;
                t.SR = 0; foreach (var p in t.Right) t.SR += 0.6f + (float)rnd.NextDouble() * 0.8f;
            }
            float fl = t.SL + (t.BoostL > 0 ? 1.3f : 0), fr = t.SR + (t.BoostR > 0 ? 1.3f : 0);
            if (t.BoostL > 0) t.BoostL--;
            if (t.BoostR > 0) t.BoostR--;
            t.V = t.V * 0.9f + (fr - fl) * 0.06f;
            t.C += t.V;

            foreach (var p in all)
            {
                p.X = t.C + p.TugOff;
                int f = FloorAt((int)p.X);
                if (f != int.MinValue) p.Y = f;
            }
            t.Rope.Draw(screenDC, memDC, t.RopeBmp, (int)(t.C + t.RopeOff), (int)all[0].Y - 25);
            if (t.Snap && t.Timer == t.SnapAt) { SnapTug(t); return; }

            if (t.C - t.C0 > 45) EndTug(t.Right);
            else if (t.C - t.C0 < -45) EndTug(t.Left);
            else if (--t.Timer <= 0) EndTug(null);         // a draw
        }

        // ---------- typing, idling, cursor waving ----------

        Point CaretPoint()
        {
            var gti = new Native.GUITHREADINFO();
            gti.cbSize = Marshal.SizeOf(typeof(Native.GUITHREADINFO));
            if (Native.GetGUIThreadInfo(0, ref gti) && gti.hwndCaret != IntPtr.Zero)
            {
                var pt = new Native.POINT { X = gti.rcCaret.Left, Y = gti.rcCaret.Bottom };
                if (Native.ClientToScreen(gti.hwndCaret, ref pt)) return new Point(Zoom.Wld(pt.X), Zoom.Wld(pt.Y));
            }
            var fg = Native.GetForegroundWindow();     // no caret info: use the middle of the active window
            if (fg != IntPtr.Zero) { var r = FrameRect(fg); return new Point(r.Left + r.Width / 2, r.Top + r.Height / 2); }
            return Zoom.CursorPos;
        }

        void SenseUser()
        {
            // how long since any keyboard/mouse input
            var lii = new Native.LASTINPUTINFO();
            lii.cbSize = Marshal.SizeOf(typeof(Native.LASTINPUTINFO));
            if (Native.GetLastInputInfo(ref lii)) idleMs = unchecked((uint)Environment.TickCount - lii.dwTime);

            // Count key presses. Nothing is recorded: only how many, plus whether
            // Enter or Backspace was among them (for the reactions below).
            int presses = 0;
            bool enter = false, back = false, shot = false;
            bool winKey = ((Native.GetAsyncKeyState(0x5B) | Native.GetAsyncKeyState(0x5C)) & 0x8000) != 0;
            bool shift = (Native.GetAsyncKeyState(0x10) & 0x8000) != 0;
            for (int vk = 8; vk < 255; vk++)
            {
                if ((vk >= 0x10 && vk <= 0x12) || (vk >= 0xA0 && vk <= 0xA5) || vk == 0x5B || vk == 0x5C) continue; // modifiers
                bool down = (Native.GetAsyncKeyState(vk) & 0x8000) != 0;
                if (down && !keyDown[vk])
                {
                    keyTicks.Enqueue(ticks); presses++;
                    if (vk == 0x0D) enter = true;
                    if (vk == 0x08) back = true;
                    if (vk == 0x2C || (vk == 0x53 && winKey && shift)) shot = true;     // Print Screen / Win+Shift+S
                }
                keyDown[vk] = down;
            }
            if (shot) Pose();
            while (keyTicks.Count > 0 && ticks - keyTicks.Peek() > 60) keyTicks.Dequeue();
            if (keyTicks.Count >= 8)
            {   // typing fast: nearby penguins come to attention
                var caret = CaretPoint();
                foreach (var p in penguins)
                {
                    bool idle = (p.State == WALK && p.HopOff == 0) || p.State == LOOK || p.State == CURIOUS || p.State == WATCH;
                    if (!idle || p.Job != null) continue;
                    if (Math.Abs(p.X - caret.X) < 450 && p.Y > caret.Y - 40 && p.Y - caret.Y < 700)
                    {
                        if (p.State != WATCH) { p.Tick = 0; p.HopOff = 0; p.HopV = 0; }
                        p.State = WATCH; p.Timer = 60; p.WatchX = caret.X;
                    }
                }
            }
            // ...and type along: each key you press is a tap of their flippers
            bool frenzy = keyTicks.Count >= 16;
            foreach (var p in penguins)
            {
                if (p.State != WATCH) continue;
                if (presses > 0) p.TypeFrame ^= 1;
                if (enter && p.HopOff == 0) p.HopV = -3.8f;                       // Enter: a happy hop
                if (back && p.ShakeTimer == 0) p.ShakeTimer = 24;                 // Backspace: shake head (3 turns)
                if (frenzy && p.HopOff == 0 && rnd.Next(45) == 0) p.HopV = -2.6f; // very fast typing: excited bounces
            }

            // A real wiggle: at least 5 quick, wide, mostly sideways swings in a row.
            // Each swing must cover 60+ px, take at most ~0.5 s, and not drift much vertically;
            // anything else (ordinary pointing, slow moves) resets the count.
            var cur = Zoom.CursorPos;
            int dx = cur.X - lastCurX; lastCurX = cur.X;
            curHist.Add(cur.X);
            if (curHist.Count > 60) curHist.RemoveAt(0);
            if (Math.Abs(dx) >= 3)
            {
                int s = Math.Sign(dx);
                if (curSign != 0 && s != curSign)
                {
                    int swing = Math.Abs(cur.X - lastRevX);
                    int lastRev = revTicks.Count > 0 ? LastOf(revTicks) : ticks;
                    bool good = swing >= 60 && Math.Abs(cur.Y - lastRevY) < swing / 2 && ticks - lastRev <= 16;
                    if (!good) revTicks.Clear();
                    revTicks.Enqueue(ticks);
                    lastRevX = cur.X; lastRevY = cur.Y;
                }
                curSign = s;
            }
            if (revTicks.Count > 0 && ticks - LastOf(revTicks) > 16) revTicks.Clear();   // paused: not wiggling
            if (revTicks.Count >= 6)   // 6 turning points = 5 swings
            {
                int mn = int.MaxValue, mx = int.MinValue;
                foreach (var v in curHist) { mn = Math.Min(mn, v); mx = Math.Max(mx, v); }
                swayCenter = (mn + mx) / 2f; swayAmp = Math.Max(30f, (mx - mn) / 2f);
                swayUntil = ticks + 25;
            }
            if (ticks < swayUntil)
            {
                foreach (var p in penguins)
                {
                    bool free = (p.State == WALK && p.HopOff == 0) || p.State == LOOK || p.State == CURIOUS
                             || p.State == WATCH || p.State == WAVE || p.State == SWAY;
                    if (!free || p.Job != null) continue;
                    if (Math.Abs(p.X - cur.X) < 300 && p.Y > cur.Y)
                    {
                        if (p.State != SWAY) Say(p, BubbleArt.Note, 50);
                        p.State = SWAY; p.Timer = 25;
                    }
                }
            }
        }

        static int Tumble(int n)
        {
            switch (n % 4)
            {
                case 0: return Art.ArmsUp;
                case 1: return Art.Spin90;
                case 2: return Art.Spin180;
                default: return Art.Spin270;
            }
        }

        // ---------- fullscreen ----------

        // Is a game, video or slideshow running fullscreen?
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

        void SetHidden(bool hide)
        {
            hiddenFs = hide;
            if (hide) { EndFight(null); EndTowers(); EndParty(); EndHug(); EndRace(null); ClearStrays(); EndGoodGame(); EndHuddle(); EndPhoto(); EndBedtime(false); EndDinner(); EndMovie(); FrostSide(delegate { EndHug(); EndHuddle(); EndPhoto(); EndBedtime(false); EndDinner(); EndParade(false); }); movieCool = 0; EndInspect(); EndGigs(); ClearFloaties(); }   // pause = game over
            int cmd = hide ? 0 /*SW_HIDE*/ : 4 /*SW_SHOWNOACTIVATE*/;
            foreach (var p in penguins)
            {
                Native.ShowWindow(p.Win.Handle, cmd);
                if (p.BubbleWin != null)
                {
                    Native.ShowWindow(p.BubbleWin.Handle, cmd);
                    if (!hide) p.BubbleWin.Draw(screenDC, memDC, bubbleHbm[Math.Max(0, p.BubbleKey)], -32000, -32000);
                }
                if (p.TagWin != null)
                {
                    Native.ShowWindow(p.TagWin.Handle, cmd);
                    if (!hide) p.TagWin.Draw(screenDC, memDC, p.TagBmp, -32000, -32000);
                }
                p.LastFrame = -1; p.BubbleShown = false; p.TagShown = false; p.Hovered = false;   // redraw when back
                p.BubbleTimer = 0; p.HoverLinger = 0;
                if (hide && p.State == HELD) { p.Win.Capture = false; Release(p); }
                if (hide && p.State == ICEFISH) { p.State = WALK; p.Tick = 0; }
                if (hide) CloseHole(p);
            }
            if (snow != null) { Native.ShowWindow(snow.Win.Handle, cmd); snow.LastKey = -1; }
            foreach (var pr in props) Native.ShowWindow(pr.Win.Handle, cmd);
            foreach (var th in things) { Native.ShowWindow(th.Win.Handle, cmd); th.Key = -1; }
            foreach (var m in meetings)
            {
                if (m.BuildWin != null) { Native.ShowWindow(m.BuildWin.Handle, cmd); m.BuildShown = -1; }
                if (m.Blanket != null) Native.ShowWindow(m.Blanket.Handle, cmd);
            }
            if (tug != null && tug.Rope != null) Native.ShowWindow(tug.Rope.Handle, cmd);
        }

        void OnTick(object sender, EventArgs e)
        {
            ticks++;
            if (ticks % 10 == 0)
            {
                bool fs = FullscreenActive();
                if (fs != hiddenFs) SetHidden(fs);
            }
            if (hiddenFs) return;      // paused while something is fullscreen
            if (ticks % 6 == 1) { RefreshWindows(); CheckNewWindows(); }
            if (OwnCount() < target && ticks % 25 == 1 && ticks >= shooUntil) Spawn();
            else if (frostOn && ticks % 25 == 13 && ticks >= shooUntil && Core("Pip") != null)
            {   // the neighbours drop in, one at a time
                string missing = Array.Find(FrostNames, n => Core(n) == null);
                if (missing != null) Spawn(missing);
            }
            while (OwnCount() > target) RemovePenguin(penguins.FindLast(q => !IsFrost(q)));
            if (!frostOn) { var fb = penguins.Find(IsFrost); if (fb != null) RemovePenguin(fb); }
            if (!frostOn) foreach (var m in meetings.ToArray()) if (IsFrost(m.A) || IsFrost(m.B)) EndMeeting(m);

            TrackSurfaces();
            SenseUser();
            SenseMusic();
            if (ticks % 30 == 20) SenseMedia();
            foreach (var p in penguins) Step(p);
            UpdateTug();
            UpdateSnowman();
            UpdateParade();
            UpdateFight();
            UpdateTower();
            UpdateParty();
            UpdateHug();
            UpdateFloaties();
            UpdateRace();
            UpdateStrays();
            UpdateGoodGame();
            UpdateHuddle();
            UpdateGigs();
            UpdateProps();
            ParadeProps(parade); ParadeProps(fParade);
            UpdateHomes();
            UpdateThings();
            if (TwinOn()) FrostSide(delegate { UpdateHuddle(); UpdatePhoto(); UpdateBedtime(); UpdateDinner(); UpdateHug(); UpdateParade(); });
            {   // the family's having family time: so are the Floppers, over on their side
                bool tw = TwinOn();
                if (wasTwin && !tw) twinCool = ticks + 300;
                wasTwin = tw;
                if (frostOn && !tw && ticks % 50 == 25 && ticks >= twinCool && ticks >= shooUntil) TryTwin();   // bedtime (and dinner at six): both sides
            }
            UpdateMeetings();
            UpdatePhoto();
            UpdateBedtime();
            UpdateDinner();
            UpdateMovie();
            UpdateInspect();
            CheckBumps();
            if (ticks % 15 == 7) PersonalSpace();

            // A group activity is due (the free time's up): for up to ~30 s nobody starts anything new of their own,
            // so it can actually get going instead of losing out to the little moments and get-togethers every time.
            bool due = !GroupBusy() && !music && inspect == null && ticks - lastBusy >= FreeTime;
            if (!due) dueSince = ticks;
            bool hold = (due && ticks - dueSince < 1000) || GroupDue();
            if (ticks % 3 == 0) ForceStep();
            if (hold) wantCheckPip = wantSneak = wantInspect = wantPiggy = wantLesson = 0;
            UpdateCycle();
            if (ticks % 30 == 15) TryGuard();
            if (ticks % 5 == 2 && !GroupBusy() && ticks >= shooUntil)
            {
                if (ticks < wantPiggy && TryPiggyback()) wantPiggy = 0;
                if (ticks < wantLesson && TrySlideLesson()) wantLesson = 0;
            }

            // little moments of their own
            if (!GroupBusy() && inspect == null && ticks >= shooUntil && !hold)
            {
                if (ticks % 200 == 110 && rnd.Next(6) == 0) TryFixSnowman();
                if (ticks % 200 == 160 && rnd.Next(10) == 0) TryRounds();
                if (ticks % 200 == 60 && rnd.Next(7) == 0) TryFishing();
                if (ticks % 5 == 3)
                {
                    if (ticks < wantCheckPip && TryCheckPip()) wantCheckPip = 0;
                    if (ticks < wantSneak && TrySneak()) wantSneak = 0;
                    if (ticks < wantInspect && TryInspect()) wantInspect = 0;
                }
            }
            if (ticks % 30 == 5) ScarfBack();
            if (ticks % 3 == 1) IceCheck();
            if (ticks % 20 == 9) TrySketch();
            // the neighbours: get-togethers in the middle; the leaders keep the feud simmering
            if (frostOn && ticks % 1200 == 600 && feud < 55) Nudge(1);
            if (judgeAt > 0 && ticks >= judgeAt) { judgeAt = 0; if (frostOn && !StartJudging() && snow != null && snow.Stage == 4 && !snow.Melting) judgeAt = ticks + 300; }   // busy: try again later
            if (ticks % 900 == 450) { SaveFeud(); SaveRomance(); }

            // you've been away a while: huddle up; away longer: bedtime. Late at night: bedtime too.
            if (ticks % 100 == 0 && !GroupBusy() && forceTry == null && !StillBusy())
            {
                if (idleMs > 300000 && !idleBedDone) { idleBedDone = true; StartBedtime(true); }
                int hour = DateTime.Now.Hour;
                if ((hour >= 23 || hour < 5) && ticks - lastNightBed > 108000) StartBedtime(false);   // at most once an hour
                else if (hour == 18 && ticks - lastDinner > 216000 && rnd.Next(30) == 0) StartDinner();   // dinner time!
            }
            if (idleMs > 120000) awayLong = true;
            else if (awayLong && idleMs < 1000) { awayLong = false; idleBedDone = false; WelcomeUser(); }
            if (ticks % 30 == 0)
            {   // who's the favourite? (most petted, once it's been a fair bit)
                Penguin best = null;
                foreach (var q in penguins) if (IsCore(q) && q.PetTotal >= 150 && (best == null || q.PetTotal > best.PetTotal)) best = q;
                favourite = best;
            }

            // Group activities start by themselves, but only after a minute or so of free time since the
            // last one (so there's time to see them being themselves), and never on top of a personal
            // moment. They come out of a shuffled bag, so every activity gets a turn before any comes round again.
            if (GroupBusy() || music || inspect != null) lastBusy = ticks;
            bool raise = ticks % 60 == 0;
            if (ticks % 300 == 0 || hourNow < 0) hourNow = DateTime.Now.Hour;
            foreach (var p in penguins)
            {
                int dir;
                int f = FrameFor(p, out dir);
                if ((f == Art.WalkA || f == Art.WalkB || f == Art.Stand) && things.Exists(t => t.Raised && t.Owner == p && t.Fade < 0))
                    f = f == Art.WalkA ? Art.FlagA : f == Art.WalkB ? Art.FlagB : Art.FlagStand;
                if (p.State != p.PrevState) { MoodShift(p, p.PrevState, p.State); p.PrevState = p.State; }
                int bob = 0;
                int gait = GaitOf(p);
                if (gait >= 0 && (f == Art.WalkA || f == Art.WalkB) && p.Rider == null && p.State != RIDE && p.State != HELD)
                {   // their own way of walking
                    int step = f == Art.WalkB ? 1 : 0;
                    if (gait == 3 && p.State == GOTO && Math.Abs(p.TargetX - p.X) > 220 && p.HopOff == 0)
                        f = (ticks / 5) % 2 == 0 ? Art.Slide : Art.SlideB;                     // Puddle: a long way to go? slide it
                    else if (gait == 2 && (p.Stumble > 0 || rnd.Next(450) == 0))
                    {   // Wobble: whoops, whoa
                        if (p.Stumble == 0) p.Stumble = 18;
                        p.Stumble--;
                        f = (p.Stumble / 4) % 2 == 0 ? Art.BalanceA : Art.BalanceB;
                    }
                    else if (gait == 11 && (p.Twirl > 0 || rnd.Next(600) == 0))
                    {   // Pearl: a twirl
                        if (p.Twirl == 0) p.Twirl = 20;
                        p.Twirl--;
                        int k = (20 - p.Twirl) / 4;
                        if (k == 0 || k == 2) f = Art.Back;
                        else if (k == 1) { f = Art.StyleWalk + gait * 2; dir = -dir; }
                        else f = Art.ArmsUp;
                    }
                    else
                    {
                        f = Art.StyleWalk + gait * 2 + step;
                        if (p.HopOff == 0) bob = GaitBob[gait, step];
                    }
                }
                else { p.Stumble = 0; p.Twirl = 0; }
                int d = dir > 0 ? 0 : 1;
                int x = (int)p.X - W / 2, y = (int)(p.Y + p.HopOff) - H + bob;
                if (p.State == OFF) { x = -32000; y = -32000; }
                int acc = AccessoryNow(p);
                int md = MoodNow(p);
                int key = ((md * Art.Outfits + acc) * Art.Frames + f) * 2 + d;
                if (key != p.LastFrame || x != p.LastX || y != p.LastY)
                {
                    p.Win.Draw(screenDC, memDC, Sprite(acc, d, f, md), x, y);
                    p.LastFrame = key; p.LastX = x; p.LastY = y;
                }
                if (raise) Native.SetWindowPos(p.Win.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0013); // stay topmost
                DrawExtras(p, (int)p.X, (int)(p.Y + p.HopOff) - HeadOf(p));
                DrawHole(p);
                if (raise)
                {
                    if (p.BubbleWin != null) Native.SetWindowPos(p.BubbleWin.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0013);
                    if (p.TagWin != null) Native.SetWindowPos(p.TagWin.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0013);
                }
            }
            if (raise)
                foreach (var g in gigs)
                    foreach (var w in g.Piles.Values) Native.SetWindowPos(w.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0013);   // in front of whoever's hiding
            if (raise)
                foreach (var th in things) if (th.Front) Native.SetWindowPos(th.Win.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0013);
        }
    }

    static class Program
    {
        // The twelve: each in every mood (standing), then their two walk steps, then the easel's paintings.
        static void SaveFaces(string path)
        {
            const int Z = 3;
            string[] names = { "Pebble", "Waddles", "Wobble", "Puddle", "Ziggy", "Pip", "Bubbles", "Juniper", "Bolt", "Doodle", "Mochi", "Pearl" };
            int cols = Art.Moods + 4, cw = Art.W * Z, ch = Art.H * Z;
            using (var sheet = new Bitmap(cw * cols, ch * names.Length + 30 * Z * 4))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(70, 80, 100));
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                for (int r = 0; r < names.Length; r++)
                {
                    int acc = Personality.For(names[r]).Accessory;
                    for (int m = 0; m < Art.Moods; m++)
                        using (var b = Art.Render(Art.Stand, acc, m)) g.DrawImage(b, m * cw, r * ch, cw, ch);
                    for (int k = 0; k < 2; k++)
                        using (var b = Art.Render(Art.StyleWalk + r * 2 + k, acc)) g.DrawImage(b, (Art.Moods + k) * cw, r * ch, cw, ch);
                    for (int k = 0; k < 2; k++)
                        using (var b = Art.Render(Art.PaintA + k, acc, Art.Determined)) g.DrawImage(b, (Art.Moods + 2 + k) * cw, r * ch, cw, ch);
                }
                for (int f = 0; f < PropArt.CanvasSubjects * 5; f++)
                {
                    int ff = f;
                    using (var b = PropArt.Make(PropArt.CanvasW, PropArt.CanvasH, delegate (Graphics gg) { PropArt.Easel(gg, ff); }))
                        g.DrawImage(b, f * (PropArt.CanvasW * Z + 10), names.Length * ch + 10, PropArt.CanvasW * Z, PropArt.CanvasH * Z);
                }
                sheet.Save(path);
            }
        }

        static void SavePreview(string path)
        {
            const int Z = 3, pad = 6;
            var frames = Art.RenderAll();
            int cw = Art.W * Z + pad, ch = Art.H * Z + pad;
            int[] outfitFrames = { Art.Stand, Art.WalkA, Art.WaveA, Art.PetB, Art.SleepA, Art.Slide, Art.Umbrella, Art.PlantA };
            const int perRow = 40;           // frames wrap into blocks of 40 columns
            int blocks = (Art.Frames + perRow - 1) / perRow, bh = ch * 2 + Art.H + 20;
            int sy = blocks * bh;            // snowman / bubbles row
            int oy = sy + ch;                // outfit rows start here
            using (var sheet = new Bitmap(cw * perRow, oy + ch * (Art.Outfits - 1)))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(70, 110, 160));
                for (int k = 0; k < blocks; k++) g.FillRectangle(Brushes.Black, 0, k * bh + ch * 2, sheet.Width, Art.H + 20);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                for (int f = 0; f < Art.Frames; f++)
                {
                    int bx = (f % perRow) * cw, by = (f / perRow) * bh;
                    g.DrawImage(frames[0, f], bx + pad / 2, by + pad / 2, Art.W * Z, Art.H * Z);
                    g.DrawImage(frames[1, f], bx + pad / 2, by + ch + pad / 2, Art.W * Z, Art.H * Z);
                    g.DrawImageUnscaled(frames[0, f], bx + 30, by + ch * 2 + 10);   // actual size on black
                }
                for (int s = 0; s < SnowArt.Stages; s++)
                    using (var b = SnowArt.Render(s))
                        g.DrawImage(b, s * cw + pad / 2, sy, SnowArt.W * Z, SnowArt.H * Z);
                using (var rope = SnowArt.RenderRope(60))
                    g.DrawImage(rope, SnowArt.Stages * cw + 20, sy + 60, 60 * Z, 12 * Z);
                int bxs = SnowArt.Stages * cw + 60 * Z + 60;
                for (int i = 0; i < BubbleArt.Count; i++)
                    using (var b = BubbleArt.Render(i))
                        g.DrawImage(b, bxs + i * (BubbleArt.W * Z + 12), sy + 20, BubbleArt.W * Z, BubbleArt.H * Z);
                using (var tag = BubbleArt.RenderTag("Ziggy", true, Family.BestFriend("Ziggy"), Family.Rival("Ziggy")))
                    g.DrawImage(tag, bxs + BubbleArt.Count * (BubbleArt.W * Z + 12) + 10, sy + 30, tag.Width * Z, tag.Height * Z);
                for (int o = 1; o < Art.Outfits; o++)          // each accessory on a few poses
                    for (int i = 0; i < outfitFrames.Length; i++)
                        using (var b = Art.Render(outfitFrames[i], o))
                            g.DrawImage(b, i * cw + pad / 2, oy + (o - 1) * ch + pad / 2, Art.W * Z, Art.H * Z);
                using (var b = SnowArt.RenderBucket())
                    g.DrawImage(b, outfitFrames.Length * cw + 40, oy + 20, SnowArt.BucketW * Z, SnowArt.BucketH * Z);
                using (var b = SnowArt.RenderFish(true))
                    g.DrawImage(b, outfitFrames.Length * cw + 160, oy + 40, SnowArt.FishW * Z, SnowArt.FishH * Z);
                using (var b = SnowArt.RenderFish(false))
                    g.DrawImage(b, outfitFrames.Length * cw + 240, oy + 40, SnowArt.FishW * Z, SnowArt.FishH * Z);
                for (int k = 0; k < 3; k++)
                    using (var h = SnowArt.RenderHole(k))
                        g.DrawImage(h, outfitFrames.Length * cw + 320 + k * 110, oy + 40, SnowArt.HoleW * Z, SnowArt.HoleH * Z);
                using (var bl = SnowArt.RenderBlanket())
                    g.DrawImage(bl, outfitFrames.Length * cw + 40, oy + 120, SnowArt.BlanketW * Z, SnowArt.BlanketH * Z);
                for (int k = 0; k < SnowArt.Builds; k++)                         // Wobble's little builds, stage by stage
                    for (int i = 0; i < SnowArt.BuildStages; i++)
                        using (var b = SnowArt.RenderBuild(k, i))
                            g.DrawImage(b, outfitFrames.Length * cw + 40 + i * 100, oy + 180 + k * 100, SnowArt.BuildW * Z, SnowArt.BuildH * Z);
                for (int i = 0; i < SnowArt.PileStages; i++)
                    using (var b = SnowArt.RenderPile(i))
                        g.DrawImage(b, outfitFrames.Length * cw + 40 + i * 110, oy + 500, SnowArt.PileW * Z, SnowArt.PileH * Z);
                sheet.Save(path, ImageFormat.Png);
            }
        }

        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--preview") { SavePreview(args[1]); return; }
            if (args.Length == 2 && args[0] == "--faces") { SaveFaces(args[1]); return; }

            bool created;
            var mutex = new System.Threading.Mutex(true, "DesktopPenguins_SingleInstance", out created);
            for (int tries = 0; !created && args.Length > 0 && args[0] == "--restart" && tries < 50; tries++)
            {   // the old one is still closing
                mutex.Dispose();
                System.Threading.Thread.Sleep(200);
                mutex = new System.Threading.Mutex(true, "DesktopPenguins_SingleInstance", out created);
            }
            if (!created) return;
            Zoom.Z = Zoom.Sizes[PenguinApp.LoadSize()];

            Native.SetProcessDPIAware();
            int n = PenguinApp.MinPenguins;
            if (args.Length > 0 && !int.TryParse(args[0], out n)) n = PenguinApp.MinPenguins;

            Application.EnableVisualStyles();
            Application.Run(new PenguinApp(Math.Max(PenguinApp.MinPenguins, Math.Min(n, 60))));
            GC.KeepAlive(mutex);
        }
    }
}
