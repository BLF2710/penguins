// SkillsMenu.cs - the tools menu's pages, every one usable by clicking alone (typing is optional), plus two switches:
// put the penguins away (the tools keep working, cards come from the menu button), and line them up on the taskbar,
// standing still, so they're easy to click. Part of Desktop Penguins (see the build line in DesktopPenguins.cs).

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DesktopPenguins
{
    partial class PenguinApp
    {
        bool fsNow;                       // something's fullscreen: the tools hide too
        bool penguinsOff, lineupOn, skSearch = true;
        readonly object lineupJob = new object();
        ToolStripMenuItem penguinsItem, lineupItem;

        public bool SkSearchBar { get { return skSearch; } }
        bool SkPenguinsOff() { return penguinsOff; }
        bool SkLineup() { return lineupOn && !penguinsOff; }

        void MenuInit()
        {
            penguinsOff = SkGet("PenguinsOff", "0") == "1";
            lineupOn = SkGet("Lineup", "0") == "1";
            skSearch = SkGet("Search", "1") == "1";
            PersonalLoad();
            hotkeyOn = SkGet("RightCtrl", "1") == "1";
            HotkeyStart();
            if (Sk.Plain) { penguinsOff = true; lineupOn = false; return; }      // Desktop Helper: there are no penguins
            penguinsItem = new ToolStripMenuItem("Penguins on the desktop") { Checked = !penguinsOff, CheckOnClick = true };
            penguinsItem.CheckedChanged += delegate { if (penguinsItem.Checked == penguinsOff) SkSetPenguinsOff(!penguinsItem.Checked); };
            lineupItem = new ToolStripMenuItem("Line them up on the taskbar") { Checked = lineupOn, CheckOnClick = true };
            lineupItem.CheckedChanged += delegate { if (lineupItem.Checked != lineupOn) SkSetLineup(lineupItem.Checked); };
            menu.Items.Insert(4, penguinsItem);
            menu.Items.Insert(5, lineupItem);
        }

        // ================================================================ the penguins away / back
        void SkSetPenguinsOff(bool off)
        {
            penguinsOff = off;
            SkSet("PenguinsOff", off ? "1" : "0");
            if (penguinsItem != null && penguinsItem.Checked == off) penguinsItem.Checked = !off;
            if (off && skRing != null) { skRing.Close(); skRing = null; }
            // (the next tick hides or shows them; the tools carry on either way)
        }

        // ================================================================ lined up on the taskbar, standing still
        static readonly string[] LineOrder = { "Pebble", "Waddles", "Wobble", "Puddle", "Ziggy", "Pip", "Bubbles", "Juniper", "Bolt", "Doodle", "Mochi", "Pearl" };
        void SkSetLineup(bool on)
        {
            lineupOn = on;
            SkSet("Lineup", on ? "1" : "0");
            if (lineupItem != null && lineupItem.Checked != on) lineupItem.Checked = on;
            if (on) { if (!hiddenFs) ClearStage(); }
            else foreach (var p in penguins) if (p.Job == lineupJob) { p.Job = null; if (p.State == LOOK || p.State == GOTO) { p.State = LOOK; p.Timer = 20 + rnd.Next(60); } }
        }
        void LineupTick()
        {
            if (!SkLineup() || hiddenFs || ticks % 6 != 2 || workAreas.Length == 0) return;
            var line = new List<Penguin>();
            foreach (var p in penguins) if (p.State != OFF) line.Add(p);
            line.Sort((a, b) =>
            {
                int ia = Array.IndexOf(LineOrder, a.Name), ib = Array.IndexOf(LineOrder, b.Name);
                if (ia < 0) ia = 100; if (ib < 0) ib = 100;
                return ia != ib ? ia.CompareTo(ib) : string.CompareOrdinal(a.Name, b.Name);
            });
            var prim = Screen.PrimaryScreen.WorkingArea;
            var wa = WorkAreaAt(Zoom.Wld(prim.Left + prim.Width / 2));
            float gap = line.Count > 12 ? 40 : 46;
            float x0 = wa.Left + wa.Width / 2f - (line.Count - 1) * gap / 2f;
            for (int i = 0; i < line.Count; i++)
            {
                var p = line[i];
                float spot = x0 + i * gap;
                int face = spot < wa.Left + wa.Width / 2f ? 1 : -1;      // turned a little towards the middle
                if (p.State == HELD || p.State == THROWN || p.State == FALL || p.State == SUMMON || p.State == FLY) continue;   // let it land first
                if (p.Job != lineupJob && p.Job != null && p.Job != errandJob) continue;                   // finishing something
                bool there = Math.Abs(p.X - spot) < 4 && p.OnFloor;
                if (there)
                {
                    if (p.State != LOOK) { p.State = LOOK; p.Tick = 0; }
                    p.Job = lineupJob; p.Dir = face; p.Timer = Math.Max(p.Timer, 90);
                    continue;
                }
                bool going = p.Job == lineupJob && p.State == GOTO && Math.Abs(p.TargetX - spot) < 2;
                if (!going) SendTo(p, lineupJob, spot, face, LOOK);
            }
        }

        // ================================================================ the pages (all clickable)
        int mTimerMin = 10, mAlarmMins = -1, mRemindMin = 20, mRemindText;
        string mRemindCustom, mCalc = "";
        List<string> mLastPick;
        static readonly string[] RemindTexts = { "Reminder", "Stretch", "Drink some water", "Check the oven", "Call back", "Take the washing out", "Stand up and move", "Check the email" };
        string RemindText { get { return mRemindCustom ?? RemindTexts[mRemindText]; } }
        string Ask(string title, string hint, string initial) { return skBox != null && !skBox.IsDisposed ? skBox.Ask(title, hint, initial) : null; }

        bool PageRows(List<SkRow> rows, string lo)
        {   // on the pages, clicking does the thing and the menu stays open (apps that open take the focus, which closes it)
            if (!PageRows0(rows, lo)) return false;
            QuickLoad();
            for (int i = rows.Count - 1; i >= 0; i--)        // a heading with nothing under it goes
                if (rows[i].Head && (i == rows.Count - 1 || rows[i + 1].Head)) rows.RemoveAt(i);
            foreach (var r in rows)
            {
                if (!r.Leave) r.Stay = true;
                if (skPins.Count > 0 && Quickable(r.From ?? lo, r) && skPins.Contains(QKey(r.From ?? lo, r))) r.Pinned = true;
            }
            return true;
        }
        bool PageRows0(List<SkRow> rows, string lo)
        {
            if (lo == "music") { MusicRows(rows); return true; }
            if (lo == "apps") { FavRows(rows, true); return true; }
            if (lo == "web" || lo == "sites" || lo == "websites" || lo == "history") { WebPage(rows); return true; }
            switch (SkCanon(lo))
            {
                case "time": return Subs(rows, "time", new[] { "Timers", "Stopwatch", "Reminders" }, i => { if (i == 0) TimerPage(rows); else if (i == 1) StopwatchPart(rows); else RemindPage(rows); });
                case "notes": return Subs(rows, "notes", new[] { "Notes", "To-do" }, i => { if (i == 0) NotesPart(rows); else TodoPart(rows); });
                case "calendar": return Subs(rows, "calendar", new[] { "Clocks", "Meetings" }, i => { if (i == 0) CalendarPage(rows); else MeetingPage(rows); });
                case "screen": return Subs(rows, "screen", new[] { "Capture", "Clipboard" }, i => { if (i == 0) ScreenPage(rows); else ClipRows(rows); });
                case "pc": return Subs(rows, "pc", new[] { "Controls", "Clean up" }, i => { if (i == 0) ActionRows(rows); else CleanPage(rows); });
                case "settings":
                    if (Sk.Plain) { PersonalPage(rows); PlainExtras(rows); return true; }
                    return Subs(rows, "settings", new[] { "Menu", "Penguins" }, i => { if (i == 0) PersonalPage(rows); else SettingsPage(rows); });
            }
            switch (lo)
            {
                case "home": HomePage(rows); return true;
                case "calc": case "calculator": case "maths": case "math": case "=": CalcPage(rows); return true;
                case "weather": case "forecast": case "w": WeatherRows(rows, null); return true;
                case "date": ClockRows(rows); return true;
                case "fun": case "coin": case "dice": case "roll": case "pick": FunPage(rows); return true;
                case "performance": case "perf": case "cpu": case "ram": case "battery": PcRows(rows); return true;
            }
            return false;
        }

        // ================================================================ Home: what you put there, and the sections that fill themselves
        static readonly string[][] HomeAutos =
        {   // key, name, what it shows, icon
            new[] { "@going", "Going on", "timers, the stopwatch, reminders, quiet time", Sk.IClock },
            new[] { "@playing", "Playing", "music and video controls", Sk.IPlay },
            new[] { "@next", "Next up", "your next meeting (within 12 hours)", Sk.ICalendar },
            new[] { "@download", "Just downloaded", "the newest download, for 30 minutes", Sk.IDownload },
            new[] { "@shelf", "Favourite apps", "the first 4 apps from the Apps tab", Sk.IApps },
            new[] { "@todo", "To-do", "how many things are left", "\uE73A" },
            new[] { "@often", "You use these a lot", "learned from what you click", Sk.IStar },
        };
        List<string> skHome; List<string> skHomeOff;
        void HomeLoad()
        {
            QuickLoad();
            if (skHome == null)
            {
                skHome = new List<string>();
                foreach (var r in SkGetRows("HomeOrder")) if (r.Length == 1 && r[0].Length > 0 && !skHome.Contains(r[0])) skHome.Add(r[0].StartsWith("@") ? r[0] : CanonKey(r[0]));
                if (skHome.Count == 0) { skHome.Add("@going"); skHome.AddRange(skPins); }       // (Quick's pins become Home's)
                skHomeOff = new List<string>(SkGet("HomeOff", "@often").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            }
            foreach (var a in HomeAutos) if (!skHome.Contains(a[0])) skHome.Add(a[0]);
            skHome.RemoveAll(k => !k.StartsWith("@") ? !skPins.Contains(k) : !Array.Exists(HomeAutos, a => a[0] == k));
            foreach (var p in skPins) if (!skHome.Contains(p)) skHome.Insert(LastPickAt() + 1, p);
        }
        int LastPickAt()
        {   // where a new pick goes: after the last pick, or after "Going on"
            int at = skHome.FindLastIndex(k => !k.StartsWith("@"));
            return at >= 0 ? at : skHome.IndexOf("@going");
        }
        void SaveHome()
        {
            var l = new List<string[]>(); foreach (var k in skHome) l.Add(new[] { k });
            SkSetRows("HomeOrder", l); SkSet("HomeOff", string.Join(",", skHomeOff.ToArray()));
        }
        Func<string, SkRow> PickFinder()
        {   // builds the live row a pick points at (from its tab, every part of it)
            var built = new Dictionary<string, List<SkRow>>();
            return key =>
            {
                int cut = key.IndexOf('\u0001'); if (cut < 0) return null;
                string page = key.Substring(0, cut), id = key.Substring(cut + 1);
                List<SkRow> l;
                if (!built.TryGetValue(page, out l)) { l = new List<SkRow>(); skAllSubs = true; try { if (!PageRows0(l, page)) l = SkRows(page); } catch { } finally { skAllSubs = false; } built[page] = l; }
                var r = l.Find(x => Quickable(page, x) && (x.Id ?? x.Title) == id);
                if (r != null) r.From = page;
                return r;
            };
        }
        void HomePage(List<SkRow> rows)
        {
            HomeLoad();
            var find = PickFinder();
            int n0 = rows.Count; bool inPicks = false, anyPick = false;
            foreach (var k in skHome)
            {
                if (k.StartsWith("@"))
                {
                    inPicks = false;
                    if (skHomeOff.Contains(k)) continue;
                    switch (k)
                    {
                        case "@going": HomeGoing(rows); break;
                        case "@playing": HomePlaying(rows); break;
                        case "@next": HomeNext(rows); break;
                        case "@download": HomeDownload(rows); break;
                        case "@shelf": HomeShelf(rows); break;
                        case "@todo": TodoHome(rows); break;
                        case "@often": HomeOften(rows, find); break;
                    }
                    continue;
                }
                var r = find(k); if (r == null) continue;
                if (!inPicks) { rows.Add(new SkRow { Head = true, Title = "PINNED" }); inPicks = true; }
                rows.Add(r); anyPick = true;
            }
            if (rows.Count == n0)
            {
                rows.Add(new SkRow { Icon = Sk.IStar, IconColor = Sk.Dim, Title = "Nothing going on", Sub = "pick a page above" + (penguinsOff ? "" : ", or click a penguin for its skills") });
                rows.Add(new SkRow { Who = "Pebble", Icon = Sk.IClock, Title = "25 min focus timer", Click = delegate { SkStartTimer(1500, "Focus time"); } });
                rows.Add(new SkRow { Who = "Bubbles", Icon = WeatherGlyph(), Title = "The weather", Sub = WeatherHeader(), Click = delegate { skBox.Go("weather"); }, Stay = true });
            }
            if (!anyPick) rows.Add(new SkRow { Icon = "\uE718", IconColor = Sk.Dim, Title = "Right-click anything on another tab to add it here", Sub = "Lock the PC, Volume, a clock, an app… · Settings → Menu arranges Home" });
        }
        void HomeOften(List<SkRow> rows, Func<string, SkRow> find)
        {
            var top = new List<KeyValuePair<string, int>>(skUsage);
            top.Sort((a, b) => b.Value.CompareTo(a.Value));
            bool head = false; int n = 0;
            foreach (var kv in top)
            {
                if (n >= 5 || kv.Value < 2) break;
                if (skPins.Contains(kv.Key)) continue;
                var r = find(kv.Key); if (r == null) continue;
                if (!head) { rows.Add(new SkRow { Head = true, Title = "YOU USE THESE A LOT" }); head = true; }
                rows.Add(r); n++;
            }
        }

        void TimerPage(List<SkRow> rows)
        {
            TimerRows(rows, true);
            rows.Add(new SkRow { Head = true, Title = "NEW TIMER" });
            var quick = new SkRow { Who = "Pebble", Icon = Sk.IClock, Title = "Quick", Sub = "minutes" };
            foreach (int n in new[] { 1, 3, 5, 10, 15, 25, 60 }) { int nn = n; quick.Btn(n.ToString(), delegate { SkStartTimer(nn * 60, null); }); }
            rows.Add(quick);
            rows.Add(new SkRow { Who = "Pebble", Icon = Sk.IClock, Primary = true, Id = "timer custom", Title = "Timer for " + Nice(TimeSpan.FromMinutes(mTimerMin)), Sub = "click to start · done at " + DateTime.Now.AddMinutes(mTimerMin).ToString("HH:mm"),
                                 Click = delegate { SkStartTimer(mTimerMin * 60, null); } }
                     .Btn("−5", delegate { mTimerMin = Math.Max(1, mTimerMin - 5); }).Btn("−1", delegate { mTimerMin = Math.Max(1, mTimerMin - 1); })
                     .Btn("+1", delegate { mTimerMin = Math.Min(24 * 60, mTimerMin + 1); }).Btn("+5", delegate { mTimerMin = Math.Min(24 * 60, mTimerMin + 5); }));
            if (mAlarmMins < 0) { var n = DateTime.Now; mAlarmMins = ((n.Hour * 60 + n.Minute) / 30 + 1) * 30 % (24 * 60); }
            var at = DateTime.Today.AddMinutes(mAlarmMins); if (at <= DateTime.Now) at = at.AddDays(1);
            var at2 = at;
            rows.Add(new SkRow { Who = "Pebble", Icon = Sk.IBell, Id = "alarm", Title = "Alarm at " + at.ToString("HH:mm"), Sub = "click to set · " + (at.Date == DateTime.Today ? "today" : "tomorrow") + ", in " + Nice(at - DateTime.Now),
                                 Click = delegate { SkStartAlarm(at2, null); } }
                     .Btn("−1h", delegate { mAlarmMins = (mAlarmMins + 23 * 60) % (24 * 60); }).Btn("+1h", delegate { mAlarmMins = (mAlarmMins + 60) % (24 * 60); })
                     .Btn("−10", delegate { mAlarmMins = (mAlarmMins + 24 * 60 - 10) % (24 * 60); }).Btn("+10", delegate { mAlarmMins = (mAlarmMins + 10) % (24 * 60); }));
        }
        void StopwatchPart(List<SkRow> rows)
        {
            var sw = new SkRow { Who = "Puddle", Icon = Sk.IStopwatch, Id = "stopwatch", Title = swRunning ? "Running" : SwElapsed() > TimeSpan.Zero ? "Stopped" : "Stopwatch", Sub = "click to " + (swRunning ? "stop" : "start"),
                                 Right = delegate { return Span(SwElapsed()); }, RightColor = Sk.Gold, Click = SwToggle, Stay = true };
            if (swRunning) sw.Btn(Sk.IAdd, delegate { swLaps.Add(SwElapsed()); });
            if (SwElapsed() > TimeSpan.Zero) sw.Btn(Sk.IRefresh, SwReset);
            rows.Add(sw);
            for (int i = swLaps.Count - 1; i >= 0 && i >= swLaps.Count - 3; i--) rows.Add(new SkRow { Who = "Puddle", Title = "Lap " + (i + 1), Right = Fixed(Span(swLaps[i])) });
        }

        void RemindPage(List<SkRow> rows)
        {
            ReminderRows(rows, true);
            rows.Add(new SkRow { Head = true, Title = "NEW REMINDER" });
            rows.Add(new SkRow { Who = "Pip", Icon = Sk.IBell,  IconColor = Sk.Pink, Id = "remind what", Title = "About: " + RemindText, Sub = "‹ › to change, or write your own" }
                     .Btn("‹", delegate { mRemindCustom = null; mRemindText = (mRemindText + RemindTexts.Length - 1) % RemindTexts.Length; })
                     .Btn("›", delegate { mRemindCustom = null; mRemindText = (mRemindText + 1) % RemindTexts.Length; })
                     .Btn("Write…", delegate { var s = Ask(Sk.P("What should Pip remind you about?", "What should the reminder say?"), "a few words", mRemindCustom ?? ""); if (s != null) mRemindCustom = s; }));
            var due = DateTime.Now.AddMinutes(mRemindMin);
            rows.Add(new SkRow { Who = "Pip", Icon = Sk.IClock, IconColor = Sk.Pink, Id = "remind when", Title = "When: in " + Nice(TimeSpan.FromMinutes(mRemindMin)), Sub = "at " + When(due) }
                     .Btn("−5", delegate { mRemindMin = Math.Max(1, mRemindMin - 5); }).Btn("+5", delegate { mRemindMin += 5; })
                     .Btn("+30", delegate { mRemindMin += 30; }).Btn("+1h", delegate { mRemindMin += 60; }));
            string txt = RemindText;
            rows.Add(new SkRow { Who = "Pip", Icon = Sk.IBell, IconColor = Sk.Pink, Primary = true, Id = "remind set", Title = "Remind me at " + When(due) + ": " + txt, Sub = "click to set", Click = delegate { SkRemind(DateTime.Now.AddMinutes(mRemindMin), txt); } });
            var tm = DateTime.Today.AddDays(1).AddHours(9);
            rows.Add(new SkRow { Who = "Pip", Icon = Sk.IBell, IconColor = Sk.Pink, Id = "remind tomorrow", Title = "Tomorrow at 09:00: " + txt, Click = delegate { SkRemind(tm, txt); } });
        }

        void CalcPage(List<SkRow> rows)
        {
            double v; bool ok = CalcValue(out v);
            string res = ok ? Fmt(v) : "";
            var disp = new SkRow { Who = "Wobble", Icon = Sk.ICalc, Title = mCalc.Length == 0 ? "0" : mCalc, Sub = ok && mCalc.Length > 0 ? "click to copy " + res : "type or tap the keys",
                                   Right = Fixed(ok && mCalc.Length > 0 ? "= " + res : ""), RightColor = Sk.Gold, Primary = true,
                                   Click = ok ? (Action)delegate { SkCopy(res, "Wobble", "= " + res); } : null };
            rows.Insert(0, new SkRow { Who = "Wobble", Icon = Sk.IOpen, Title = "Open Windows Calculator", Click = delegate { Launch("calc.exe"); } });
            rows.Add(disp);
            rows.Add(new SkRow { Keys = new[] { "C", "(", ")", "⌫", "√", "^", "%", "÷", "7", "8", "9", "×", "4", "5", "6", "−", "1", "2", "3", "+", "0", ".", "π", "=" }, KeyCols = 4, OnKey = CalcKey });
            if (ok && mCalc.Length > 0)
            {
                rows.Add(new SkRow { Head = true, Title = "THAT NUMBER IN OTHER UNITS" });
                rows.Add(new SkRow { Cells = new[] {
                    new[] { "cm → in", "", Fmt(Math.Round(v / 2.54, 3)) }, new[] { "in → cm", "", Fmt(Math.Round(v * 2.54, 3)) },
                    new[] { "kg → lb", "", Fmt(Math.Round(v / 0.45359237, 3)) }, new[] { "lb → kg", "", Fmt(Math.Round(v * 0.45359237, 3)) } } });
                rows.Add(new SkRow { Cells = new[] {
                    new[] { "°C → °F", "", Fmt(Math.Round(v * 9 / 5 + 32, 2)) }, new[] { "°F → °C", "", Fmt(Math.Round((v - 32) * 5 / 9, 2)) },
                    new[] { "km → mi", "", Fmt(Math.Round(v / 1.609344, 3)) }, new[] { "mi → km", "", Fmt(Math.Round(v * 1.609344, 3)) } } });
            }
        }
        bool CalcValue(out double v)
        {
            v = 0;
            if (mCalc.Length == 0) return true;
            try { v = new Calc(mCalc).Run(); return !double.IsNaN(v) && !double.IsInfinity(v); } catch { return false; }
        }
        public void SkCalcKey(string k) { CalcKey(k); }
        void CalcKey(string k)
        {
            switch (k)
            {
                case "C": mCalc = ""; break;
                case "⌫": if (mCalc.EndsWith("√(")) mCalc = mCalc.Substring(0, mCalc.Length - 2); else if (mCalc.Length > 0) mCalc = mCalc.Substring(0, mCalc.Length - 1); break;
                case "=": { double v; if (mCalc.Length > 0 && CalcValue(out v)) mCalc = Fmt(v).Replace(",", ""); } break;
                case "√": mCalc += "√("; break;
                default: if (mCalc.Length < 60) mCalc += k; break;
            }
        }

        void FunPage(List<SkRow> rows)
        {
            rows.Add(new SkRow { Who = "Mochi", Icon = Sk.IShuffle, Title = "Flip a coin", Click = delegate { SkCoin(); } });
            rows.Add(new SkRow { Who = "Mochi", Icon = "⚅", Title = "Roll a die", Sub = "d6", Click = delegate { SkRoll(1, 6); } }
                     .Btn("2d6", delegate { SkRoll(2, 6); }).Btn("d20", delegate { SkRoll(1, 20); }).Btn("d100", delegate { SkRoll(1, 100); }));
            rows.Add(new SkRow { Head = true, Title = "CAN'T DECIDE?" });
            rows.Add(new SkRow { Who = "Pearl", Icon = Sk.IShuffle, Title = "Pick for me…", Sub = Sk.P("write the choices, and Pearl picks one", "write the choices, and one gets picked"),
                                 Click = delegate { var s = Ask("What are the choices?", "separate them with commas, e.g. pizza, sushi, noodles", mLastPick != null ? string.Join(", ", mLastPick.ToArray()) : ""); if (s != null) { var l = SplitChoices(s); if (l.Count >= 2) { mLastPick = l; SkPick(l); } } } });
            if (mLastPick != null) { var l = mLastPick; rows.Add(new SkRow { Who = "Pearl", Icon = Sk.IRefresh, Title = "Again: " + string.Join(", ", l.ToArray()), Click = delegate { SkPick(l); } }); }
            rows.Add(new SkRow { Who = "Pearl", Icon = Sk.IShuffle, Title = "Yes or no?", Click = delegate { SkPick(new List<string> { "Yes", "No" }); } });
        }

        void ScreenPage(List<SkRow> rows)
        {
            rows.Add(new SkRow { Who = "Doodle", Icon = Sk.ICamera, Leave = true, Title = "Take a screenshot", Sub = "drag a box, or click for the whole screen; saved and copied", Click = delegate { SkSnip(false); } });
            rows.Add(new SkRow { Who = "Doodle", Icon = Sk.ICopy, Leave = true, Title = "Grab text off the screen", Sub = "drag a box round it; the text gets copied", Click = delegate { SkSnip(true); } });
            rows.Add(new SkRow { Who = "Doodle", Icon = Sk.IColour, Leave = true, Title = "Pick a colour from the screen", Click = delegate { SkPickColour(); } });
            rows.Add(new SkRow { Who = "Doodle", Icon = Sk.IOpen, Title = "Windows Snipping Tool", Click = delegate { Launch("ms-screenclip:"); } });
            rows.Add(new SkRow { Head = true, Title = "WINDOWS" });
            var l = TidyCandidates();
            rows.Add(new SkRow { Who = "Wobble", Icon = Sk.IApps, Title = l.Count >= 2 ? "Tidy the top " + Math.Min(4, l.Count) + " windows side by side" : "Only one window open", Sub = l.Count >= 2 ? Names(l) : null, Click = l.Count >= 2 ? (Action)delegate { Tidy(); } : null });
            if (tidyUndo != null) rows.Add(new SkRow { Who = "Wobble", Icon = Sk.IRefresh, Title = "Put them back", Click = delegate { UndoTidy(); } });
        }


        void CleanPage(List<SkRow> rows)
        {
            ClutterRows(rows);
            rows.Add(new SkRow { Who = "Mochi", Icon = Sk.IBin, IconColor = Sk.Dim, Title = "Drop files on this menu to recycle them", Sub = Sk.P("Mochi asks first; they go to the Recycle Bin", "asks first; they go to the Recycle Bin") });
            rows.Add(new SkRow { Who = "Bolt", Icon = Sk.IDownload, Title = "Open the Downloads folder", Click = delegate { Launch(DownloadsDir()); } });
            rows.Add(new SkRow { Head = true, Title = "RECYCLE BIN" });
            BinRow(rows, false);
        }

        void MeetingPage(List<SkRow> rows)
        {
            MeetingRows(rows, true);
            rows.Add(new SkRow { Who = "Juniper", Icon = Sk.ICalendar, Title = string.IsNullOrEmpty(icsSource) ? "Add a calendar link or .ics file…" : "Change the calendar link…",
                                 Sub = "Outlook's calendar is read by itself while Outlook is open",
                                 Click = delegate { var s = Ask("Calendar link or file", "an .ics / webcal link (e.g. Google Calendar's secret address), or a file path", icsSource); if (s != null) SetIcs(s); } });
            if (!string.IsNullOrEmpty(icsSource)) rows.Add(new SkRow { Who = "Juniper", Icon = Sk.IClose, IconColor = Sk.Dim, Title = "Forget the calendar link", Click = delegate { SetIcs(""); } });
        }
        // The old tab names (from the ring, typed words, saved pins) land on the merged tabs
        public static string SkCanon(string page)
        {
            switch ((page ?? "").Trim().ToLowerInvariant())
            {
                case "timer": case "timers": case "alarm": case "alarms": case "stopwatch": case "sw":
                case "reminders": case "reminder": case "remind": case "time": return "time";
                case "clocks": case "clock": case "calendar": case "meetings": case "meeting": case "agenda": return "calendar";
                case "screen": case "colour": case "color": case "clipboard": case "clip": return "screen";
                case "pc": case "actions": case "action": case "clean up": case "cleanup": case "clean": case "bin": return "pc";
                case "quick": case "pinned": case "favourite": case "favorites": return "home";
                case "penguins": case "settings": case "options": case "personalize": case "personalise": case "customize": case "customise": case "theme": return "settings";
                case "notes": case "note": case "todo": case "to-do": case "todos": case "tasks": case "task": return "notes";
            }
            return page;
        }
        void CalendarPage(List<SkRow> rows)
        {
            ClockRows(rows);
            int m = rows.FindIndex(r => r.Head && r.Title == "MEETINGS");     // (the clocks page shows the next ones; here they get their own section)
            if (m >= 0) rows.RemoveRange(m, rows.Count - m);
            LunarRows(rows);
        }

        // ================================================================ switches across the top of a tab
        readonly Dictionary<string, int> skSub = new Dictionary<string, int>();
        bool skAllSubs;       // (Quick builds every part, to find pinned rows)
        int Sub(string page, int n)
        {
            int v;
            if (!skSub.TryGetValue(page, out v)) { int.TryParse(SkGet("Sub_" + page, "0"), out v); skSub[page] = v; }
            return Math.Max(0, Math.Min(n - 1, v));
        }
        void SetSub(string page, int v) { skSub[page] = v; SkSet("Sub_" + page, v.ToString()); }
        bool Subs(List<SkRow> rows, string page, string[] names, Action<int> build)
        {
            if (skAllSubs) { for (int i = 0; i < names.Length; i++) build(i); return true; }
            int on = Sub(page, names.Length);
            rows.Add(new SkRow { Seg = names, SegOn = on, OnSeg = i => SetSub(page, i) });
            build(on);
            return true;
        }
        // an old tab name opens its part of the merged tab
        public void SkPickSub(string name)
        {
            switch ((name ?? "").Trim().ToLowerInvariant())
            {
                case "timer": case "timers": case "alarm": case "alarms": SetSub("time", 0); break;
                case "stopwatch": case "sw": SetSub("time", 1); break;
                case "reminders": case "reminder": case "remind": SetSub("time", 2); break;
                case "clocks": case "clock": SetSub("calendar", 0); break;
                case "meetings": case "meeting": case "agenda": SetSub("calendar", 1); break;
                case "colour": case "color": SetSub("screen", 0); break;
                case "clipboard": case "clip": SetSub("screen", 1); break;
                case "actions": case "action": SetSub("pc", 0); break;
                case "clean up": case "cleanup": case "clean": case "bin": SetSub("pc", 1); break;
                case "penguins": SetSub("settings", 1); break;
                case "notes": case "note": SetSub("notes", 0); break;
                case "todo": case "to-do": case "todos": case "tasks": case "task": SetSub("notes", 1); break;
                case "personalize": case "personalise": case "customize": case "customise": case "theme": SetSub("settings", 0); break;
            }
        }
        void SetIcs(string src)
        {
            icsSource = src; SkSet("Ics", src);
            if (src.Length == 0) { icsMeetings.Clear(); return; }
            nextCal = DateTime.MinValue; CalendarTick();
            SkShow("Juniper", "Got your calendar", "I'll ring 5 min before each meeting", 4, null, null, false);
        }

        void SettingsPage(List<SkRow> rows)
        {
            rows.Add(new SkRow { Head = true, Title = "THE PENGUINS" });
            Toggle(rows, "Waddles", "Penguins on the desktop", penguinsOff ? "put away: the tools still work, from this menu" : "click one for its skills", !penguinsOff, v => SkSetPenguinsOff(!v));
            Toggle(rows, "Pebble", "Line them up on the taskbar", "they stand still in a row, easy to click", lineupOn, v => SkSetLineup(v));
            Toggle(rows, "Ziggy", "Click a penguin: its skills", "the ring of buttons round the one you click", skRingOn, v => { skRingOn = v; SkSet("Ring", v ? "1" : "0"); if (skRingItem != null) skRingItem.Checked = v; });
            Toggle(rows, "Pebble", "Quiet time", QuietOn ? "till " + quietEnd.ToString("HH:mm") : "they nap and leave you be (1 hour)", QuietOn, v => SkQuiet(v ? 3600 : 0));
            if (!penguinsOff) rows.Add(new SkRow { Who = "Bolt", Icon = Sk.IMore, Title = "Shoo them for a minute", Click = delegate { Shoo(); } });
            Toggle(rows, "Waddles", "Break reminders", "a nudge after 50 minutes at the keyboard", breaksOn, v => { breaksOn = v; SkSet("Breaks", v ? "1" : "0"); });
        }
        // ---------------------------------------------------------------- right Ctrl twice opens / closes the menu
        // A low-level keyboard hook only watches for that; it keeps nothing and changes no keys.
        bool hotkeyOn = true;
        IntPtr kbHook;
        SkNative.HookProc kbProc;
        int rcDownAt = -1, rcLastTap = -100000; bool rcHeld, rcSpoilt;
        void HotkeyStart()
        {
            kbProc = KbHook;
            try { kbHook = SkNative.SetWindowsHookEx(13 /*WH_KEYBOARD_LL*/, kbProc, SkNative.GetModuleHandle(null), 0); } catch { kbHook = IntPtr.Zero; }
        }
        void HotkeyStop()
        {
            if (kbHook != IntPtr.Zero) { try { SkNative.UnhookWindowsHookEx(kbHook); } catch { } kbHook = IntPtr.Zero; }
        }
        IntPtr KbHook(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                try
                {
                    int msg = wParam.ToInt32();
                    int vk = System.Runtime.InteropServices.Marshal.ReadInt32(lParam), time = System.Runtime.InteropServices.Marshal.ReadInt32(lParam, 12);     // KBDLLHOOKSTRUCT: vk, scan, flags, time
                    bool down = msg == 0x100 || msg == 0x104, up = msg == 0x101 || msg == 0x105;
                    if (down || up) RightCtrlKey(vk, down, time);
                }
                catch { }
            }
            return SkNative.CallNextHookEx(kbHook, code, wParam, lParam);
        }
        public bool RightCtrlKey(int vk, bool down, int time)
        {   // true when this finishes a quick double tap of right Ctrl: two short presses close together, nothing in between
            const int RCTRL = 0xA3, TAP = 250, GAP = 300;
            if (vk != RCTRL)
            {   // anything else in between (Ctrl+C...) means it wasn't a double tap
                if (down) { rcSpoilt = true; rcLastTap = -100000; }
                return false;
            }
            if (down)
            {
                if (rcDownAt >= 0) { rcHeld = true; return false; }      // key repeat: it's being held
                if (rcLastTap > -100000 && unchecked(time - rcLastTap) > GAP) rcLastTap = -100000;   // too long a pause
                rcDownAt = time; rcHeld = false; rcSpoilt = false;
                return false;
            }
            bool tap = rcDownAt >= 0 && !rcHeld && !rcSpoilt && unchecked(time - rcDownAt) < TAP;
            int pressedAt = rcDownAt;
            rcDownAt = -1;
            if (!tap) { rcLastTap = -100000; return false; }
            if (rcLastTap > -100000 && unchecked(pressedAt - rcLastTap) <= GAP)
            {
                rcLastTap = -100000;
                if (hotkeyOn && !fsNow) BeginInvokeLater(SkToggleBox);
                return true;
            }
            rcLastTap = time;       // first tap: released now
            return false;
        }

        // ---------------------------------------------------------------- web search: hands it to the browser
        // The app never fetches anything for this: it only opens an https address in the default browser.
        static readonly string[][] Engines =
        {   // name, search address
            new[] { "Google", "https://www.google.com/search?q=" },
            new[] { "Bing", "https://www.bing.com/search?q=" },
            new[] { "DuckDuckGo", "https://duckduckgo.com/?q=" },
            new[] { "C\u1ed1c C\u1ed1c", "https://coccoc.com/search?query=" },
        };
        int engine = -1;
        int Engine { get { if (engine < 0) engine = Math.Max(0, Math.Min(Engines.Length - 1, ParseInt(SkGet("SearchEngine", "0")))); return engine; } }
        class Site { public string[] Names; public string Title, Home, Search; }
        static readonly Site[] Sites =
        {   // what you type, the name, its home page, its search address (null: it has none)
            new Site { Names = new[] { "yt", "youtube" }, Title = "YouTube", Home = "https://www.youtube.com", Search = "https://www.youtube.com/results?search_query=" },
            new Site { Names = new[] { "fb", "facebook" }, Title = "Facebook", Home = "https://www.facebook.com", Search = "https://www.facebook.com/search/top?q=" },
            new Site { Names = new[] { "zalo" }, Title = "Zalo", Home = "https://chat.zalo.me" },
            new Site { Names = new[] { "messenger", "mess" }, Title = "Messenger", Home = "https://www.messenger.com" },
            new Site { Names = new[] { "twitch", "ttv" }, Title = "Twitch", Home = "https://www.twitch.tv", Search = "https://www.twitch.tv/search?term=" },
            new Site { Names = new[] { "gmail", "mail" }, Title = "Gmail", Home = "https://mail.google.com", Search = "https://mail.google.com/mail/u/0/#search/" },
            new Site { Names = new[] { "maps", "map" }, Title = "Google Maps", Home = "https://www.google.com/maps", Search = "https://www.google.com/maps/search/" },
            new Site { Names = new[] { "tr", "translate" }, Title = "Google Translate", Home = "https://translate.google.com", Search = "translate" },
            new Site { Names = new[] { "wiki", "wikipedia" }, Title = "Wikipedia", Home = "https://www.wikipedia.org", Search = "https://en.wikipedia.org/w/index.php?search=" },
            new Site { Names = new[] { "tiktok", "tt" }, Title = "TikTok", Home = "https://www.tiktok.com", Search = "https://www.tiktok.com/search?q=" },
            new Site { Names = new[] { "ig", "instagram" }, Title = "Instagram", Home = "https://www.instagram.com" },
            new Site { Names = new[] { "x", "twitter" }, Title = "X", Home = "https://x.com", Search = "https://x.com/search?q=" },
            new Site { Names = new[] { "reddit" }, Title = "Reddit", Home = "https://www.reddit.com", Search = "https://www.reddit.com/search/?q=" },
            new Site { Names = new[] { "shopee" }, Title = "Shopee", Home = "https://shopee.vn", Search = "https://shopee.vn/search?keyword=" },
            new Site { Names = new[] { "spotify" }, Title = "Spotify", Home = "https://open.spotify.com", Search = "https://open.spotify.com/search/" },
            new Site { Names = new[] { "netflix" }, Title = "Netflix", Home = "https://www.netflix.com", Search = "https://www.netflix.com/search?q=" },
            new Site { Names = new[] { "gh", "github" }, Title = "GitHub", Home = "https://github.com", Search = "https://github.com/search?q=" },
            new Site { Names = new[] { "drive" }, Title = "Google Drive", Home = "https://drive.google.com", Search = "https://drive.google.com/drive/search?q=" },
            new Site { Names = new[] { "chatgpt", "gpt" }, Title = "ChatGPT", Home = "https://chatgpt.com" },
            new Site { Names = new[] { "claude" }, Title = "Claude", Home = "https://claude.ai" },
        };
        static Site SiteNamed(string word) { foreach (var s in Sites) foreach (var n in s.Names) if (n == word) return s; return null; }
        static string SearchUrl(Site s, string q)
        {
            if (s.Search == "translate")
            {   // Vietnamese in, English out; anything else, into Vietnamese
                bool vi = System.Text.RegularExpressions.Regex.IsMatch(q, "[\u0103\u00e2\u0111\u00ea\u00f4\u01a1\u01b0\u0300-\u0323\u1ea0-\u1ef9]", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                return "https://translate.google.com/?sl=auto&tl=" + (vi ? "en" : "vi") + "&text=" + Uri.EscapeDataString(q) + "&op=translate";
            }
            return s.Search + Uri.EscapeDataString(q);
        }
        void OpenWeb(string url) { OpenWeb(url, null, null); }
        void OpenWeb(string url, string label, Site site)
        {   // only ever https addresses
            if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return;
            Remember(url, label, site);
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { SkShow("Juniper", "Couldn't open the browser", ex.Message, 5, null, null, false); return; }
            if (skBox != null && !skBox.IsDisposed) skBox.Hide();
        }
        bool SiteRows(List<SkRow> rows, string t)
        {   // "yt lofi beats": that site's own search
            {   // a pinned site, by its name or address
                WebLoad();
                var pin = webPins.Find(p => p[1].ToLowerInvariant() == t.ToLowerInvariant() || NameOf(p[0]).ToLowerInvariant() == t.ToLowerInvariant());
                if (pin != null && SiteNamed(t.ToLowerInvariant()) == null)
                {
                    string pu = pin[0], pn = pin[1];
                    rows.Add(new SkRow { Icon = Sk.IStar, Primary = true, Title = "Open " + pn, Sub = "pinned · " + Bare(pu) + " · Enter", Click = delegate { OpenWeb(pu, pn, null); } });
                    WebRow(rows, t, false);
                    return true;
                }
            }
            int sp = t.IndexOf(' ');
            if (sp < 0)
            {   // just the name ("zalo", "youtube"): the app if it's installed, the website, a web search
                if (SiteNamed(t.ToLowerInvariant()) == null) return false;
                OpenRows(rows, t, false);
                SiteHome(rows, t.ToLowerInvariant());
                WebRow(rows, t, false);
                return true;
            }
            if (sp == 0) return false;
            var s = SiteNamed(t.Substring(0, sp).ToLowerInvariant());
            string q = t.Substring(sp + 1).Trim();
            if (s == null || q.Length == 0) return false;
            if (s.Search == null)
            {
                rows.Add(new SkRow { Icon = Sk.IGlobe, Primary = true, Title = "Open " + s.Title, Sub = s.Title + " has no search link · Enter", Click = delegate { OpenWeb(s.Home, s.Title, s); } });
                return true;
            }
            string url = SearchUrl(s, q);
            rows.Add(new SkRow { Icon = Sk.ISearch, Primary = true, Title = (s.Search == "translate" ? "Translate '" : "Search " + s.Title + " for '") + q + "'", Sub = "opens in your browser · Enter", Click = delegate { OpenWeb(url, (s.Search == "translate" ? "Translate: " : s.Title + ": ") + q, s); } });
            rows.Add(new SkRow { Icon = Sk.IGlobe, Title = "Open " + s.Title, Sub = s.Home.Replace("https://", "").Replace("www.", ""), Click = delegate { OpenWeb(s.Home, s.Title, s); } });
            return true;
        }
        void SiteHome(List<SkRow> rows, string lo)
        {
            var s = SiteNamed(lo);
            if (s == null) return;
            rows.Add(new SkRow { Icon = Sk.IGlobe, Primary = rows.Count == 0, Title = "Open " + s.Title + " on the web", Sub = s.Home.Replace("https://", "").Replace("www.", "") + (s.Search != null ? " · type " + s.Names[0] + " and words to search it" : ""), Click = delegate { OpenWeb(s.Home, s.Title, s); } });
        }
        void WebRow(List<SkRow> rows, string t, bool primary)
        {
            if (t.Length == 0) return;
            var e = Engines[Engine];
            string url = e[1] + Uri.EscapeDataString(t);
            rows.Add(new SkRow { Icon = Sk.ISearch, Primary = primary, Title = "Search the web for '" + t + "'", Sub = e[0] + " · opens in your browser" + (primary ? " · Enter" : ""), Click = delegate { OpenWeb(url, e[0] + ": " + t, null); } });
        }
        void EngineRows(List<SkRow> rows)
        {
            rows.Add(new SkRow { Who = "Bubbles", Icon = Sk.ISearch, Title = "Web search", Sub = "the engine · yt, fb, zalo, gmail, tr… go to a site", Stay = true });
            var names = new string[Engines.Length]; for (int i = 0; i < names.Length; i++) names[i] = Engines[i][0];
            rows.Add(new SkRow { Seg = names, SegOn = Engine, OnSeg = i => { engine = i; SkSet("SearchEngine", i.ToString(CultureInfo.InvariantCulture)); } });
        }

        // ---------------------------------------------------------------- the Web tab: pinned sites, most used, recent
        // Only what's opened from this menu is remembered (never the browser's own history), and only if the switch is on.
        class WebVisit { public DateTime At; public string Url, Label, Home, Name; }
        List<WebVisit> webRecent; List<string[]> webPins; Dictionary<string, int> webCounts; Dictionary<string, string> webNames;
        bool webRemember = true, webClearAsk;
        static string Tidy(string v) { return (v ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim(); }
        static string HomeOf(string url) { Uri u; return Uri.TryCreate(url, UriKind.Absolute, out u) ? "https://" + u.Host : url; }
        static string Bare(string url) { var b = url.Replace("https://", "").Replace("http://", ""); if (b.StartsWith("www.")) b = b.Substring(4); return b.TrimEnd('/'); }
        static string NameOf(string home) { var b = Bare(home); int sl = b.IndexOf('/'); return sl > 0 ? b.Substring(0, sl) : b; }
        static string WhenAgo(DateTime t)
        {
            var d = DateTime.Now - t;
            if (d.TotalMinutes < 2) return "just now";
            if (d.TotalMinutes < 60) return (int)d.TotalMinutes + " min ago";
            if (d.TotalHours < 24) return (int)d.TotalHours + " h ago";
            if (d.TotalDays < 2) return "yesterday";
            return t.ToString("d MMM");
        }
        void WebLoad()
        {
            if (webRecent != null) return;
            webRemember = SkGet("WebRemember", "1") == "1";
            webRecent = new List<WebVisit>(); webPins = new List<string[]>(); webCounts = new Dictionary<string, int>(); webNames = new Dictionary<string, string>();
            foreach (var line in SkGet("WebRecent", "").Split('\n'))
            {
                var f = line.Split('\t'); long tk;
                if (f.Length >= 5 && long.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out tk))
                    webRecent.Add(new WebVisit { At = new DateTime(tk), Url = f[1], Label = f[2], Home = f[3], Name = f[4] });
            }
            foreach (var line in SkGet("WebPins", "").Split('\n')) { var f = line.Split('\t'); if (f.Length >= 2 && f[0].StartsWith("https://")) webPins.Add(new[] { f[0], f[1] }); }
            foreach (var line in SkGet("WebCounts", "").Split('\n'))
            {
                var f = line.Split('\t'); int n;
                if (f.Length >= 3 && int.TryParse(f[2], out n)) { webCounts[f[0]] = n; webNames[f[0]] = f[1]; }
            }
        }
        void WebSave()
        {
            var r = new StringBuilder(); foreach (var v in webRecent) r.Append(v.At.Ticks.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(v.Url).Append('\t').Append(v.Label).Append('\t').Append(v.Home).Append('\t').Append(v.Name).Append('\n');
            var p = new StringBuilder(); foreach (var v in webPins) p.Append(v[0]).Append('\t').Append(v[1]).Append('\n');
            var c = new StringBuilder(); foreach (var kv in webCounts) c.Append(kv.Key).Append('\t').Append(webNames.ContainsKey(kv.Key) ? webNames[kv.Key] : NameOf(kv.Key)).Append('\t').Append(kv.Value).Append('\n');
            SkSet("WebRecent", r.ToString()); SkSet("WebPins", p.ToString()); SkSet("WebCounts", c.ToString());
        }
        void Remember(string url, string label, Site site)
        {
            WebLoad();
            if (!webRemember) return;
            string home = site != null ? site.Home : HomeOf(url), name = site != null ? site.Title : NameOf(home);
            webRecent.RemoveAll(v => v.Url == url);
            webRecent.Insert(0, new WebVisit { At = DateTime.Now, Url = url, Label = Tidy(label ?? name), Home = home, Name = Tidy(name) });
            if (webRecent.Count > 30) webRecent.RemoveRange(30, webRecent.Count - 30);
            int n; webCounts.TryGetValue(home, out n); webCounts[home] = n + 1; webNames[home] = Tidy(name);
            WebSave();
        }
        bool Pinned(string url) { return webPins.Exists(p => p[0] == url); }
        void PinSite(string url, string name) { if (!Pinned(url)) { webPins.Add(new[] { url, Tidy(name) }); WebSave(); } }
        void AddSite()
        {
            var u = skBox.Ask("Pin a website", "its name or address", "");
            if (string.IsNullOrWhiteSpace(u)) return;
            u = u.Trim();
            var known = SiteNamed(u.ToLowerInvariant());
            if (known != null) { PinSite(known.Home, known.Title); return; }          // "youtube", "zalo": we know where those are
            if (u.IndexOf('.') < 0 && u.IndexOf('/') < 0 && u.IndexOf(' ') < 0) u += ".com";   // "shopee" -> shopee.com
            if (u.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) u = "https://" + u.Substring(7);
            if (!u.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) u = "https://" + u;
            Uri uri;
            if (!Uri.TryCreate(u, UriKind.Absolute, out uri) || uri.Host.IndexOf('.') < 0 || uri.UserInfo.Length > 0) { SkShow("Juniper", "That doesn't look like a website", u, 5, null, null, false); return; }
            var name = skBox.Ask("Name it", "how it shows in the Web tab", NameOf(uri.Host));
            PinSite(uri.AbsoluteUri.TrimEnd('/'), string.IsNullOrWhiteSpace(name) ? NameOf(uri.Host) : name);
        }
        void WebPage(List<SkRow> rows)
        {
            WebLoad();
            var e = Engines[Engine];
            rows.Add(new SkRow { Who = "Bubbles", Icon = Sk.ISearch, Title = "Search the web…", Sub = e[0] + " · or just type in the search bar", Click = delegate
            {
                var q = skBox.Ask("Search the web", e[0], "");
                if (!string.IsNullOrWhiteSpace(q)) OpenWeb(e[1] + Uri.EscapeDataString(q.Trim()), e[0] + ": " + q.Trim(), null);
            } });
            rows.Add(new SkRow { Head = true, Title = "PINNED" });
            foreach (var p in webPins.ToArray())
            {
                string pu = p[0], pn = p[1];
                rows.Add(new SkRow { Who = "Juniper", Icon = Sk.IStar, Title = pn, Sub = Bare(pu), Click = delegate { OpenWeb(pu, pn, null); }, Group = "webpins",
                                     OnMove = (from, to) => { var m = webPins[from]; webPins.RemoveAt(from); webPins.Insert(to, m); WebSave(); } }
                         .Btn("Unpin", delegate { webPins.RemoveAll(x => x[0] == pu); WebSave(); }));
            }
            rows.Add(new SkRow { Icon = Sk.IAdd, IconColor = Sk.Dim, Title = webPins.Count == 0 ? "Pin a website" : "Pin another website", Sub = webPins.Count == 0 ? "its name or address · or press Pin on a site below" : "its name or address", Stay = true, Click = delegate { AddSite(); } });
            // most used: sites opened 2+ times that aren't pinned
            var top = new List<KeyValuePair<string, int>>();
            foreach (var kv in webCounts) if (kv.Value >= 2 && !Pinned(kv.Key)) top.Add(kv);
            top.Sort((a, b) => b.Value.CompareTo(a.Value));
            if (top.Count > 0)
            {
                rows.Add(new SkRow { Head = true, Title = "MOST USED" });
                foreach (var kv in top.GetRange(0, Math.Min(5, top.Count)))
                {
                    string h = kv.Key, n = webNames.ContainsKey(h) ? webNames[h] : NameOf(h);
                    rows.Add(new SkRow { Icon = Sk.IGlobe, Title = n, Sub = "opened " + kv.Value + " times · " + Bare(h), Click = delegate { OpenWeb(h, n, null); } }
                             .Btn("Pin", delegate { PinSite(h, n); }));
                }
            }
            if (webRecent.Count > 0)
            {
                rows.Add(new SkRow { Head = true, Title = "RECENT" });
                foreach (var v in webRecent.GetRange(0, Math.Min(15, webRecent.Count)))
                {
                    var vv = v;
                    var r = new SkRow { Icon = Sk.IGlobe, Title = vv.Label, Sub = vv.Name + " · " + WhenAgo(vv.At), Click = delegate { OpenWeb(vv.Url, vv.Label, null); } };
                    if (!Pinned(vv.Home)) r.Btn("Pin", delegate { PinSite(vv.Home, vv.Name); });
                    r.Btn(Sk.IClose, delegate { webRecent.Remove(vv); WebSave(); });
                    rows.Add(r);
                }
            }
            rows.Add(new SkRow { Head = true, Title = "HISTORY" });
            Toggle(rows, "Juniper", "Remember sites I open here", webRemember ? "only what you open from this menu, never your browser's history" : "off · nothing new is saved", webRemember, v => { webRemember = v; SkSet("WebRemember", v ? "1" : "0"); });
            if (webRecent.Count > 0 || webCounts.Count > 0)
            {
                if (!webClearAsk) rows.Add(new SkRow { Icon = Sk.IBin, IconColor = Sk.Red, Title = "Clear history", Sub = "recent and most used (pins stay)", Stay = true, Click = delegate { webClearAsk = true; } });
                else rows.Add(new SkRow { Icon = Sk.IBin, IconColor = Sk.Red, Title = "Clear the web history?", Sub = "can't be undone · pins stay" }
                              .Btn("Clear", delegate { webClearAsk = false; webRecent.Clear(); webCounts.Clear(); webNames.Clear(); WebSave(); })
                              .Btn("Cancel", delegate { webClearAsk = false; }));
            }
        }

        bool quitAsk;
        void QuitRow(List<SkRow> rows)
        {   // quitting from the menu (the tray icon's menu has Quit too)
            string name = Sk.P("Desktop Penguins", "Desktop Helper");
            rows.Add(new SkRow { Head = true, Title = "QUIT" });
            if (!quitAsk) { rows.Add(new SkRow { Icon = Sk.IPower, IconColor = Sk.Red, Id = "quit", Title = "Quit " + name, Sub = "closes it till you start it again", Click = delegate { quitAsk = true; } }); return; }
            rows.Add(new SkRow { Icon = Sk.IPower, IconColor = Sk.Red, Title = "Quit " + name + "?", Sub = "timers and reminders are kept for next time" }
                     .Btn("Quit", delegate { quitAsk = false; if (skBox != null) skBox.Hide(); BeginInvokeLater(delegate { Quit(); }); })
                     .Btn("Cancel", delegate { quitAsk = false; }));
        }
        void PlainExtras(List<SkRow> rows)
        {   // (Desktop Helper's Settings: no penguin switches, just these)
            rows.Add(new SkRow { Head = true, Title = "OTHER" });
            Toggle(rows, null, "Quiet time", QuietOn ? "till " + quietEnd.ToString("HH:mm") : "fewer pop-ups for an hour", QuietOn, v => SkQuiet(v ? 3600 : 0));
            Toggle(rows, null, "Break reminders", "a nudge after 50 minutes at the keyboard", breaksOn, v => { breaksOn = v; SkSet("Breaks", v ? "1" : "0"); });
        }
        void Toggle(List<SkRow> rows, string who, string title, string sub, bool on, Action<bool> set)
        {
            rows.Add(new SkRow { Who = who, Icon = on ? "" : "", IconColor = on ? Sk.Green : Sk.Dim, Title = title, Sub = sub, Stay = true,
                                 Right = Fixed(on ? "On" : "Off"), RightColor = on ? Sk.Green : Sk.Dim, Click = delegate { set(!on); } });
        }

        // ================================================================ cities by name (from the menu's little text box)
        void CityByName(string q, bool clock)
        {
            var ui = SynchronizationContext.Current;
            SkShow("Bubbles", "Looking for " + q + "…", null, 3, null, null, false);
            ThreadPool.QueueUserWorkItem(delegate
            {
                SkWeather w = null; string err = null;
                try { string name; double la, lo; if (Geocode(q, out name, out la, out lo)) { w = GetWeather(la, lo); w.City = name; } else err = "No place called '" + q + "'"; }
                catch (Exception ex) { err = ex.Message; }
                SendOrPostCallback back = delegate
                {
                    if (w == null) { SkShow("Bubbles", "Couldn't find it", err, 5, null, null, false); return; }
                    if (clock) AddClock(w); else SetCity(w);
                };
                if (ui != null) ui.Post(back, null);
            });
        }
        void AskCity() { var s = Ask("Which city?", "the weather will be for there from now on", ""); if (s != null) CityByName(s, false); }
        void AskClock() { var s = Ask("Add a clock for which city?", "e.g. London, Tokyo, New York", ""); if (s != null) CityByName(s, true); }
        // ================================================================ Quick: what you pin, and what you use most
        Dictionary<string, int> skUsage;
        List<string> skPins;
        bool skLearn = true;
        void QuickLoad()
        {
            if (skUsage != null) return;
            skUsage = new Dictionary<string, int>();
            foreach (var r in SkGetRows("Usage")) { int n; if (r.Length == 2 && int.TryParse(r[1], out n)) { string k = CanonKey(r[0]); int had; skUsage.TryGetValue(k, out had); skUsage[k] = had + n; } }
            skPins = new List<string>();
            foreach (var r in SkGetRows("Pins")) if (r.Length == 1 && r[0].Length > 0 && !skPins.Contains(CanonKey(r[0]))) skPins.Add(CanonKey(r[0]));
            skLearn = SkGet("Learn", "1") == "1";
        }
        static string QKey(string page, SkRow r) { return SkCanon(page) + "\u0001" + (r.Id ?? r.Title); }
        static string CanonKey(string k) { int c = k.IndexOf('\u0001'); return c < 0 ? k : SkCanon(k.Substring(0, c)) + k.Substring(c); }
        static bool Quickable(string page, SkRow r)
        {
            page = SkCanon(page);
            return page != "home" && page != "quick" && page != "settings" && !r.Head && r.Cells == null && r.Keys == null && r.Month == null && r.Picture == null && r.Close == null
                   && (r.Click != null || r.Buttons != null) && !string.IsNullOrEmpty(r.Id ?? r.Title);
        }
        public void SkUsed(string page, SkRow r)
        {
            QuickLoad();
            if (!skLearn || !Quickable(page, r)) return;
            string k = QKey(page, r);
            int n; skUsage.TryGetValue(k, out n); skUsage[k] = n + 1;
            if (skUsage.Count > 120)
            {   // keep the list small: drop the ones used least
                var l = new List<KeyValuePair<string, int>>(skUsage); l.Sort((a, b) => b.Value.CompareTo(a.Value));
                skUsage.Clear(); for (int i = 0; i < 80; i++) skUsage[l[i].Key] = l[i].Value;
            }
            SaveUsage();
        }
        void SaveUsage() { var rows = new List<string[]>(); foreach (var kv in skUsage) rows.Add(new[] { kv.Key, kv.Value.ToString() }); SkSetRows("Usage", rows); }
        void SavePins() { var rows = new List<string[]>(); foreach (var p in skPins) rows.Add(new[] { p }); SkSetRows("Pins", rows); }
        public bool SkPinnable(string page, SkRow r) { return Quickable(page, r); }
        public bool SkIsPinned(string page, SkRow r) { QuickLoad(); return skPins.Contains(QKey(page, r)); }
        public void SkPin(string page, SkRow r)
        {
            QuickLoad();
            if (!Quickable(page, r)) return;
            string k = QKey(page, r);
            HomeLoad();
            bool had = skPins.Remove(k);
            if (!had) { skPins.Add(k); skHome.Insert(LastPickAt() + 1, k); } else skHome.Remove(k);
            SavePins(); SaveHome();      // (the row gets a little pin; no card, so the menu isn't covered)
        }
        // ================================================================ Personalize: how the menu looks and what's in its bar
        static readonly string[] AccentNames = { "Gold", "Ice blue", "Pink", "Mint", "Lavender", "Orange" };
        static readonly Color[] Accents = { Color.FromArgb(255, 214, 70), Color.FromArgb(140, 200, 255), Color.FromArgb(255, 140, 170), Color.FromArgb(130, 224, 150), Color.FromArgb(190, 160, 255), Color.FromArgb(255, 165, 80) };
        static readonly string[] SizeNames = { "Small", "Medium", "Large" };
        static readonly int[] SizeHs = { 480, 580, 700 };
        int skAccent, skSize = 1; string skStart = "home";
        List<string> skOrder, skHiddenPages;
        List<string[]> skBarCache;
        public int SkMenuH { get { return SizeHs[skSize]; } }
        void PersonalLoad()
        {
            int.TryParse(SkGet("Accent", "0"), out skAccent); if (skAccent < 0 || skAccent >= Accents.Length) skAccent = 0;
            if (!int.TryParse(SkGet("MenuSize", "1"), out skSize) || skSize < 0 || skSize > 2) skSize = 1;
            skStart = SkGet("StartPage", "home");
            skOrder = new List<string>(SkGet("PageOrder", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            skHiddenPages = new List<string>(SkGet("PagesHidden", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            Sk.Gold = Accents[skAccent];
            skBarCache = null;
        }
        List<string> FullOrder()
        {
            var l = new List<string>();
            foreach (var id in skOrder) if (Array.Exists(SkBox.Pages, p => p[2] == id) && !l.Contains(id)) l.Add(id);
            for (int i = 0; i < SkBox.Pages.Length; i++)
            {   // a tab the saved order doesn't know goes in after its neighbour in the default order
                string id = SkBox.Pages[i][2];
                if (l.Contains(id)) continue;
                int at = i == 0 ? -1 : l.IndexOf(SkBox.Pages[i - 1][2]);
                l.Insert(at < 0 ? Math.Min(i, l.Count) : at + 1, id);
            }
            l.Remove("home"); l.Insert(0, "home");
            return l;
        }
        public List<string[]> SkBar()
        {
            if (skOrder == null) PersonalLoad();
            if (skBarCache != null) return skBarCache;
            var l = new List<string[]>();
            foreach (var id in FullOrder()) if (!skHiddenPages.Contains(id) || id == "home" || id == "settings") l.Add(Array.Find(SkBox.Pages, p => p[2] == id));
            return skBarCache = l;
        }
        public string SkStartPage(string last)
        {
            QuickLoad();
            if (skStart == "last") return last ?? "home";
            return "home";
        }
        void SaveBar() { SkSet("PageOrder", string.Join(",", FullOrder().ToArray())); SkSet("PagesHidden", string.Join(",", skHiddenPages.ToArray())); skBarCache = null; }
        public void SkMovePageTo(string id, int slot)
        {   // a tab dragged in the bar: slot counts the tabs shown (Home stays first)
            var bar = SkBar(); var l = FullOrder();
            if (id == "home" || !l.Contains(id)) return;
            string before = slot < bar.Count ? bar[slot][2] : null;
            if (before == id) return;
            l.Remove(id);
            int at = before != null ? l.IndexOf(before) : l.Count;
            l.Insert(Math.Max(1, at < 0 ? l.Count : at), id);
            skOrder = l; SaveBar();
        }
        void PersonalPage(List<SkRow> rows)
        {
            if (skOrder == null) PersonalLoad();
            QuickLoad();
            Toggle(rows, "Bubbles", "Right Ctrl ×2", hotkeyOn ? "tap right Ctrl twice, quickly, to open or close the menu" : "off", hotkeyOn, v => { hotkeyOn = v; SkSet("RightCtrl", v ? "1" : "0"); });
            string[] looks = { "a round button · drag it anywhere", "a round button that fades till the mouse comes near", "a little bar with the time and weather (or the running timer)", "a slim handle on the side of the screen · drag it up or down", "open the menu from the tray icon or right Ctrl \u00d72" };
            rows.Add(new SkRow { Who = "Bubbles", Icon = Sk.IApps, Title = "Menu button", Sub = looks[skButtonOn ? SkButtonStyle : 4], Stay = true });
            rows.Add(new SkRow { Seg = new[] { "Circle", "Faded", "Pill", "Edge tab", "Off" }, SegOn = skButtonOn ? SkButtonStyle : 4, OnSeg = i => SkSetButtonStyle(i) });
            EngineRows(rows);

            rows.Add(new SkRow { Icon = Sk.IColour, Id = "accent", Title = "Colour: " + AccentNames[skAccent], Sub = "the highlights, buttons and icons" }
                     .Btn("‹", delegate { SetAccent((skAccent + Accents.Length - 1) % Accents.Length); }).Btn("›", delegate { SetAccent((skAccent + 1) % Accents.Length); }));
            var size = new SkRow { Icon = "\uE740", Id = "size", Title = "Size: " + SizeNames[skSize], Sub = "how tall the menu is (" + SizeHs[skSize] + " px)" };
            for (int i = 0; i < 3; i++) { int ii = i; size.Btn(SizeNames[i], delegate { skSize = ii; SkSet("MenuSize", ii.ToString()); }); }
            rows.Add(size);
            var start = new SkRow { Icon = "\uE80F", Id = "start", Title = "Opens on: " + (skStart == "last" ? "the last page" : "Home") };
            start.Btn("Home", delegate { skStart = "home"; SkSet("StartPage", "home"); }).Btn("Last", delegate { skStart = "last"; SkSet("StartPage", "last"); });
            rows.Add(start);
            Toggle(rows, null, "Search bar", "type commands like 'timer 10'", skSearch, v => { skSearch = v; SkSet("Search", v ? "1" : "0"); });
            foreach (var r in rows) if (r.Who == null && r.Icon == null) r.Icon = "\uE721";
            rows.Add(new SkRow { Head = true, Title = "PAGES IN THE BAR" });
            var order = FullOrder();
            for (int i = 0; i < order.Count; i++)
            {
                string id = order[i];
                var pg = Array.Find(SkBox.Pages, p => p[2] == id);
                bool fixedOn = id == "home" || id == "settings", on = fixedOn || !skHiddenPages.Contains(id);
                var r = new SkRow { Icon = pg[0], IconColor = on ? Sk.Gold : Sk.Dim, Id = "page " + id, Title = pg[1], Sub = id == "home" ? "always first" : id == "settings" ? "always shown (so you can get back here)" : on ? "shown · click to hide" : "hidden · click to show",
                                    Right = Fixed(on ? "On" : "Off"), RightColor = on ? Sk.Green : Sk.Dim };
                if (!fixedOn) r.Click = delegate { if (!skHiddenPages.Remove(id)) skHiddenPages.Add(id); SaveBar(); };
                if (id != "home")
                {   // drag to reorder (Alt+Up/Down with the keyboard)
                    r.Group = "pages";
                    r.OnMove = (from, to) => { var l = FullOrder(); string pid = l[from + 1]; l.RemoveAt(from + 1); l.Insert(to + 1, pid); skOrder = l; SaveBar(); };
                    r.Sub += " · drag to move";
                }
                rows.Add(r);
            }
            NotesFolderRows(rows);
            QuitRow(rows);
            HomeSettings(rows);
            rows.Add(new SkRow { Icon = Sk.IRefresh, IconColor = Sk.Dim, Title = "Back to the defaults", Sub = "colour, size, the bar's pages and order", Click = delegate {
                foreach (var k in new[] { "Accent", "MenuSize", "StartPage", "PageOrder", "PagesHidden" }) SkSet(k, ""); SkSet("Accent", "0"); SkSet("MenuSize", "1"); SkSet("StartPage", "home"); PersonalLoad(); } });
        }
        void HomeSettings(List<SkRow> rows)
        {   // what Home shows, in order: drag to arrange, click a section to switch it off
            HomeLoad();
            rows.Add(new SkRow { Head = true, Title = "HOME" });
            var find = PickFinder();
            foreach (var k in skHome)
            {
                string key = k;
                SkRow r;
                if (key.StartsWith("@"))
                {
                    var a = Array.Find(HomeAutos, x => x[0] == key);
                    bool on = !skHomeOff.Contains(key);
                    r = new SkRow { Icon = a[3], IconColor = on ? Sk.Gold : Sk.Dim, Title = a[1], Sub = a[2] + (on ? "" : " · off"), Right = Fixed(on ? "On" : "Off"), RightColor = on ? Sk.Green : Sk.Dim,
                                    Click = delegate { if (!skHomeOff.Remove(key)) skHomeOff.Add(key); SaveHome(); } };
                }
                else
                {
                    var live = find(key);
                    int cut = key.IndexOf('\u0001');
                    string page = cut > 0 ? key.Substring(0, cut) : "", name = cut > 0 ? key.Substring(cut + 1) : key;
                    var pg = Array.Find(SkBox.Pages, p => p[2] == page);
                    r = new SkRow { Icon = live != null && live.Icon != null ? live.Icon : Sk.IStar, Title = live != null ? live.Title : name, Sub = "pinned from " + (pg != null ? pg[1] : page) + (live == null ? " · not there right now" : ""), Pinned = true };
                    r.Btn(Sk.IClose, delegate { skPins.Remove(key); skHome.Remove(key); SavePins(); SaveHome(); });
                }
                r.Group = "home";
                r.OnMove = (from, to) => { string m = skHome[from]; skHome.RemoveAt(from); skHome.Insert(to, m); SaveHome(); };
                rows.Add(r);
            }
            rows.Add(new SkRow { Icon = "\uE718", IconColor = Sk.Dim, Title = "Add things by right-clicking them on any tab", Sub = "drag the rows above to arrange Home" });
            Toggle(rows, null, "Learn what I use", "counts clicks on this PC only, for “You use these a lot”", skLearn, v => { skLearn = v; SkSet("Learn", v ? "1" : "0"); });
            rows[rows.Count - 1].Icon = v2(skLearn);
            rows.Add(new SkRow { Icon = Sk.IRefresh, IconColor = Sk.Dim, Title = "Forget what it learned", Sub = skUsage.Count + " things counted (Home's picks stay)", Click = delegate { skUsage.Clear(); SaveUsage(); } });
        }
        static string v2(bool on) { return on ? "\uE73E" : "\uE711"; }
        void SetAccent(int i) { skAccent = i; SkSet("Accent", i.ToString()); Sk.Gold = Accents[i]; }
    }
}
