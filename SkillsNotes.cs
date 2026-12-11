// SkillsNotes.cs - notes, a to-do list, and the lunar calendar (âm lịch). Part of Desktop Penguins (see the build line in DesktopPenguins.cs).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace DesktopPenguins
{
    // Vietnamese lunar calendar (âm lịch), worked out from the moon and sun (Hồ Ngọc Đức's method, UTC+7)
    static class AmLich
    {
        const double Tz = 7;
        static int Jd(int dd, int mm, int yy)
        {
            int a = (14 - mm) / 12, y = yy + 4800 - a, m = mm + 12 * a - 3;
            int jd = dd + (153 * m + 2) / 5 + 365 * y + y / 4 - y / 100 + y / 400 - 32045;
            if (jd < 2299161) jd = dd + (153 * m + 2) / 5 + 365 * y + y / 4 - 32083;
            return jd;
        }
        static double NewMoon(int k)
        {
            double T = k / 1236.85, T2 = T * T, T3 = T2 * T, dr = Math.PI / 180;
            double jd1 = 2415020.75933 + 29.53058868 * k + 0.0001178 * T2 - 0.000000155 * T3;
            jd1 += 0.00033 * Math.Sin((166.56 + 132.87 * T - 0.009173 * T2) * dr);
            double M = 359.2242 + 29.10535608 * k - 0.0000333 * T2 - 0.00000347 * T3;
            double Mpr = 306.0253 + 385.81691806 * k + 0.0107306 * T2 + 0.00001236 * T3;
            double F = 21.2964 + 390.67050646 * k - 0.0016528 * T2 - 0.00000239 * T3;
            double c1 = (0.1734 - 0.000393 * T) * Math.Sin(M * dr) + 0.0021 * Math.Sin(2 * dr * M);
            c1 = c1 - 0.4068 * Math.Sin(Mpr * dr) + 0.0161 * Math.Sin(dr * 2 * Mpr);
            c1 = c1 - 0.0004 * Math.Sin(dr * 3 * Mpr);
            c1 = c1 + 0.0104 * Math.Sin(dr * 2 * F) - 0.0051 * Math.Sin(dr * (M + Mpr));
            c1 = c1 - 0.0074 * Math.Sin(dr * (M - Mpr)) + 0.0004 * Math.Sin(dr * (2 * F + M));
            c1 = c1 - 0.0004 * Math.Sin(dr * (2 * F - M)) - 0.0006 * Math.Sin(dr * (2 * F + Mpr));
            c1 = c1 + 0.0010 * Math.Sin(dr * (2 * F - Mpr)) + 0.0005 * Math.Sin(dr * (2 * Mpr + M));
            double dt = T < -11 ? 0.001 + 0.000839 * T + 0.0002261 * T2 - 0.00000845 * T3 - 0.000000081 * T * T3
                                : -0.000278 + 0.000265 * T + 0.000262 * T2;
            return jd1 + c1 - dt;
        }
        static double SunLong(double jdn)
        {
            double T = (jdn - 2451545.0) / 36525, T2 = T * T, dr = Math.PI / 180;
            double M = 357.52910 + 35999.05030 * T - 0.0001559 * T2 - 0.00000048 * T * T2;
            double L0 = 280.46645 + 36000.76983 * T + 0.0003032 * T2;
            double DL = (1.914600 - 0.004817 * T - 0.000014 * T2) * Math.Sin(dr * M);
            DL += (0.019993 - 0.000101 * T) * Math.Sin(dr * 2 * M) + 0.000290 * Math.Sin(dr * 3 * M);
            double L = (L0 + DL) * dr;
            return L - Math.PI * 2 * Math.Floor(L / (Math.PI * 2));
        }
        static int NewMoonDay(int k) { return (int)Math.Floor(NewMoon(k) + 0.5 + Tz / 24); }
        static int SunLongDay(int dayNumber) { return (int)Math.Floor(SunLong(dayNumber - 0.5 - Tz / 24) / Math.PI * 6); }
        static int Month11(int yy)
        {
            int off = Jd(31, 12, yy) - 2415021;
            int k = (int)Math.Floor(off / 29.530588853);
            int nm = NewMoonDay(k);
            if (SunLongDay(nm) >= 9) nm = NewMoonDay(k - 1);
            return nm;
        }
        static int LeapOffset(int a11)
        {
            int k = (int)Math.Floor((a11 - 2415021.076998695) / 29.530588853 + 0.5);
            int last, i = 1, arc = SunLongDay(NewMoonDay(k + i));
            do { last = arc; i++; arc = SunLongDay(NewMoonDay(k + i)); } while (arc != last && i < 14);
            return i - 1;
        }
        public struct Day { public int D, M, Y; public bool Leap; }
        static int cacheKey = -1; static Day cacheVal;
        public static Day Of(DateTime date)
        {
            int dn = Jd(date.Day, date.Month, date.Year);
            if (dn == cacheKey) return cacheVal;
            int k = (int)Math.Floor((dn - 2415021.076998695) / 29.530588853);
            int ms = NewMoonDay(k + 1);
            if (ms > dn) ms = NewMoonDay(k);
            int a11 = Month11(date.Year), b11 = a11, ly;
            if (a11 >= ms) { ly = date.Year; a11 = Month11(date.Year - 1); }
            else { ly = date.Year + 1; b11 = Month11(date.Year + 1); }
            var r = new Day { D = dn - ms + 1 };
            int diff = (int)Math.Floor((ms - a11) / 29.0);
            r.M = diff + 11;
            if (b11 - a11 > 365)
            {
                int lmd = LeapOffset(a11);
                if (diff >= lmd) { r.M = diff + 10; if (diff == lmd) r.Leap = true; }
            }
            if (r.M > 12) r.M -= 12;
            if (r.M >= 11 && diff < 4) ly -= 1;
            r.Y = ly;
            cacheKey = dn; cacheVal = r;
            return r;
        }
        static readonly string[] Can = { "Giáp", "Ất", "Bính", "Đinh", "Mậu", "Kỷ", "Canh", "Tân", "Nhâm", "Quý" };
        static readonly string[] Chi = { "Tý", "Sửu", "Dần", "Mão", "Thìn", "Tỵ", "Ngọ", "Mùi", "Thân", "Dậu", "Tuất", "Hợi" };
        public static string YearName(int y) { return Can[(y + 6) % 10] + " " + Chi[(y + 8) % 12]; }
        public static string Short(DateTime d) { var l = Of(d); return l.D + "/" + l.M + (l.Leap ? "n" : "") + " âm"; }
        public static string Long(DateTime d)
        {
            var l = Of(d);
            string day = l.D <= 10 ? "mùng " + l.D : l.D == 15 ? "rằm" : "ngày " + l.D;
            return day + " tháng " + (l.M == 1 ? "Giêng" : l.M == 12 ? "Chạp" : l.M.ToString()) + (l.Leap ? " nhuận" : "") + ", năm " + YearName(l.Y);
        }
        // the next Tết (1 tháng Giêng), for a countdown
        public static DateTime NextTet(DateTime from)
        {
            for (var d = from.Date; d < from.Date.AddDays(400); d = d.AddDays(1)) { var l = Of(d); if (l.D == 1 && l.M == 1 && !l.Leap) return d; }
            return from.Date;
        }
    }

    partial class PenguinApp
    {
        // ================================================================ notes (Juniper keeps them) and the to-do list (Pip ticks them off)
        class SkNote { public string Text; public DateTime When; public long Id; }
        class SkTodo { public string Text; public bool Done; public long Id; }
        List<SkNote> skNotes;
        List<SkTodo> skTodos;
        SkNote noteBin; SkTodo todoBin;      // the last one taken off, to bring back
        void NotesLoad()
        {
            if (skNotes != null) return;
            skNotes = new List<SkNote>(); skTodos = new List<SkTodo>();
            foreach (var r in SkGetRows("Notes")) if (r.Length >= 2) { long id; long.TryParse(r[1], out id); skNotes.Add(new SkNote { Text = r[0], Id = id, When = D(r[1]) }); }
            foreach (var r in SkGetRows("Todos")) if (r.Length >= 3) { long id; long.TryParse(r[2], out id); skTodos.Add(new SkTodo { Text = r[0], Done = r[1] == "1", Id = id }); }
        }
        void NotesSave() { var l = new List<string[]>(); foreach (var n in skNotes) l.Add(new[] { n.Text, T(n.When) }); SkSetRows("Notes", l); }
        void TodosSave() { var l = new List<string[]>(); foreach (var t in skTodos) l.Add(new[] { t.Text, t.Done ? "1" : "0", t.Id.ToString() }); SkSetRows("Todos", l); }
        static long NewId() { return DateTime.UtcNow.Ticks; }

        // Notes are plain .txt files in Documents\Penguin Notes, so Notepad (or anything) can open them; edits either way show up here
        static string DefaultNotesDir() { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Sk.P("Penguin Notes", "Helper Notes")); }
        string notesDirSet, notesMoveFrom;
        string NotesDir()
        {
            if (notesDirSet == null) notesDirSet = SkGet("NotesDir", "");
            return notesDirSet.Length > 0 ? notesDirSet : DefaultNotesDir();
        }
        void SetNotesDir(string dir)
        {
            string old = NotesDir();
            notesDirSet = string.Equals(Path.GetFullPath(dir).TrimEnd('\\'), DefaultNotesDir(), StringComparison.OrdinalIgnoreCase) ? "" : dir;
            SkSet("NotesDir", notesDirSet);
            if (notesWatch != null) { notesWatch.Dispose(); notesWatch = null; }
            NotesWatch();
            notesMoveFrom = null;
            try { if (!string.Equals(old.TrimEnd('\\'), NotesDir().TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) && Directory.Exists(old) && Directory.GetFiles(old, "*.txt").Length > 0) notesMoveFrom = old; } catch { }
        }
        void PickNotesDir()
        {
            if (skBox == null) return;
            skBox.Hold = true;
            try
            {
                using (var d = new FolderBrowserDialog { Description = "Where should the notes be kept?", ShowNewFolderButton = true })
                {
                    if (Directory.Exists(NotesDir())) d.SelectedPath = NotesDir();
                    if (d.ShowDialog(skBox) == DialogResult.OK && d.SelectedPath.Length > 0) SetNotesDir(d.SelectedPath);
                }
            }
            finally { skBox.Hold = false; skBox.Activate(); }
        }
        void MoveNotes()
        {   // move (not copy) the .txt notes from the old folder into the new one; nothing is deleted
            string from = notesMoveFrom; notesMoveFrom = null;
            if (from == null) return;
            int n = 0, fail = 0;
            try
            {
                Directory.CreateDirectory(NotesDir());
                foreach (var f in Directory.GetFiles(from, "*.txt"))
                {
                    string name = Path.GetFileNameWithoutExtension(f), dest = Path.Combine(NotesDir(), name + ".txt");
                    for (int i = 2; File.Exists(dest); i++) dest = Path.Combine(NotesDir(), name + " (" + i + ").txt");
                    try { File.Move(f, dest); n++; } catch { fail++; }
                }
            }
            catch { fail++; }
            SkShow("Juniper", "Moved " + n + " note" + (n == 1 ? "" : "s"), fail > 0 ? fail + " couldn't be moved (open somewhere?)" : "they're in the new folder now", 4, null, null, false);
        }
        void NotesFolderRows(List<SkRow> rows)
        {
            rows.Add(new SkRow { Head = true, Title = "NOTES" });
            bool custom = SkGet("NotesDir", "").Length > 0;
            var r = new SkRow { Who = "Juniper", Icon = "\uE8B7", Id = "notes folder", Title = "Notes folder" + (custom ? "" : " (the usual one)"), Sub = NotesDir(), Click = delegate { Launch(NotesDir()); } };
            r.Btn("Change…", delegate { PickNotesDir(); });
            if (custom) r.Btn("Default", delegate { SetNotesDir(DefaultNotesDir()); });
            rows.Add(r);
            if (notesMoveFrom != null)
            {
                int c = 0; try { c = Directory.GetFiles(notesMoveFrom, "*.txt").Length; } catch { }
                rows.Add(new SkRow { Who = "Juniper", Icon = "\uE8DE", IconColor = Sk.Ice, Title = "Move the " + c + " note" + (c == 1 ? "" : "s") + " from the old folder?", Sub = notesMoveFrom }
                         .Btn("Move them", delegate { MoveNotes(); }).Btn("Leave them", delegate { notesMoveFrom = null; }));
            }
        }
        public bool SkDropEats(string page) { return SkCanon(page) == "pc" && Sub("pc", 2) == 1; }
        public void SkEatDrop(string[] files) { BeginInvokeLater(delegate { AskEat(new List<string>(files), "Mochi"); }); }
        class SkNoteFile { public string File, Text; public DateTime When; }
        FileSystemWatcher notesWatch;
        volatile bool notesDirty;
        string noteAsk;                      // the note waiting for "remove it?"
        static readonly System.Text.Encoding Utf8 = new System.Text.UTF8Encoding(false);
        void NotesWatch()
        {
            if (notesWatch != null || !Directory.Exists(NotesDir())) return;
            try
            {
                notesWatch = new FileSystemWatcher(NotesDir(), "*.txt") { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size };
                FileSystemEventHandler h = delegate { notesDirty = true; };
                notesWatch.Changed += h; notesWatch.Created += h; notesWatch.Deleted += h; notesWatch.Renamed += delegate { notesDirty = true; };
                notesWatch.EnableRaisingEvents = true;
            }
            catch { notesWatch = null; }
        }
        void NotesTick()
        {   // something changed the files (Notepad saved, a file was added): redraw the page if it's open
            if (!notesDirty || ticks % 10 != 0) return;
            notesDirty = false;
            if (skBox != null && !skBox.IsDisposed && skBox.Visible && !skBox.Typed && skBox.Page == "notes") skBox.Rebuild(true);
        }
        void NotesMigrate()
        {   // notes from before they were files: write each one out, once
            NotesLoad();
            if (skNotes.Count == 0) return;
            try
            {
                Directory.CreateDirectory(NotesDir());
                foreach (var n in skNotes) { string f = NewNoteFile(n.Text); File.WriteAllText(f, n.Text.Replace("\n", "\r\n"), Utf8); File.SetLastWriteTime(f, n.When); }
                skNotes.Clear(); SkSet("Notes", "");
            }
            catch { }
        }
        string NewNoteFile(string text)
        {
            string name = FirstLine(text).TrimEnd('…');
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c.ToString(), "");
            name = name.Trim().TrimEnd('.');
            if (name.Length > 40) name = name.Substring(0, 40).Trim();
            if (name.Length == 0) name = "Note " + DateTime.Now.ToString("yyyy-MM-dd HH.mm");
            string f = Path.Combine(NotesDir(), name + ".txt");
            for (int i = 2; File.Exists(f); i++) f = Path.Combine(NotesDir(), name + " (" + i + ").txt");
            return f;
        }
        List<SkNoteFile> NoteFiles()
        {
            var l = new List<SkNoteFile>();
            if (!Directory.Exists(NotesDir())) return l;
            foreach (var f in Directory.GetFiles(NotesDir(), "*.txt"))
                try
                {
                    var fi = new FileInfo(f);
                    string t;
                    if (fi.Length > 65536) using (var r = new StreamReader(f, true)) { var buf = new char[4000]; int n = r.Read(buf, 0, buf.Length); t = new string(buf, 0, n); }
                    else t = File.ReadAllText(f);
                    l.Add(new SkNoteFile { File = f, Text = t.Replace("\r\n", "\n"), When = fi.LastWriteTime });
                }
                catch { }
            l.Sort((a, b) => b.When.CompareTo(a.When));
            return l;
        }
        void Notepad(string file)
        {
            try { System.Diagnostics.Process.Start("notepad.exe", "\"" + file + "\""); }
            catch (Exception ex) { SkShow("Juniper", "Couldn't open Notepad", ex.Message, 5, null, null, false); }
        }
        void NotesPart(List<SkRow> rows)
        {
            NotesMigrate();
            NotesWatch();
            rows.Add(new SkRow { Who = "Juniper", Icon = Sk.IAdd, Primary = true, Title = "New note…", Sub = "write it here; it's saved as a .txt file", Click = delegate {
                var s = AskLong("New note", "Enter for a new line · Ctrl+Enter to keep it", "");
                if (s == null) return;
                try { Directory.CreateDirectory(NotesDir()); File.WriteAllText(NewNoteFile(s), s.Replace("\n", "\r\n"), Utf8); NotesWatch(); }
                catch (Exception ex) { SkShow("Juniper", "Couldn't save the note", ex.Message, 5, null, null, false); } } });
            rows.Add(new SkRow { Who = "Juniper", Icon = "\uE8A7", Title = "New note in Notepad", Sub = "opens an empty note in Notepad; save it there and it shows up here", Leave = true, Click = delegate {
                try { Directory.CreateDirectory(NotesDir()); string f = NewNoteFile(""); File.WriteAllText(f, "", Utf8); NotesWatch(); Notepad(f); }
                catch (Exception ex) { SkShow("Juniper", "Couldn't make the note", ex.Message, 5, null, null, false); } } });
            var files = NoteFiles();
            if (files.Count > 0) rows.Add(new SkRow { Head = true, Title = "NOTES (" + files.Count + ")" });
            foreach (var n0 in files)
            {
                var n = n0;
                string name = Path.GetFileNameWithoutExtension(n.File);
                if (noteAsk == n.File)
                {
                    rows.Add(new SkRow { Icon = Sk.IBin, IconColor = Sk.Red, Title = "Remove “" + name + "”?", Sub = "it goes to the Recycle Bin, so you can get it back" }
                             .Btn("Remove", delegate { noteAsk = null; if (!Recycle(n.File)) SkShow("Juniper", "Couldn't remove it", "is it open somewhere?", 4, null, null, false); })
                             .Btn("Keep", delegate { noteAsk = null; }));
                    continue;
                }
                string first = FirstLine(n.Text), rest = Rest(n.Text);
                var r = new SkRow { Icon = "\uE70B", Id = "note " + Path.GetFileName(n.File), Title = first.Length > 0 ? first : name + " (empty)",
                                    Sub = (rest.Length > 0 ? rest + " · " : "") + When(n.When),
                                    Click = delegate {
                                        var s = AskLong("Edit the note", name + ".txt · Ctrl+Enter to keep it", n.Text);
                                        if (s == null || s == n.Text.Trim()) return;
                                        try { File.WriteAllText(n.File, s.Replace("\n", "\r\n"), Utf8); }
                                        catch (Exception ex) { SkShow("Juniper", "Couldn't save the note", ex.Message, 5, null, null, false); } },
                                    Close = delegate { noteAsk = n.File; } };
                r.Btn("Notepad", delegate { Notepad(n.File); });
                r.Btn(Sk.ICopy, delegate { SkCopy(n.Text.Trim(), "Juniper", "Copied the note"); });
                rows.Add(r);
            }
            rows.Add(new SkRow { Who = "Juniper", Icon = Sk.IOpen, IconColor = Sk.Dim, Title = "Open the notes folder", Sub = NotesDir(), Click = delegate { Launch(NotesDir()); } });
        }
        void TodoPart(List<SkRow> rows)
        {
            NotesLoad();
            rows.Add(new SkRow { Who = "Pip", Icon = Sk.IAdd, Primary = true, Title = "Add a task…", Sub = "several at once: put ; between them", Click = delegate {
                var s = Ask("What needs doing?", "e.g. buy milk; call the bank", "");
                if (s == null) return;
                foreach (var part in s.Split(';')) { string p = part.Trim(); if (p.Length > 0) { int at = skTodos.FindIndex(x => x.Done); skTodos.Insert(at < 0 ? skTodos.Count : at, new SkTodo { Text = p, Id = NewId() + skTodos.Count }); } }
                TodosSave(); } });
            if (todoBin != null) { var tb = todoBin; rows.Add(new SkRow { Icon = Sk.IRefresh, IconColor = Sk.Dim, Title = "Bring back: " + tb.Text, Click = delegate { skTodos.Insert(0, tb); todoBin = null; TodosSave(); } }); }
            int open = skTodos.FindAll(x => !x.Done).Count, done = skTodos.Count - open;
            if (open > 0) rows.Add(new SkRow { Head = true, Title = "TO DO (" + open + ")" });
            foreach (var t0 in skTodos.FindAll(x => !x.Done)) rows.Add(TodoRow(t0));
            if (done > 0)
            {
                rows.Add(new SkRow { Head = true, Title = "DONE" });
                foreach (var t0 in skTodos.FindAll(x => x.Done)) rows.Add(TodoRow(t0));
                rows.Add(new SkRow { Icon = Sk.IClose, IconColor = Sk.Dim, Title = "Clear the done ones", Sub = done + " ticked off", Click = delegate { skTodos.RemoveAll(x => x.Done); TodosSave(); } });
            }
            if (skTodos.Count == 0) rows.Add(new SkRow { Icon = "\uE73E", IconColor = Sk.Green, Title = "Nothing to do", Sub = "lovely" });
        }
        SkRow TodoRow(SkTodo t0)
        {
            var t = t0;
            var r = new SkRow { Icon = t.Done ? "\uE73E" : "\uE739", IconColor = t.Done ? Sk.Green : Sk.Gold, Id = "todo " + t.Id, Title = t.Text, Sub = t.Done ? "done · click to undo" : null,
                                Click = delegate {
                                    t.Done = !t.Done; skTodos.Remove(t);
                                    if (t.Done) skTodos.Add(t); else { int at = skTodos.FindIndex(x => x.Done); skTodos.Insert(at < 0 ? skTodos.Count : at, t); }
                                    TodosSave();
                                    if (t.Done && skTodos.TrueForAll(x => x.Done)) SkShow("Pip", "All done!", "every task ticked off", 4, null, null, false);
                                },
                                Close = delegate { skTodos.Remove(t); todoBin = t; TodosSave(); } };
            if (!t.Done)
            {
                r.Btn(Sk.IBell, delegate { mRemindCustom = t.Text; SkPickSub("reminders"); if (skBox != null) skBox.Go("time"); });
                r.Btn("\uE70F", delegate { var s = Ask("Change the task", null, t.Text); if (s != null) { t.Text = s; TodosSave(); } });
            }
            return r;
        }
        void TodoHome(List<SkRow> rows)
        {
            NotesLoad();
            var open = skTodos.FindAll(x => !x.Done);
            if (open.Count == 0) return;
            rows.Add(new SkRow { Who = "Pip", Icon = "\uE73A", Title = open.Count == 1 ? "1 thing to do" : open.Count + " things to do", Sub = open[0].Text + (open.Count > 1 ? " · …" : ""),
                                 Click = delegate { SkPickSub("todo"); skBox.Go("notes"); } });
        }
        static string FirstLine(string s) { s = (s ?? "").Trim(); int i = s.IndexOf('\n'); s = (i < 0 ? s : s.Substring(0, i)).Trim(); return s.Length > 70 ? s.Substring(0, 70) + "…" : s; }
        static string Rest(string s) { s = (s ?? "").Trim(); int i = s.IndexOf('\n'); if (i < 0) return ""; s = s.Substring(i + 1).Replace("\r", "").Replace("\n", " · ").Trim(); return s.Length > 60 ? s.Substring(0, 60) + "…" : s; }
        string AskLong(string title, string hint, string initial) { return skBox != null && !skBox.IsDisposed ? skBox.Ask(title, hint, initial, 6) : null; }

        // ================================================================ the lunar calendar on the Calendar tab
        void LunarRows(List<SkRow> rows)
        {
            var today = DateTime.Today;
            var tet = AmLich.NextTet(today.AddDays(1));
            int days = (int)(tet - today).TotalDays;
            rows.Add(new SkRow { Who = "Pip", Icon = "\uE734", Title = "Tết " + AmLich.YearName(AmLich.Of(tet).Y) + " in " + days + " day" + (days == 1 ? "" : "s"), Sub = tet.ToString("dddd d MMMM yyyy") });
        }
    }
}
