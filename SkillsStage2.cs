// SkillsStage2.cs - Desktop Penguins' second batch of helpers:
//   Bolt brings finished downloads (drag the card off him, or click to open), Mochi eats clutter (drop files on him, or he
//   finds old installers and duplicate downloads; everything only ever goes to the Recycle Bin, and he asks first),
//   Doodle takes screenshots and reads text off the screen, Pebble keeps the clipboard (in memory only, gone when you quit),
//   Wobble tidies windows side by side (and puts them back), Waddles reminds you to take breaks, Juniper rings a bell before
//   meetings (Outlook if it's open, or a calendar link / .ics file), and the penguins notice the PC: fanning themselves when
//   the processor is flat out, shivering when the battery's low, and reacting to the weather outside.
// Part of Desktop Penguins (see the build line in DesktopPenguins.cs).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace DesktopPenguins
{
    static class S2Native
    {
        [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();
        [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [StructLayout(LayoutKind.Sequential)]
        public struct MEMSTATUS { public uint dwLength, dwMemoryLoad; public ulong total, avail, totalPage, availPage, totalVirt, availVirt, availExt; }
        [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx(ref MEMSTATUS m);
        public delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc f, IntPtr l);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT v, int size);
    }

    class SkMeeting { public DateTime Start, End; public string Title, Where, Link, Key; public bool Rung; }

    partial class PenguinApp
    {
        void Stage2Init()
        {
            WatchDownloads();
            breaksOn = SkGet("Breaks", "1") == "1";
            icsSource = SkGet("Ics", "");
            nextCal = DateTime.Now.AddSeconds(20);
        }
        void Stage2Tick()
        {
            if (ticks % 20 == 4) ClipTick();
            if (ticks % 10 == 6) DownloadTick();
            if (ticks % 33 == 17) { PcTick(); NurseTick(); }
            if (ticks % 300 == 50) { CalendarTick(); ClutterTick(); }
            if (ticks % 330 == 77) MeetingBell();
            if (ticks % 30 == 9) MochiDropHook();
            ReactTick();
        }
        void Stage2Quit()
        {
            try { if (dlWatch != null) { dlWatch.EnableRaisingEvents = false; dlWatch.Dispose(); } } catch { }
            clips.Clear();
        }

        bool Stage2Rows(List<SkRow> rows, string t, string lo)
        {
            Match m;
            if (lo == "clip" || lo == "clips" || lo == "clipboard" || lo == "paste" || lo == "history" || lo == "pillow") { ClipRows(rows); return true; }
            if (lo == "clean" || lo == "clean up" || lo == "cleanup" || lo == "clutter" || lo == "tidy downloads") { ClutterRows(rows); return true; }
            if (lo == "shot" || lo == "screenshot" || lo == "snip" || lo == "screen shot" || lo == "capture")
            { rows.Add(new SkRow { Who = "Doodle", Icon = Sk.ICamera, Primary = true, Title = "Take a screenshot", Sub = "drag a box (or click for the whole screen); saved and copied · Enter", Click = delegate { SkSnip(false); } }); return true; }
            if (lo == "ocr" || lo == "text" || lo == "grab text" || lo == "read text" || lo == "copy text" || lo == "read")
            { rows.Add(new SkRow { Who = "Doodle", Icon = Sk.ICopy, Primary = true, Title = "Grab text off the screen", Sub = "drag a box round it; the text gets copied · Enter", Click = delegate { SkSnip(true); } }); return true; }
            if (lo == "tidy" || lo == "tile" || lo == "arrange" || lo == "tidy windows" || lo == "windows" || lo == "side by side")
            {
                var l = TidyCandidates();
                rows.Add(new SkRow { Who = "Wobble", Icon = Sk.IApps, Primary = l.Count >= 2, Title = l.Count >= 2 ? "Tidy the top " + Math.Min(4, l.Count) + " windows side by side" : "Only one window open here", Sub = l.Count >= 2 ? Names(l) + " · Enter" : null, Click = l.Count >= 2 ? (Action)delegate { Tidy(); } : null });
                if (tidyUndo != null) rows.Add(new SkRow { Who = "Wobble", Icon = Sk.IRefresh, Title = "Put them back", Click = delegate { UndoTidy(); } });
                return true;
            }
            if (lo == "untidy" || lo == "undo tidy" || lo == "put back") { rows.Add(new SkRow { Who = "Wobble", Icon = Sk.IRefresh, Primary = tidyUndo != null, Title = tidyUndo != null ? "Put the windows back" : "Nothing to put back", Click = tidyUndo != null ? (Action)delegate { UndoTidy(); } : null }); return true; }
            if ((m = Regex.Match(lo, @"^breaks?(?:\s+(on|off))?$")).Success)
            {
                bool on = m.Groups[1].Value == "" ? !breaksOn : m.Groups[1].Value == "on";
                rows.Add(new SkRow { Who = "Waddles", Icon = Sk.IClock, Primary = true, Title = on ? "Break reminders on" : "Break reminders off", Sub = (on ? "a nudge after 50 minutes at the keyboard" : "no more nudges") + " · now " + (breaksOn ? "on" : "off") + " · typed " + Nice(TimeSpan.FromSeconds(activeSecs)) + " · Enter",
                                     Click = delegate { breaksOn = on; SkSet("Breaks", on ? "1" : "0"); SkShow("Waddles", on ? "I'll nudge you for breaks" : "No more break nudges", null, 3, null, null, false); } });
                return true;
            }
            if (lo == "meetings" || lo == "meeting" || lo == "agenda" || lo == "events" || lo == "next meeting") { MeetingRows(rows, true); return true; }
            if ((m = Regex.Match(t, @"^(?:calendar|ics)\s+(.+)$", RegexOptions.IgnoreCase)).Success)
            {
                string src = m.Groups[1].Value.Trim().Trim('"');
                if (src.ToLowerInvariant() == "off" || src.ToLowerInvariant() == "none")
                    rows.Add(new SkRow { Who = "Juniper", Icon = Sk.ICalendar, Primary = true, Title = "Forget the calendar link", Click = delegate { icsSource = ""; SkSet("Ics", ""); icsMeetings.Clear(); } });
                else
                    rows.Add(new SkRow { Who = "Juniper", Icon = Sk.ICalendar, Primary = true, Title = "Use this calendar for the meeting bell", Sub = src + " · Enter",
                                         Click = delegate { icsSource = src; SkSet("Ics", src); nextCal = DateTime.MinValue; SkShow("Juniper", "Got your calendar", "I'll ring 5 min before each meeting", 4, null, null, false); } });
                return true;
            }
            if (lo == "cpu" || lo == "busy" || lo == "task" || lo == "slow" || lo == "memory" || lo == "ram" || lo == "battery" || lo == "pc health" || lo == "health") { PcRows(rows); return true; }
            return false;
        }

        void HomeNext(List<SkRow> rows)
        {
            var next = NextMeeting(12);
            if (next != null) { rows.Add(new SkRow { Head = true, Title = "NEXT UP" }); rows.Add(MeetingRow(next)); }
        }
        void HomeDownload(List<SkRow> rows)
        {
            if (lastDownload != null && File.Exists(lastDownload) && (DateTime.Now - lastDownloadAt).TotalMinutes < 30)
            {
                rows.Add(new SkRow { Head = true, Title = "JUST DOWNLOADED" });
                rows.Add(DownloadRow(lastDownload));
            }
        }

        void Stage2Ring(Penguin p, List<RingItem> l)
        {
            if (p == hotP && cpuHot) l.Insert(0, RI(Sk.ISearch, "What's busy?", delegate { ShowBusy(p.Name); }));
            switch (p.Name)
            {
                case "Pebble": l.Insert(Math.Max(0, l.Count - 1), RI(Sk.ICopy, "Clipboard", delegate { SkOpenPage("clipboard"); })); break;
                case "Bolt":
                    if (lastDownload != null && File.Exists(lastDownload)) { var d = lastDownload; l.Add(RI(Sk.IOpen, Short(Path.GetFileName(d)), delegate { Launch(d); })); }
                    l.Add(RI(Sk.IDownload, "Downloads", delegate { Launch(DownloadsDir()); }));
                    break;
                case "Mochi": l.Add(RI(Sk.IBin, "Clean up", delegate { SkOpenPage("clean up"); })); break;
                case "Doodle":
                    l.Add(RI(Sk.ICamera, "Screenshot", delegate { SkSnip(false); }));
                    l.Add(RI(Sk.ICopy, "Grab text", delegate { SkSnip(true); }));
                    break;
                case "Wobble":
                    l.Add(RI(Sk.IApps, "Tidy", delegate { Tidy(); }));
                    if (tidyUndo != null) l.Add(RI(Sk.IRefresh, "Put back", delegate { UndoTidy(); }));
                    break;
                case "Waddles": l.Add(RI(Sk.IClock, breaksOn ? "Breaks: on" : "Breaks: off", delegate { breaksOn = !breaksOn; SkSet("Breaks", breaksOn ? "1" : "0"); SkShow("Waddles", breaksOn ? "I'll nudge you for breaks" : "No more break nudges", null, 3, null, null, false); })); break;
                case "Juniper": l.Insert(0, RI(Sk.ICalendar, "Meetings", delegate { SkOpenPage("meetings"); })); break;
            }
        }
        static string Short(string s) { return s.Length > 11 ? s.Substring(0, 10) + "…" : s; }

        // ================================================================ Pebble's pillow: the clipboard (kept in memory only)
        readonly List<string> clips = new List<string>();
        uint clipSeq;
        void ClipTick()
        {
            uint seq;
            try { seq = S2Native.GetClipboardSequenceNumber(); } catch { return; }
            if (seq == clipSeq) return;
            clipSeq = seq;
            try
            {
                if (!Clipboard.ContainsText()) return;
                string s = Clipboard.GetText();
                if (string.IsNullOrEmpty(s) || s.Length > 20000 || s.Trim().Length == 0) return;
                clips.Remove(s);
                clips.Insert(0, s);
                if (clips.Count > 25) clips.RemoveAt(clips.Count - 1);
            }
            catch { }
        }
        void ClipRows(List<SkRow> rows)
        {
            if (clips.Count == 0) { rows.Add(new SkRow { Who = "Pebble", Icon = Sk.ICopy, Title = "Nothing copied yet", Sub = Sk.P("copy some text and Pebble tucks it under his pillow (forgotten when you quit)", "copy some text and it shows up here (forgotten when you quit)") }); return; }
            rows.Add(new SkRow { Head = true, Title = "COPIED LATELY (CLICK TO COPY AGAIN)" });
            for (int i = 0; i < clips.Count; i++)
            {
                string c = clips[i];
                string one = Regex.Replace(c, @"\s+", " ").Trim();
                var lines = c.Split('\n').Length;
                rows.Add(new SkRow { Who = "Pebble", Icon = Sk.ICopy, Primary = i == 0, Title = one.Length > 70 ? one.Substring(0, 69) + "…" : one,
                                     Sub = (lines > 1 ? lines + " lines · " : "") + c.Length + " characters" + (i == 0 ? " · on the clipboard now" : ""),
                                     Click = delegate { try { Clipboard.SetText(c); } catch { } SkShow("Pebble", "Copied again", one.Length > 40 ? one.Substring(0, 39) + "…" : one, 2, null, null, false); },
                                     Close = delegate { clips.Remove(c); } });
            }
            rows.Add(new SkRow { Who = "Pebble", Icon = Sk.IBin, IconColor = Sk.Dim, Title = "Forget all of these", Click = delegate { clips.Clear(); } });
        }

        // ================================================================ Bolt: finished downloads
        FileSystemWatcher dlWatch;
        readonly object dlLock = new object();
        readonly List<string> dlNew = new List<string>();
        readonly Dictionary<string, long[]> dlPending = new Dictionary<string, long[]>(StringComparer.OrdinalIgnoreCase);   // size, stable since (ticks)
        readonly HashSet<string> dlShown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string lastDownload; DateTime lastDownloadAt;
        static readonly string[] Partial = { ".crdownload", ".part", ".partial", ".tmp", ".download", ".opdownload", ".!ut", ".aria2" };

        void WatchDownloads()
        {
            try
            {
                var dir = DownloadsDir();
                if (!Directory.Exists(dir)) return;
                dlWatch = new FileSystemWatcher(dir) { IncludeSubdirectories = false, NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size };
                FileSystemEventHandler on = delegate (object s, FileSystemEventArgs e) { lock (dlLock) dlNew.Add(e.FullPath); };
                dlWatch.Created += on;
                dlWatch.Renamed += delegate (object s, RenamedEventArgs e) { lock (dlLock) dlNew.Add(e.FullPath); };
                dlWatch.EnableRaisingEvents = true;
            }
            catch { }
        }
        static bool IsPartial(string path)
        {
            string n = Path.GetFileName(path);
            if (n.StartsWith(".") || n.StartsWith("~")) return true;
            string ext = Path.GetExtension(n).ToLowerInvariant();
            return Array.IndexOf(Partial, ext) >= 0 || n.EndsWith(".crdownload", StringComparison.OrdinalIgnoreCase) || n.IndexOf("Unconfirmed ", StringComparison.OrdinalIgnoreCase) == 0;
        }
        void DownloadTick()
        {
            lock (dlLock)
            {
                foreach (var f in dlNew) if (!IsPartial(f) && !dlShown.Contains(f)) dlPending[f] = new long[] { -1, ticks };
                dlNew.Clear();
            }
            if (dlPending.Count == 0) return;
            foreach (var f in new List<string>(dlPending.Keys))
            {
                var st = dlPending[f];
                long size;
                try { var fi = new FileInfo(f); if (!fi.Exists) { dlPending.Remove(f); continue; } size = fi.Length; }
                catch { dlPending.Remove(f); continue; }
                if (size != st[0]) { st[0] = size; st[1] = ticks; continue; }
                if (ticks - st[1] < 90 || size == 0) { if (ticks - st[1] > 33 * 600) dlPending.Remove(f); continue; }
                bool free = false;
                try { using (File.Open(f, FileMode.Open, FileAccess.Read, FileShare.Read)) free = true; } catch { }
                if (!free) continue;
                dlPending.Remove(f);
                dlShown.Add(f);
                lastDownload = f; lastDownloadAt = DateTime.Now;
                if (QuietOn || fsNow) continue;
                var path = f;
                foreach (var old in skCards) if (old.Tag as string == "download") old.Until = ticks + 1;     // one at a time (the rest are in the box)
                var c = SkShow("Bolt", "Download done!", Path.GetFileName(f) + "  ·  " + Bytes(size) + "\ndrag me into a folder, or:", 45, new[] { "Open", "Show in folder" }, delegate (int b)
                {
                    if (b == 0) OpenDownload(path);
                    else if (b == -1) { if (Runnable(path)) ShowInFolder(path); else Launch(path); }     // a stray click never runs a program
                    if (b == 1) ShowInFolder(path);
                });
                c.FilePath = path; c.Accent = Sk.Green; c.Tag = "download";
            }
        }
        SkRow DownloadRow(string f)
        {
            long size = 0; try { size = new FileInfo(f).Length; } catch { }
            var path = f;
            return new SkRow { Who = "Bolt", Icon = Sk.IDownload, Picture = IconOf(f), Title = Path.GetFileName(f), Sub = Bytes(size) + " · " + Nice(DateTime.Now - lastDownloadAt) + " ago", Click = delegate { OpenDownload(path); } }
                .Btn(Sk.IFolder, delegate { ShowInFolder(path); });
        }
        // Files that run code when opened: these never open from one click; Bolt asks first
        static readonly HashSet<string> RunExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            ".exe", ".msi", ".msix", ".msixbundle", ".appx", ".appxbundle", ".bat", ".cmd", ".com", ".scr", ".pif", ".ps1", ".psm1", ".vbs", ".vbe",
            ".js", ".jse", ".wsf", ".wsh", ".hta", ".lnk", ".url", ".reg", ".jar", ".cpl", ".msc", ".application", ".appref-ms", ".iso", ".img", ".vhd", ".vhdx",
            ".docm", ".xlsm", ".pptm", ".chm", ".scf", ".inf", ".settingcontent-ms" };
        static bool Runnable(string path) { return RunExt.Contains(Path.GetExtension(path) ?? ""); }
        static void ShowInFolder(string path) { try { Process.Start("explorer.exe", "/select,\"" + path + "\""); } catch { } }
        void OpenDownload(string path)
        {
            if (!Runnable(path)) { Launch(path); return; }
            var c = SkShow("Bolt", "Run this program?", Path.GetFileName(path) + "\nonly if you trust where it came from", 30, new[] { "Run it", "Show in folder" }, delegate (int b)
            {
                if (b == 0) Launch(path);
                else if (b == 1) ShowInFolder(path);
            });
            if (c != null) c.Accent = Sk.Red;
        }

        // ================================================================ Mochi eats clutter (always the Recycle Bin, always asks)
        readonly HashSet<Form> mochiHooked = new HashSet<Form>();
        void MochiDropHook()
        {
            foreach (var p in penguins)
            {
                if (p.Name != "Mochi" || p.Win == null || p.Win.IsDisposed || mochiHooked.Contains(p.Win)) continue;
                var win = p.Win; var pen = p;
                try
                {
                    win.AllowDrop = true;
                    win.DragEnter += delegate (object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effect = DragDropEffects.Move; Feel(pen, Art.Happy, 60); Say(pen, BubbleArt.Fish, 40); } };
                    win.DragDrop += delegate (object s, DragEventArgs e)
                    {
                        var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                        if (files != null && files.Length > 0) BeginInvokeLater(delegate { AskEat(new List<string>(files), "Mochi"); });
                    };
                    mochiHooked.Add(win);
                }
                catch { }
            }
        }
        void BeginInvokeLater(Action a)
        {   // let the drag finish first (Explorer waits for the drop to return)
            var t = new System.Windows.Forms.Timer { Interval = 50 };
            t.Tick += delegate { t.Stop(); t.Dispose(); try { a(); } catch { } };
            t.Start();
        }
        void AskEat(List<string> files, string who)
        {
            files = files.FindAll(f => File.Exists(f) || Directory.Exists(f));
            if (files.Count == 0) return;
            long size = 0;
            foreach (var f in files) { try { if (File.Exists(f)) size += new FileInfo(f).Length; } catch { } }
            string what = files.Count == 1 ? "'" + Short2(Path.GetFileName(files[0].TrimEnd('\\'))) + "'" : files.Count + " things";
            var c = SkShow(who, Sk.P("Eat ", "Recycle ") + what + "?", (size > 0 ? Bytes(size) + " · " : "") + "it goes to the Recycle Bin (you can get it back)", 20, new[] { Sk.P("Eat it", "Recycle"), "No" }, delegate (int b)
            {
                if (b != 0) return;
                int n = 0;
                foreach (var f in files) if (Recycle(f)) n++;
                var mo = Core("Mochi");
                if (mo != null) { Feel(mo, Art.Happy, 150); Say(mo, BubbleArt.Heart, 50); }
                SkShow("Mochi", n == files.Count ? Sk.P("Om nom nom", "Recycled") : Sk.P("Ate ", "Recycled ") + n + " of " + files.Count, n > 0 ? "in the Recycle Bin, if you want it back" : "couldn't move those", 4, null, null, false);
                clutterCache = null;
            });
            c.Accent = Sk.Warm;
        }
        static string Short2(string s) { return s.Length > 34 ? s.Substring(0, 33) + "…" : s; }
        static bool Recycle(string path)
        {
            try
            {
                if (Directory.Exists(path)) Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                else Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                return true;
            }
            catch { return false; }
        }

        List<KeyValuePair<string, string>> clutterCache; DateTime clutterAt;      // path, why
        static readonly string[] Installers = { ".exe", ".msi", ".msix", ".msixbundle", ".appx", ".zip", ".7z", ".rar", ".iso", ".dmg", ".tar", ".gz" };
        List<KeyValuePair<string, string>> FindClutter()
        {
            if (clutterCache != null && (DateTime.Now - clutterAt).TotalMinutes < 2) return clutterCache;
            var l = new List<KeyValuePair<string, string>>();
            try
            {
                var dir = DownloadsDir();
                var files = new DirectoryInfo(dir).GetFiles();
                var bySize = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
                foreach (var f in files) bySize[f.Name] = f;
                foreach (var f in files)
                {
                    if ((f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                    var m = Regex.Match(f.Name, @"^(.*?)\s?\((\d+)\)(\.[^.]+)?$");
                    FileInfo orig;
                    if (m.Success && bySize.TryGetValue(m.Groups[1].Value + m.Groups[3].Value, out orig) && orig.Length == f.Length)
                    { l.Add(new KeyValuePair<string, string>(f.FullName, "a copy of " + orig.Name)); continue; }
                    double days = (DateTime.Now - f.LastWriteTime).TotalDays;
                    if (Array.IndexOf(Installers, f.Extension.ToLowerInvariant()) >= 0 && days > 14)
                        l.Add(new KeyValuePair<string, string>(f.FullName, (f.Extension.ToLowerInvariant() == ".zip" || f.Extension.ToLowerInvariant() == ".7z" || f.Extension.ToLowerInvariant() == ".rar" ? "an archive" : "an installer") + ", " + (int)days + " days old"));
                }
            }
            catch { }
            clutterCache = l; clutterAt = DateTime.Now;
            return l;
        }
        void ClutterRows(List<SkRow> rows)
        {
            var l = FindClutter();
            if (l.Count == 0) { rows.Add(new SkRow { Who = "Mochi", Icon = Sk.IBin, Title = "Downloads looks tidy", Sub = Sk.P("no old installers or duplicate downloads · or drop files on Mochi to recycle them", "no old installers or duplicate downloads") }); return; }
            long total = 0;
            foreach (var kv in l) { try { total += new FileInfo(kv.Key).Length; } catch { } }
            var all = l.ConvertAll(kv => kv.Key);
            rows.Add(new SkRow { Who = "Mochi", Icon = Sk.IBin, Primary = true, Title = "Recycle all " + l.Count + " (" + Bytes(total) + ")", Sub = Sk.P("old installers and duplicate downloads · Mochi asks first", "old installers and duplicate downloads · asks first"), Click = delegate { AskEat(all, "Mochi"); } });
            rows.Add(new SkRow { Head = true, Title = "IN DOWNLOADS" });
            foreach (var kv in l)
            {
                string f = kv.Key; long size = 0; try { size = new FileInfo(f).Length; } catch { }
                rows.Add(new SkRow { Who = "Mochi", Picture = IconOf(f), Title = Path.GetFileName(f), Sub = kv.Value + " · " + Bytes(size), Click = delegate { try { Process.Start("explorer.exe", "/select,\"" + f + "\""); } catch { } } }
                         .Btn(Sk.IBin, delegate { AskEat(new List<string> { f }, "Mochi"); }));
            }
        }
        void ClutterTick()
        {   // once a week, if Downloads has piled up, Mochi offers to have a look
            if (QuietOn || fsNow || ticks < 33 * 300) return;
            var last = D(SkGet("ClutterAt", "0"));
            if ((DateTime.Now - last).TotalDays < 7) return;
            SkSet("ClutterAt", T(DateTime.Now));
            var l = FindClutter();
            long total = 0; foreach (var kv in l) { try { total += new FileInfo(kv.Key).Length; } catch { } }
            if (l.Count < 5 && total < 500L * 1024 * 1024) return;
            SkShow("Mochi", Sk.P("Snack time?", "Old downloads"), Sk.P("I found ", "found ") + l.Count + " old downloads (" + Bytes(total) + ")", 60, new[] { "Have a look", "Not now" }, delegate (int b) { if (b == 0 || b == -1) SkOpenPage("clean up"); });
        }

        // ================================================================ Doodle: screenshots and reading text off the screen
        void SkSnip(bool ocr)
        {
            if (skBox != null && skBox.Visible) skBox.Hide();
            var f = new SkSnipper(ocr);
            f.Done += delegate (Bitmap shot)
            {
                if (shot == null) return;
                if (ocr) { ReadText(shot); return; }
                string path = null;
                try
                {
                    string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
                    Directory.CreateDirectory(dir);
                    path = Path.Combine(dir, "Penguins " + DateTime.Now.ToString("yyyy-MM-dd HHmmss", CultureInfo.InvariantCulture) + ".png");
                    shot.Save(path, ImageFormat.Png);
                }
                catch { path = null; }
                try { Clipboard.SetImage(shot); } catch { }
                var d = Core("Doodle"); if (d != null) Feel(d, Art.Smug, 200);
                var p = path;
                var c = SkShow("Doodle", "Snap! Copied", shot.Width + " × " + shot.Height + (p != null ? " · saved in Pictures\\Screenshots" : ""), 20, p != null ? new[] { "Open", "Read its text", "Folder" } : new[] { "Read its text" }, delegate (int b)
                {
                    if (p == null) { if (b == 0) ReadText((Bitmap)shot.Clone()); return; }
                    if (b == 0 || b == -1) Launch(p);
                    if (b == 1) { try { ReadText(new Bitmap(p)); } catch { } }
                    if (b == 2) { try { Process.Start("explorer.exe", "/select,\"" + p + "\""); } catch { } }
                });
                c.FilePath = p;
                shot.Dispose();
            };
            f.Show();
            f.Activate();
        }

        void ReadText(Bitmap shot)
        {
            var ui = SynchronizationContext.Current;
            SkShow("Doodle", "Reading…", null, 3, null, null, false);
            string tmp = Path.Combine(Path.GetTempPath(), Sk.P("penguins-ocr-", "helper-ocr-") + Environment.TickCount + ".png");
            try
            {
                // small text reads better a little bigger
                if (shot.Height < 300)
                {
                    var big = new Bitmap(shot.Width * 2, shot.Height * 2);
                    using (var g = Graphics.FromImage(big)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(shot, 0, 0, big.Width, big.Height); }
                    shot.Dispose(); shot = big;
                }
                shot.Save(tmp, ImageFormat.Png);
            }
            catch { shot.Dispose(); return; }
            shot.Dispose();
            ThreadPool.QueueUserWorkItem(delegate
            {
                string text = null, err = null;
                try { text = SkOcr.Read(tmp); }
                catch (Exception ex) { err = ex.Message; }
                try { File.Delete(tmp); } catch { }
                SendOrPostCallback back = delegate
                {
                    if (string.IsNullOrEmpty(text) || text.Trim().Length == 0) { SkShow("Doodle", "No text there", err ?? "try a bigger box round it", 5, null, null, false); return; }
                    try { Clipboard.SetText(text); } catch { }
                    string one = Regex.Replace(text, @"\s+", " ").Trim();
                    SkShow("Doodle", "Text copied", one.Length > 140 ? one.Substring(0, 139) + "…" : one, 10, null, null, false);
                };
                if (ui != null) ui.Post(back, null);
            });
        }

        // ================================================================ Wobble tidies windows (and puts them back)
        List<KeyValuePair<IntPtr, object[]>> tidyUndo;     // window, (rect, was maximised)
        static readonly string[] SkipClasses = { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "NotifyIconOverflowWindow" };
        List<IntPtr> TidyCandidates()
        {
            var l = new List<IntPtr>();
            var fg = S2Native.GetForegroundWindow();
            Screen scr = fg != IntPtr.Zero ? Screen.FromHandle(fg) : Screen.PrimaryScreen;
            int me = Process.GetCurrentProcess().Id;
            S2Native.EnumWindows(delegate (IntPtr h, IntPtr x)
            {
                if (!S2Native.IsWindowVisible(h) || S2Native.IsIconic(h)) return true;
                if (S2Native.GetAncestor(h, 3 /*GA_ROOTOWNER*/) != h) return true;
                int ex = S2Native.GetWindowLong(h, -20);
                if ((ex & 0x80) != 0 /*TOOLWINDOW*/ || (ex & 0x08000000) != 0 /*NOACTIVATE*/) return true;
                var sb = new StringBuilder(256);
                if (S2Native.GetWindowText(h, sb, 256) == 0) return true;
                var cls = new StringBuilder(128); S2Native.GetClassName(h, cls, 128);
                if (Array.IndexOf(SkipClasses, cls.ToString()) >= 0) return true;
                int cloaked; if (S2Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                uint pid; S2Native.GetWindowThreadProcessId(h, out pid);
                if (pid == me) return true;
                if (Screen.FromHandle(h).DeviceName != scr.DeviceName) return true;
                l.Add(h);
                return l.Count < 8;
            }, IntPtr.Zero);
            return l;
        }
        static string Names(List<IntPtr> l)
        {
            var n = new List<string>();
            for (int i = 0; i < l.Count && i < 4; i++)
            {
                uint pid; S2Native.GetWindowThreadProcessId(l[i], out pid);
                try { n.Add(Process.GetProcessById((int)pid).ProcessName); } catch { }
            }
            return string.Join(", ", n.ToArray());
        }
        void Tidy()
        {
            var l = TidyCandidates();
            if (l.Count < 2) { SkShow("Wobble", "Just the one window", "nothing to tidy", 3); return; }
            if (l.Count > 4) l.RemoveRange(4, l.Count - 4);
            var wa = Screen.FromHandle(l[0]).WorkingArea;
            var spots = new List<Rectangle>();
            int hw = wa.Width / 2, hh = wa.Height / 2;
            if (l.Count == 2) { spots.Add(new Rectangle(wa.Left, wa.Top, hw, wa.Height)); spots.Add(new Rectangle(wa.Left + hw, wa.Top, wa.Width - hw, wa.Height)); }
            else if (l.Count == 3) { spots.Add(new Rectangle(wa.Left, wa.Top, hw, wa.Height)); spots.Add(new Rectangle(wa.Left + hw, wa.Top, wa.Width - hw, hh)); spots.Add(new Rectangle(wa.Left + hw, wa.Top + hh, wa.Width - hw, wa.Height - hh)); }
            else { spots.Add(new Rectangle(wa.Left, wa.Top, hw, hh)); spots.Add(new Rectangle(wa.Left + hw, wa.Top, wa.Width - hw, hh)); spots.Add(new Rectangle(wa.Left, wa.Top + hh, hw, wa.Height - hh)); spots.Add(new Rectangle(wa.Left + hw, wa.Top + hh, wa.Width - hw, wa.Height - hh)); }
            tidyUndo = new List<KeyValuePair<IntPtr, object[]>>();
            for (int i = 0; i < l.Count; i++)
            {
                var h = l[i];
                S2Native.RECT r; S2Native.GetWindowRect(h, out r);
                bool max = S2Native.IsZoomed(h);
                tidyUndo.Add(new KeyValuePair<IntPtr, object[]>(h, new object[] { r, max }));
                if (max) S2Native.ShowWindow(h, 9 /*SW_RESTORE*/);
                // Windows 10/11 windows have an invisible border: make the visible frame fill the spot
                S2Native.RECT wr, fr; int lx = 0, rx = 0, by = 0;
                if (S2Native.GetWindowRect(h, out wr) && S2Native.DwmGetWindowAttribute(h, 9, out fr, 16) == 0) { lx = fr.L - wr.L; rx = wr.R - fr.R; by = wr.B - fr.B; }
                var s = spots[i];
                S2Native.SetWindowPos(h, IntPtr.Zero, s.X - lx, s.Y, s.Width + lx + rx, s.Height + by, 0x0004 | 0x0010 /*NOZORDER|NOACTIVATE*/);
            }
            var w = Core("Wobble"); if (w != null) { Feel(w, Art.Determined, 200); }
            SkShow("Wobble", "Tidied " + l.Count + " windows", Names(l), 12, new[] { "Put them back" }, delegate (int b) { if (b == 0) UndoTidy(); });
        }
        void UndoTidy()
        {
            if (tidyUndo == null) return;
            foreach (var kv in tidyUndo)
            {
                var r = (S2Native.RECT)kv.Value[0];
                S2Native.SetWindowPos(kv.Key, IntPtr.Zero, r.L, r.T, r.R - r.L, r.B - r.T, 0x0004 | 0x0010);
                if ((bool)kv.Value[1]) S2Native.ShowWindow(kv.Key, 3 /*SW_MAXIMIZE*/);
            }
            tidyUndo = null;
            SkShow("Wobble", "All back where they were", null, 3, null, null, false);
        }

        // ================================================================ Waddles' break nurse (counts time actually at the keyboard)
        bool breaksOn = true;
        double activeSecs; DateTime lastNurse = DateTime.Now; int nurseStage; double nurseNext = 50 * 60;
        void NurseTick()
        {
            var now = DateTime.Now;
            double dt = Math.Min(5, (now - lastNurse).TotalSeconds);
            lastNurse = now;
            if (idleMs > 5 * 60 * 1000) { activeSecs = 0; nurseStage = 0; nurseNext = 50 * 60; return; }   // you had a break
            if (idleMs < 60 * 1000) activeSecs += dt;
            if (!breaksOn || QuietOn || fsNow || activeSecs < nurseNext) return;
            if (nurseStage == 0)
            {
                nurseStage = 1; nurseNext = activeSecs + 10 * 60;
                var c = SkShow("Waddles", "Break time?", "You've been at it for " + Nice(TimeSpan.FromSeconds(activeSecs)) + ". Stretch, water, look out the window?", 0, new[] { "Taking one", "10 more min" }, delegate (int b)
                {
                    if (b == 0) { activeSecs = 0; nurseStage = 0; nurseNext = 50 * 60; var w = Core("Waddles"); if (w != null) { Feel(w, Art.Happy, 200); Say(w, BubbleArt.Heart, 60); } }
                    if (b == 1) { nurseStage = 0; nurseNext = activeSecs + 10 * 60; }
                });
                c.Accent = Sk.Pink;
                c.SoundLeft = 1; c.NextSound = ticks;
            }
            else
            {   // ignored: she brings a blanket
                nurseStage = 2; nurseNext = activeSecs + 30 * 60;
                foreach (var old in skCards) if (old.Title == "Break time?") old.Until = ticks + 1;
                var w = Core("Waddles"); if (w != null) { Feel(w, Art.Worried, 300); Say(w, BubbleArt.Pillow, 80); }
                var c = SkShow("Waddles", Sk.P("I brought you a blanket", "Break time"), Nice(TimeSpan.FromSeconds(activeSecs)) + Sk.P(" without a break. Five minutes? Please?", " without a break. Five minutes?"), 0, new[] { Sk.P("OK, OK", "Take a break"), Sk.P("I'm fine", "Not now") }, delegate (int b)
                {
                    if (b == 0) { activeSecs = 0; nurseStage = 0; nurseNext = 50 * 60; var ww = Core("Waddles"); if (ww != null) { Feel(ww, Art.Bright, 200); Say(ww, BubbleArt.Hearts, 60); } }
                    else nurseStage = 0;
                });
                c.Accent = Sk.Pink;
            }
        }

        // ================================================================ Juniper's meeting bell
        string icsSource = "";
        readonly List<SkMeeting> icsMeetings = new List<SkMeeting>(), olMeetings = new List<SkMeeting>();
        readonly HashSet<string> rungMeetings = new HashSet<string>();
        DateTime nextCal; volatile bool calBusy; string calError;
        void CalendarTick()
        {
            if (calBusy || DateTime.Now < nextCal) return;
            nextCal = DateTime.Now.AddMinutes(10);
            calBusy = true;
            string src = icsSource;
            var ui = SynchronizationContext.Current;
            var th = new Thread(delegate ()
            {
                List<SkMeeting> ics = null, ol = null; string err = null;
                if (!string.IsNullOrEmpty(src)) { try { ics = SkIcs.Load(src); } catch (Exception ex) { err = ex.Message; } }
                try { ol = SkOutlook.Today(); } catch { }
                SendOrPostCallback back = delegate
                {
                    calBusy = false; calError = err;
                    if (ics != null) { icsMeetings.Clear(); icsMeetings.AddRange(ics); }
                    else if (string.IsNullOrEmpty(src)) icsMeetings.Clear();
                    olMeetings.Clear(); if (ol != null) olMeetings.AddRange(ol);
                };
                if (ui != null) ui.Post(back, null);
            });
            th.IsBackground = true;
            th.SetApartmentState(ApartmentState.STA);
            th.Start();
        }
        List<SkMeeting> Meetings()
        {
            var l = new List<SkMeeting>(olMeetings);
            foreach (var m in icsMeetings) if (!l.Exists(x => x.Start == m.Start && x.Title == m.Title)) l.Add(m);
            l.Sort((a, b) => a.Start.CompareTo(b.Start));
            return l;
        }
        SkMeeting NextMeeting(double hours)
        {
            var now = DateTime.Now;
            foreach (var m in Meetings()) if (m.End > now && m.Start < now.AddHours(hours)) return m;
            return null;
        }
        SkRow MeetingRow(SkMeeting m)
        {
            var mm = m;
            var r = new SkRow { Who = "Juniper", Icon = Sk.ICalendar, Title = m.Title, Sub = When(m.Start) + "–" + m.End.ToString("HH:mm") + (string.IsNullOrEmpty(m.Where) || m.Where.StartsWith("http") ? (m.Link != null ? " · online" : "") : " · " + m.Where),
                                Right = delegate { var s = mm.Start - DateTime.Now; return s.TotalSeconds <= 0 ? "now" : "in " + Nice(s); }, RightColor = Sk.Ice };
            if (m.Link != null) { r.Click = delegate { Launch(mm.Link); }; r.Btn(Sk.IOpen, delegate { Launch(mm.Link); }); }
            return r;
        }
        void MeetingRows(List<SkRow> rows, bool all)
        {
            var now = DateTime.Now;
            var l = Meetings().FindAll(m => m.End > now && m.Start < now.AddDays(2));
            if (l.Count == 0)
                rows.Add(new SkRow { Who = "Juniper", Icon = Sk.ICalendar, Title = "No meetings coming up", Sub = string.IsNullOrEmpty(icsSource) ? "Outlook's calendar is read while Outlook is open; or type 'calendar' + an .ics link or file" : (calError ?? "from " + Short3(icsSource)) });
            foreach (var m in l) rows.Add(MeetingRow(m));
            if (!string.IsNullOrEmpty(icsSource)) rows.Add(new SkRow { Who = "Juniper", Icon = Sk.IRefresh, IconColor = Sk.Dim, Title = "Check the calendar again", Sub = Short3(icsSource), Click = delegate { nextCal = DateTime.MinValue; CalendarTick(); } });
        }
        static string Short3(string s) { return s.Length > 50 ? s.Substring(0, 24) + "…" + s.Substring(s.Length - 22) : s; }
        void MeetingBell()
        {
            var now = DateTime.Now;
            foreach (var m in Meetings())
            {
                double mins = (m.Start - now).TotalMinutes;
                if (mins > 5.2 || mins < -1 || rungMeetings.Contains(m.Key)) continue;
                rungMeetings.Add(m.Key);
                if (fsNow) continue;
                var mm = m;
                var c = SkShow("Juniper", (mins > 0.5 ? "In " + Math.Max(1, (int)Math.Round(mins)) + " min: " : "Now: ") + m.Title,
                               m.Start.ToString("HH:mm") + "–" + m.End.ToString("HH:mm") + (string.IsNullOrEmpty(m.Where) || m.Where.StartsWith("http") ? "" : " · " + m.Where), 0,
                               m.Link != null ? new[] { "Join", "OK" } : new[] { "OK" }, delegate (int b) { if (mm.Link != null && (b == 0 || b == -1)) Launch(mm.Link); });
                c.Accent = Sk.Ice;
                c.SoundLeft = 2; c.NextSound = ticks; c.SoundEvery = 33 * 20;
                var j = Core("Juniper"); if (j != null) { Say(j, BubbleArt.Bang, 60); }
            }
        }

        // ================================================================ the penguins notice the PC: processor, memory, battery
        long cpuIdle0, cpuTotal0; float cpu; int cpuHotFor, cpuCoolFor; bool cpuHot; Penguin hotP;
        int ramHighFor; DateTime ramToldAt = DateTime.MinValue; uint ram;
        int batWarned = 100; bool batLow, wasOnBattery;
        void PcTick()
        {
            long idle, kern, user;
            if (S2Native.GetSystemTimes(out idle, out kern, out user))
            {
                long total = kern + user;
                if (cpuTotal0 > 0 && total > cpuTotal0) cpu = 1f - (float)(idle - cpuIdle0) / (total - cpuTotal0);
                cpuIdle0 = idle; cpuTotal0 = total;
            }
            if (cpu > 0.85f) { cpuHotFor++; cpuCoolFor = 0; } else if (cpu < 0.6f) { cpuCoolFor++; cpuHotFor = 0; }
            if (!cpuHot && cpuHotFor >= 15 && !fsNow) { cpuHot = true; PickHot(); }
            if (cpuHot && (cpuCoolFor >= 10 || fsNow))
            {
                cpuHot = false;
                if (hotP != null) { Feel(hotP, Art.Happy, 100); if (hotP.State == LOOK && hotP.Job == errandJob) hotP.Job = null; hotP.Timer = Math.Min(hotP.Timer, 20); }
                hotP = null;
            }
            if (cpuHot && (hotP == null || hotP.State == OFF || hotP.State == HELD) && ticks % 330 == 17) PickHot();

            var ms = new S2Native.MEMSTATUS { dwLength = (uint)Marshal.SizeOf(typeof(S2Native.MEMSTATUS)) };
            if (S2Native.GlobalMemoryStatusEx(ref ms))
            {
                ram = ms.dwMemoryLoad;
                if (ram >= 92) ramHighFor++; else ramHighFor = 0;
                if (ramHighFor == 30 && (DateTime.Now - ramToldAt).TotalMinutes > 30 && !fsNow && !QuietOn)
                {
                    ramToldAt = DateTime.Now;
                    var mo = Core("Mochi"); if (mo != null) { Feel(mo, Art.Worried, 300); Say(mo, BubbleArt.Bang, 50); }
                    SkShow("Mochi", Sk.P("I'm stuffed!", "Memory almost full"), "Memory's " + ram + "% full", 30, new[] { "What's using it?" }, delegate (int b) { if (b == 0 || b == -1) ShowMemory(); });
                }
            }

            var ps = SystemInformation.PowerStatus;
            if ((ps.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0 && ps.BatteryChargeStatus != BatteryChargeStatus.Unknown)
            {
                bool onBat = ps.PowerLineStatus == PowerLineStatus.Offline;
                int pct = (int)Math.Round(ps.BatteryLifePercent * 100);
                batLow = onBat && pct <= 20;
                if (!onBat) { if (wasOnBattery && batWarned <= 20) { var b = Core("Bolt"); if (b != null) { Say(b, BubbleArt.Star, 60); Feel(b, Art.Bright, 150); } } batWarned = 100; }
                else if ((pct <= 20 && batWarned > 20) || (pct <= 10 && batWarned > 10))
                {
                    batWarned = pct <= 10 ? 10 : 20;
                    if (!fsNow) SkShow("Waddles", "Battery " + pct + "%", Sk.P("brrr... plug in soon?", "plug in soon?"), 20, null, null);
                }
                wasOnBattery = onBat;
            }
            else batLow = false;
        }
        void PickHot()
        {
            Penguin best = null;
            foreach (var p in penguins)
                if (p.OnFloor && p.Job == null && (p.State == LOOK || p.State == WALK || p.State == IDLE) && !p.Me.Small && (best == null || rnd.Next(3) == 0)) best = p;
            hotP = best;
            if (best == null) return;
            best.State = LOOK; best.Timer = 400; best.Tick = 0; best.Job = errandJob;
            Feel(best, Art.Worried, 600); Say(best, BubbleArt.Bang, 50);
        }
        void ShowBusy(string who)
        {
            var ui = SynchronizationContext.Current;
            SkShow(who, "Sniffing around…", null, 2, null, null, false);
            ThreadPool.QueueUserWorkItem(delegate
            {
                var a = new Dictionary<int, double>(); var names = new Dictionary<int, string>();
                foreach (var pr in Process.GetProcesses()) { try { a[pr.Id] = pr.TotalProcessorTime.TotalMilliseconds; names[pr.Id] = pr.ProcessName; } catch { } }
                Thread.Sleep(1000);
                var use = new Dictionary<string, double>();
                foreach (var pr in Process.GetProcesses())
                {
                    double t0;
                    try { if (!a.TryGetValue(pr.Id, out t0)) continue; double d = pr.TotalProcessorTime.TotalMilliseconds - t0; string n = pr.ProcessName; if (n == "Idle") continue; double v; use.TryGetValue(n, out v); use[n] = v + d; } catch { }
                }
                var l = new List<KeyValuePair<string, double>>(use); l.Sort((x, y) => y.Value.CompareTo(x.Value));
                var sb = new StringBuilder();
                for (int i = 0; i < l.Count && i < 3; i++) sb.Append((i > 0 ? "\n" : "") + l[i].Key + "  " + Math.Round(l[i].Value / 10.0 / Environment.ProcessorCount) + "%");
                SendOrPostCallback back = delegate { SkShow(who, "Busiest right now", sb.Length > 0 ? sb.ToString() : "can't tell", 15, new[] { "Task Manager" }, delegate (int b) { if (b == 0) Launch("taskmgr.exe"); }); };
                if (ui != null) ui.Post(back, null);
            });
        }
        void ShowMemory()
        {
            var by = new Dictionary<string, long>();
            foreach (var pr in Process.GetProcesses()) { try { long v; by.TryGetValue(pr.ProcessName, out v); by[pr.ProcessName] = v + pr.WorkingSet64; } catch { } }
            var l = new List<KeyValuePair<string, long>>(by); l.Sort((x, y) => y.Value.CompareTo(x.Value));
            var sb = new StringBuilder();
            for (int i = 0; i < l.Count && i < 3; i++) sb.Append((i > 0 ? "\n" : "") + l[i].Key + "  " + Bytes(l[i].Value));
            SkShow("Mochi", "Using the most memory", sb.ToString(), 15, new[] { "Task Manager" }, delegate (int b) { if (b == 0) Launch("taskmgr.exe"); });
        }
        void PcRows(List<SkRow> rows)
        {
            rows.Add(new SkRow { Who = "Wobble", Icon = Sk.IPower, Title = "Processor", Right = delegate { return (int)Math.Round(cpu * 100) + "%"; }, RightColor = cpu > 0.85f ? Sk.Red : Sk.Ink, Click = delegate { ShowBusy("Wobble"); }, Sub = "click: what's busy" });
            rows.Add(new SkRow { Who = "Mochi", Icon = Sk.IApps, Title = "Memory", Right = delegate { return ram + "%"; }, RightColor = ram >= 92 ? Sk.Red : Sk.Ink, Click = delegate { ShowMemory(); }, Sub = "click: what's using it" });
            var ps = SystemInformation.PowerStatus;
            if ((ps.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0)
                rows.Add(new SkRow { Who = "Waddles", Icon = Sk.IPower, Title = "Battery", Sub = ps.PowerLineStatus == PowerLineStatus.Online ? "plugged in" : ps.BatteryLifeRemaining > 0 ? Nice(TimeSpan.FromSeconds(ps.BatteryLifeRemaining)) + " left" : "on battery",
                                     Right = delegate { return (int)Math.Round(SystemInformation.PowerStatus.BatteryLifePercent * 100) + "%"; } });
            rows.Add(new SkRow { Who = "Wobble", Icon = Sk.IOpen, Title = "Open Task Manager", Click = delegate { Launch("taskmgr.exe"); } });
        }

        // ================================================================ how they look about it (and about the weather)
        readonly Dictionary<Penguin, int[]> react = new Dictionary<Penguin, int[]>();     // kind (1 shiver, 2 fan, 3 umbrella), until
        void ReactTick()
        {
            if (ticks % 45 != 21 || fsNow) return;
            var w = wx;
            bool rain = w != null && ((w.Code >= 51 && w.Code <= 67) || (w.Code >= 80 && w.Code <= 82) || w.Code >= 95);
            bool cold = batLow || (w != null && w.Feels < 13);
            bool hot = w != null && w.Feels > 34;
            if (!rain && !cold && !hot) return;
            foreach (var p in penguins)
            {
                if (p.State != LOOK || !p.OnFloor || p == hotP || p.Job != null) continue;
                int[] r;
                if (react.TryGetValue(p, out r) && ticks < r[1] + 400) continue;     // rest between
                if (rnd.Next(batLow ? 3 : 6) != 0) continue;
                int kind = batLow ? 1 : rain && rnd.Next(2) == 0 ? 3 : cold ? 1 : hot ? 2 : rain ? 3 : 1;
                react[p] = new[] { kind, ticks + (kind == 3 ? 160 : 70) + rnd.Next(40) };
                p.Timer = Math.Max(p.Timer, kind == 3 ? 170 : 80);
                if (kind == 1) Feel(p, Art.Worried, 80);
                if (kind == 3 && rnd.Next(3) == 0) Say(p, BubbleArt.Cloud, 50);
            }
        }
        // Called by the LOOK pose: -1 = the usual
        int SkLookFrame(Penguin p)
        {
            if (p.Job == lineupJob && SkLineup()) return Art.Stand;                      // lined up: still, facing the way it was put
            if (p == hotP && cpuHot) return (p.Tick / 3) % 2 == 0 ? Art.WaveA : Art.WaveB;     // fanning itself
            int[] r;
            if (!react.TryGetValue(p, out r) || ticks >= r[1]) return -1;
            switch (r[0])
            {
                case 1: return (p.Tick / 3) % 2 == 0 ? Art.ShiverA : Art.ShiverB;
                case 2: return (p.Tick / 4) % 2 == 0 ? Art.WaveA : Art.WaveB;
                case 3: return Art.Umbrella;
            }
            return -1;
        }
    }

    // ---------------------------------------------------------------- a box round part of the (frozen) screen
    class SkSnipper : Form
    {
        public event Action<Bitmap> Done;
        readonly Bitmap shot, dim;
        readonly Rectangle vs;
        Point a, b; bool dragging, fired;
        readonly bool ocr;
        public SkSnipper(bool forText)
        {
            ocr = forText;
            vs = SystemInformation.VirtualScreen;
            shot = new Bitmap(vs.Width, vs.Height, PixelFormat.Format32bppRgb);
            using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(vs.Left, vs.Top, 0, 0, vs.Size);
            dim = new Bitmap(shot);
            using (var g = Graphics.FromImage(dim)) using (var f = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillRectangle(f, 0, 0, dim.Width, dim.Height);
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Bounds = vs;
            TopMost = true; ShowInTaskbar = false; DoubleBuffered = true; Cursor = Cursors.Cross; KeyPreview = true;
            KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Finish(null); };
            MouseDown += delegate (object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { a = b = e.Location; dragging = true; } else Finish(null); };
            MouseMove += delegate (object s, MouseEventArgs e) { if (dragging) { b = e.Location; Invalidate(); } };
            MouseUp += delegate (object s, MouseEventArgs e)
            {
                if (!dragging) return;
                dragging = false;
                var r = Sel();
                if (r.Width < 6 || r.Height < 6)
                {   // a click: the whole screen it's on
                    var sc = Screen.FromPoint(new Point(e.X + vs.Left, e.Y + vs.Top)).Bounds;
                    r = new Rectangle(sc.Left - vs.Left, sc.Top - vs.Top, sc.Width, sc.Height);
                }
                Finish(shot.Clone(r, PixelFormat.Format32bppArgb));
            };
        }
        Rectangle Sel() { return Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)); }
        void Finish(Bitmap r)
        {
            if (fired) return;
            fired = true;
            Close();
            if (Done != null) Done(r);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.DrawImage(dim, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
            string hint = ocr ? "Drag a box round the text  ·  Esc to cancel" : "Drag a box  ·  click for the whole screen  ·  Esc to cancel";
            var sc = Screen.FromPoint(Cursor.Position).Bounds;
            using (var f = new Font("Segoe UI", 11f))
            {
                var sz = g.MeasureString(hint, f);
                var hr = new RectangleF(sc.Left - vs.Left + (sc.Width - sz.Width) / 2 - 12, sc.Top - vs.Top + 24, sz.Width + 24, sz.Height + 10);
                using (var bg = new SolidBrush(Color.FromArgb(230, Sk.Bg))) g.FillRectangle(bg, hr);
                using (var ink = new SolidBrush(Sk.Gold)) g.DrawString(hint, f, ink, hr.X + 12, hr.Y + 5);
            }
            if (!dragging) return;
            var r = Sel();
            if (r.Width <= 0 || r.Height <= 0) return;
            g.DrawImage(shot, r, r, GraphicsUnit.Pixel);
            using (var p = new Pen(Sk.Gold, 2)) g.DrawRectangle(p, r);
            using (var f = new Font("Segoe UI", 9f, FontStyle.Bold))
            using (var bg = new SolidBrush(Color.FromArgb(220, Sk.Bg))) using (var ink = new SolidBrush(Sk.Ink))
            {
                string t = r.Width + " × " + r.Height;
                var sz = g.MeasureString(t, f);
                g.FillRectangle(bg, r.X, Math.Max(0, r.Y - sz.Height - 4), sz.Width + 8, sz.Height + 2);
                g.DrawString(t, f, ink, r.X + 4, Math.Max(0, r.Y - sz.Height - 3));
            }
        }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (!dragging && e.Y < 120) Invalidate(new Rectangle(0, 0, Width, 120)); }
        protected override void OnFormClosed(FormClosedEventArgs e) { shot.Dispose(); dim.Dispose(); base.OnFormClosed(e); }
    }

    // ---------------------------------------------------------------- Windows' own text reader (offline, built into Windows 10/11)
    static class SkOcr
    {
        static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op)
        {
            int n = 0;
            while (op.Status == Windows.Foundation.AsyncStatus.Started) { Thread.Sleep(15); if (++n > 2000) throw new TimeoutException(); }
            if (op.Status != Windows.Foundation.AsyncStatus.Completed) throw new Exception(op.ErrorCode != null ? op.ErrorCode.Message : "failed");
            return op.GetResults();
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static string Read(string path)
        {
            var engine = Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages();
            if (engine == null) throw new Exception("Windows has no text reader for your language");
            var file = Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(path));
            using (var stream = Wait(file.OpenAsync(Windows.Storage.FileAccessMode.Read)))
            {
                var dec = Wait(Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream));
                using (var sb = Wait(dec.GetSoftwareBitmapAsync()))
                {
                    var res = Wait(engine.RecognizeAsync(sb));
                    var text = new StringBuilder();
                    foreach (var line in res.Lines) { if (text.Length > 0) text.Append("\r\n"); text.Append(line.Text); }
                    return text.ToString();
                }
            }
        }
    }

    // ---------------------------------------------------------------- calendars: an .ics link or file
    static class SkIcs
    {
        public static List<SkMeeting> Load(string src)
        {
            string text;
            if (Regex.IsMatch(src, @"^(https?|webcal)://", RegexOptions.IgnoreCase))
                text = Fetch(Regex.Replace(src, "^(webcal|http)://", "https://", RegexOptions.IgnoreCase));      // always over https
            else
            {
                string f = Environment.ExpandEnvironmentVariables(src);
                if (new FileInfo(f).Length > MaxIcs) throw new Exception("that calendar file is too big (over 5 MB)");
                text = File.ReadAllText(f);
            }
            return Parse(text, DateTime.Now.AddHours(-2), DateTime.Now.AddDays(2));
        }
        const int MaxIcs = 5 * 1024 * 1024;
        static string Fetch(string url)
        {   // https only, certificates checked, at most 5 MB, a 20 s limit
            var u = new Uri(url);
            if (u.Scheme != Uri.UriSchemeHttps) throw new Exception("calendar links must be https");
            var rq = (HttpWebRequest)WebRequest.Create(u);
            rq.UserAgent = Sk.P("DesktopPenguins", "DesktopHelper"); rq.Timeout = 20000; rq.ReadWriteTimeout = 20000;
            rq.AllowAutoRedirect = true; rq.MaximumAutomaticRedirections = 5;
            rq.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (var rs = (HttpWebResponse)rq.GetResponse())
            {
                if (rs.ResponseUri.Scheme != Uri.UriSchemeHttps) throw new Exception("the calendar link redirected away from https");
                if (rs.ContentLength > MaxIcs) throw new Exception("that calendar is too big (over 5 MB)");
                using (var st = rs.GetResponseStream())
                using (var ms = new MemoryStream())
                {
                    var buf = new byte[16384]; int n;
                    while ((n = st.Read(buf, 0, buf.Length)) > 0)
                    {
                        ms.Write(buf, 0, n);
                        if (ms.Length > MaxIcs) throw new Exception("that calendar is too big (over 5 MB)");
                    }
                    return Encoding.UTF8.GetString(ms.ToArray());
                }
            }
        }
        public static List<SkMeeting> Parse(string text, DateTime from, DateTime to)
        {
            var l = new List<SkMeeting>();
            text = Regex.Replace(text, @"\r?\n[ \t]", "");          // unfold
            foreach (Match ev in Regex.Matches(text, @"BEGIN:VEVENT(.*?)END:VEVENT", RegexOptions.Singleline))
            {
                string body = ev.Groups[1].Value;
                var props = new Dictionary<string, KeyValuePair<string, string>>();   // name -> (params, value)
                foreach (var raw in body.Split('\n'))
                {
                    var line = raw.TrimEnd('\r');
                    int c = line.IndexOf(':'); if (c <= 0) continue;
                    string left = line.Substring(0, c), val = line.Substring(c + 1);
                    int sc = left.IndexOf(';');
                    string name = (sc > 0 ? left.Substring(0, sc) : left).ToUpperInvariant(), pars = sc > 0 ? left.Substring(sc + 1) : "";
                    if (!props.ContainsKey(name)) props[name] = new KeyValuePair<string, string>(pars, val);
                }
                if (!props.ContainsKey("DTSTART")) continue;
                if (props["DTSTART"].Value.Length == 8) continue;                   // all-day: no bell
                DateTime st = When(props["DTSTART"]), en;
                if (st == DateTime.MinValue) continue;
                en = props.ContainsKey("DTEND") ? When(props["DTEND"]) : st.AddHours(1);
                if (en <= st) en = st.AddMinutes(30);
                string title = props.ContainsKey("SUMMARY") ? Unescape(props["SUMMARY"].Value) : "(no title)";
                string where = props.ContainsKey("LOCATION") ? Unescape(props["LOCATION"].Value) : null;
                string all = (where ?? "") + " " + (props.ContainsKey("DESCRIPTION") ? Unescape(props["DESCRIPTION"].Value) : "") + " " + (props.ContainsKey("URL") ? props["URL"].Value : "");
                string link = FindLink(all);
                var dur = en - st;
                var starts = new List<DateTime> { st };
                if (props.ContainsKey("RRULE")) starts = Repeat(st, props["RRULE"].Value, from, to);
                var ex = new HashSet<DateTime>();
                foreach (Match xm in Regex.Matches(body, @"EXDATE[^:]*:([^\r\n]+)")) foreach (var x in xm.Groups[1].Value.Split(',')) { var d = When(new KeyValuePair<string, string>(Regex.Match(xm.Value, @"TZID=[^:;]+").Value, x.Trim())); if (d != DateTime.MinValue) ex.Add(d); }
                foreach (var s in starts)
                    if (s + dur > from && s < to && !ex.Contains(s))
                        l.Add(new SkMeeting { Start = s, End = s + dur, Title = title, Where = where, Link = link, Key = title + "|" + s.Ticks });
            }
            return l;
        }
        static readonly string[] MeetHosts = { "teams.microsoft.com", "teams.live.com", "zoom.us", "zoom.com", "meet.google.com", "webex.com", "whereby.com", "meet.jit.si" };
        static string Unescape(string s) { return s.Replace("\\n", " ").Replace("\\N", " ").Replace("\\,", ",").Replace("\\;", ";").Replace("\\\\", "\\").Trim(); }
        public static string FindLink(string s)
        {
            // only links whose real address is a meeting service (not one that just mentions it somewhere in the link)
            foreach (Match m in Regex.Matches(s ?? "", @"https://[^\s""<>]+", RegexOptions.IgnoreCase))
            {
                string v = m.Value.TrimEnd('.', ',', ')', '>', ']', ';');
                Uri u;
                if (!Uri.TryCreate(v, UriKind.Absolute, out u) || u.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(u.UserInfo)) continue;
                string h = u.Host.ToLowerInvariant();
                foreach (var d in MeetHosts) if (h == d || h.EndsWith("." + d)) return u.AbsoluteUri;
            }
            return null;
        }
        static DateTime When(KeyValuePair<string, string> p)
        {
            string v = p.Value.Trim();
            DateTime d;
            if (v.EndsWith("Z") && DateTime.TryParseExact(v, "yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out d)) return d.ToLocalTime();
            if (!DateTime.TryParseExact(v, "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
            {
                if (DateTime.TryParseExact(v, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return d;
                return DateTime.MinValue;
            }
            var tz = Regex.Match(p.Key ?? "", @"TZID=""?([^"";:]+)");
            if (tz.Success)
            {
                try { var z = TimeZoneInfo.FindSystemTimeZoneById(tz.Groups[1].Value); return TimeZoneInfo.ConvertTime(d, z, TimeZoneInfo.Local); }
                catch { }
                var win = IanaToWindows(tz.Groups[1].Value);
                if (win != null) { try { var z = TimeZoneInfo.FindSystemTimeZoneById(win); return TimeZoneInfo.ConvertTime(d, z, TimeZoneInfo.Local); } catch { } }
            }
            return d;     // floating time: as written
        }
        static string IanaToWindows(string iana)
        {
            switch (iana)
            {
                case "Asia/Ho_Chi_Minh": case "Asia/Saigon": case "Asia/Bangkok": case "Asia/Jakarta": return "SE Asia Standard Time";
                case "Asia/Tokyo": return "Tokyo Standard Time";
                case "Asia/Singapore": case "Asia/Kuala_Lumpur": return "Singapore Standard Time";
                case "Asia/Shanghai": case "Asia/Hong_Kong": return "China Standard Time";
                case "Asia/Seoul": return "Korea Standard Time";
                case "Europe/London": return "GMT Standard Time";
                case "Europe/Paris": case "Europe/Berlin": case "Europe/Amsterdam": case "Europe/Madrid": case "Europe/Rome": return "W. Europe Standard Time";
                case "America/New_York": return "Eastern Standard Time";
                case "America/Chicago": return "Central Standard Time";
                case "America/Denver": return "Mountain Standard Time";
                case "America/Los_Angeles": return "Pacific Standard Time";
                case "Australia/Sydney": return "AUS Eastern Standard Time";
                case "UTC": case "Etc/UTC": return "UTC";
            }
            return null;
        }
        static readonly string[] Days = { "SU", "MO", "TU", "WE", "TH", "FR", "SA" };
        static List<DateTime> Repeat(DateTime st, string rule, DateTime from, DateTime to)
        {
            var l = new List<DateTime>();
            var r = new Dictionary<string, string>();
            foreach (var part in rule.Split(';')) { int e = part.IndexOf('='); if (e > 0) r[part.Substring(0, e).ToUpperInvariant()] = part.Substring(e + 1); }
            string freq; r.TryGetValue("FREQ", out freq);
            int interval = 1; string iv; if (r.TryGetValue("INTERVAL", out iv)) int.TryParse(iv, out interval); if (interval < 1) interval = 1;
            int count = int.MaxValue; string cs; if (r.TryGetValue("COUNT", out cs)) int.TryParse(cs, out count);
            DateTime until = DateTime.MaxValue; string us;
            if (r.TryGetValue("UNTIL", out us)) { var u = When(new KeyValuePair<string, string>("", us.Length == 8 ? us + "T235959" : us)); if (u != DateTime.MinValue) until = u; }
            var byDay = new List<DayOfWeek>();
            string bd; if (r.TryGetValue("BYDAY", out bd)) foreach (var d in bd.Split(',')) { int i = Array.IndexOf(Days, Regex.Replace(d, @"[^A-Z]", "")); if (i >= 0) byDay.Add((DayOfWeek)i); }
            int n = 0;
            if (freq == "DAILY")
            {
                for (var d = st; d <= to && d <= until && n < count; d = d.AddDays(interval)) { n++; if (byDay.Count == 0 || byDay.Contains(d.DayOfWeek)) l.Add(d); }
            }
            else if (freq == "WEEKLY")
            {
                if (byDay.Count == 0) byDay.Add(st.DayOfWeek);
                var weekStart = st.Date.AddDays(-(((int)st.DayOfWeek + 6) % 7));
                for (var w = weekStart; w <= to && n < count; w = w.AddDays(7 * interval))
                    for (int k = 0; k < 7; k++)
                    {
                        var d = w.AddDays(k) + st.TimeOfDay;
                        if (d < st || !byDay.Contains(d.DayOfWeek)) continue;
                        if (d > until || n >= count) break;
                        n++; l.Add(d);
                    }
            }
            else if (freq == "MONTHLY" && !r.ContainsKey("BYDAY"))
            {
                for (var d = st; d <= to && d <= until && n < count; d = d.AddMonths(interval)) { n++; l.Add(d); }
            }
            else l.Add(st);
            return l;
        }
    }

    // ---------------------------------------------------------------- Outlook (only if it's already open; never starts it)
    static class SkOutlook
    {
        static object Get(object o, string name) { return o.GetType().InvokeMember(name, System.Reflection.BindingFlags.GetProperty, null, o, null); }
        static object Call(object o, string name, params object[] a) { return o.GetType().InvokeMember(name, System.Reflection.BindingFlags.InvokeMethod, null, o, a); }
        public static List<SkMeeting> Today()
        {
            var l = new List<SkMeeting>();
            if (Process.GetProcessesByName("OUTLOOK").Length == 0) return l;
            object app = Marshal.GetActiveObject("Outlook.Application");
            object ns = Call(app, "GetNamespace", "MAPI");
            object folder = Call(ns, "GetDefaultFolder", 9);          // the calendar
            object items = Get(folder, "Items");
            items.GetType().InvokeMember("IncludeRecurrences", System.Reflection.BindingFlags.SetProperty, null, items, new object[] { true });
            Call(items, "Sort", "[Start]");
            var from = DateTime.Now.AddHours(-2); var to = DateTime.Now.AddDays(1);
            string f = "[Start] <= '" + to.ToString("g", CultureInfo.CurrentCulture) + "' AND [End] >= '" + from.ToString("g", CultureInfo.CurrentCulture) + "'";
            object found = Call(items, "Restrict", f);
            int n = 0;
            foreach (object it in (System.Collections.IEnumerable)found)
            {
                if (++n > 60) break;
                try
                {
                    if ((bool)Get(it, "AllDayEvent")) continue;
                    var st = (DateTime)Get(it, "Start"); var en = (DateTime)Get(it, "End");
                    if (en < from || st > to) continue;
                    string title = Get(it, "Subject") as string, where = Get(it, "Location") as string, body = null;
                    try { body = Get(it, "Body") as string; } catch { }
                    l.Add(new SkMeeting { Start = st, End = en, Title = string.IsNullOrEmpty(title) ? "(no title)" : title, Where = where, Link = SkIcs.FindLink((where ?? "") + " " + (body ?? "")), Key = "ol|" + title + "|" + st.Ticks });
                }
                catch { }
            }
            return l;
        }
    }
}
