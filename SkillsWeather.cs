// SkillsWeather.cs - Bubbles' weather (open-meteo.com, no key; only the city's name/coordinates are sent) and world clocks,
// plus the month calendar. Part of Desktop Penguins (see the build line in DesktopPenguins.cs).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Threading;
using System.Web.Script.Serialization;

namespace DesktopPenguins
{
    class SkWeather
    {
        public string City, Country;
        public double Lat, Lon;
        public int Offset;                   // seconds from UTC, there
        public double Temp, Feels, Wind, Humidity;
        public int Code; public bool Day = true;
        public DateTime[] HourT; public double[] HourTemp; public int[] HourCode, HourRain;
        public DateTime[] DayT; public double[] DayMax, DayMin; public int[] DayCode, DayRain;
        public DateTime Got;
    }

    partial class PenguinApp
    {
        SkWeather wx;
        volatile bool wxBusy;
        string wxError;
        DateTime wxNext;
        string wxCity; double wxLat, wxLon;

        void SkWeatherInit()
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }   // TLS 1.2
            wxCity = SkGet("City", "Hanoi");
            double.TryParse(SkGet("Lat", "21.0245"), NumberStyles.Float, CultureInfo.InvariantCulture, out wxLat);
            double.TryParse(SkGet("Lon", "105.8412"), NumberStyles.Float, CultureInfo.InvariantCulture, out wxLon);
            wxNext = DateTime.Now.AddSeconds(4);
        }
        void SkWeatherTick()
        {
            if (ticks % 33 != 7 || wxBusy || DateTime.Now < wxNext) return;
            wxNext = DateTime.Now.AddMinutes(30);
            FetchWeather(wxCity, wxLat, wxLon, null);
        }

        // In the background; done() runs back on the UI thread with the result (null: failed)
        void FetchWeather(string city, double lat, double lon, Action<SkWeather> done)
        {
            if (wxBusy && done == null) return;
            wxBusy = true;
            var ui = SynchronizationContext.Current;
            ThreadPool.QueueUserWorkItem(delegate
            {
                SkWeather w = null; string err = null;
                try { w = GetWeather(lat, lon); w.City = city; }
                catch (Exception ex) { err = ex.Message; }
                SendOrPostCallback back = delegate
                {
                    wxBusy = false;
                    if (w != null) { if (done == null || (Math.Abs(lat - wxLat) < 1e-6 && Math.Abs(lon - wxLon) < 1e-6)) wx = w; wxError = null; }
                    else { wxError = err; if (done == null) wxNext = DateTime.Now.AddMinutes(5); }
                    if (done != null) done(w);
                };
                if (ui != null) ui.Post(back, null); else back(null);
            });
        }

        static object Json(string url)
        {
            using (var wc = new WebClient())
            {
                wc.Encoding = System.Text.Encoding.UTF8;
                wc.Headers[HttpRequestHeader.UserAgent] = "DesktopPenguins";
                string s = wc.DownloadString(url);
                return new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 }.DeserializeObject(s);
            }
        }
        static double Num(object o) { return o == null ? 0 : Convert.ToDouble(o, CultureInfo.InvariantCulture); }
        static object[] Arr(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) ? o as object[] : null; }
        static Dictionary<string, object> Obj(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) ? o as Dictionary<string, object> : null; }

        static SkWeather GetWeather(double lat, double lon)
        {
            string url = "https://api.open-meteo.com/v1/forecast?latitude=" + lat.ToString(CultureInfo.InvariantCulture) + "&longitude=" + lon.ToString(CultureInfo.InvariantCulture)
                + "&current=temperature_2m,apparent_temperature,weather_code,wind_speed_10m,relative_humidity_2m,is_day"
                + "&hourly=temperature_2m,weather_code,precipitation_probability"
                + "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max&timezone=auto&forecast_days=3";
            var d = Json(url) as Dictionary<string, object>;
            if (d == null) throw new Exception("no answer");
            var w = new SkWeather { Lat = lat, Lon = lon, Got = DateTime.Now };
            object off; if (d.TryGetValue("utc_offset_seconds", out off)) w.Offset = (int)Num(off);
            var cur = Obj(d, "current");
            if (cur != null)
            {
                w.Temp = Num(cur["temperature_2m"]); w.Feels = Num(cur["apparent_temperature"]); w.Code = (int)Num(cur["weather_code"]);
                w.Wind = Num(cur["wind_speed_10m"]); w.Humidity = Num(cur["relative_humidity_2m"]); w.Day = Num(cur["is_day"]) > 0;
            }
            var h = Obj(d, "hourly");
            var ht = Arr(h, "time");
            if (ht != null)
            {
                int n = ht.Length;
                w.HourT = new DateTime[n]; w.HourTemp = new double[n]; w.HourCode = new int[n]; w.HourRain = new int[n];
                var tt = Arr(h, "temperature_2m"); var cc = Arr(h, "weather_code"); var rr = Arr(h, "precipitation_probability");
                for (int i = 0; i < n; i++)
                {
                    w.HourT[i] = DateTime.ParseExact((string)ht[i], "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);
                    w.HourTemp[i] = tt != null ? Num(tt[i]) : 0; w.HourCode[i] = cc != null ? (int)Num(cc[i]) : 0; w.HourRain[i] = rr != null ? (int)Num(rr[i]) : 0;
                }
            }
            var dd = Obj(d, "daily");
            var dt = Arr(dd, "time");
            if (dt != null)
            {
                int n = dt.Length;
                w.DayT = new DateTime[n]; w.DayMax = new double[n]; w.DayMin = new double[n]; w.DayCode = new int[n]; w.DayRain = new int[n];
                var mx = Arr(dd, "temperature_2m_max"); var mn = Arr(dd, "temperature_2m_min"); var cc = Arr(dd, "weather_code"); var rr = Arr(dd, "precipitation_probability_max");
                for (int i = 0; i < n; i++)
                {
                    w.DayT[i] = DateTime.ParseExact((string)dt[i], "yyyy-MM-dd", CultureInfo.InvariantCulture);
                    w.DayMax[i] = mx != null ? Num(mx[i]) : 0; w.DayMin[i] = mn != null ? Num(mn[i]) : 0;
                    w.DayCode[i] = cc != null ? (int)Num(cc[i]) : 0; w.DayRain[i] = rr != null && rr[i] != null ? (int)Num(rr[i]) : 0;
                }
            }
            return w;
        }

        // A city's name -> where it is
        static bool Geocode(string q, out string name, out double lat, out double lon)
        {
            name = null; lat = lon = 0;
            var d = Json("https://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(q) + "&count=1&language=en&format=json") as Dictionary<string, object>;
            var res = Arr(d, "results");
            if (res == null || res.Length == 0) return false;
            var r = res[0] as Dictionary<string, object>;
            if (r == null) return false;
            lat = Num(r["latitude"]); lon = Num(r["longitude"]);
            object c; string country = r.TryGetValue("country", out c) ? c as string : null;
            name = (string)r["name"] + (string.IsNullOrEmpty(country) ? "" : ", " + country);
            return true;
        }

        // ---- what the codes mean
        static string WxWords(int c)
        {
            if (c == 0) return "Clear";
            if (c == 1) return "Mostly clear";
            if (c == 2) return "Partly cloudy";
            if (c == 3) return "Cloudy";
            if (c == 45 || c == 48) return "Fog";
            if (c >= 51 && c <= 57) return "Drizzle";
            if (c >= 61 && c <= 67) return c >= 65 ? "Heavy rain" : "Rain";
            if (c >= 71 && c <= 77) return "Snow";
            if (c >= 80 && c <= 82) return "Showers";
            if (c == 85 || c == 86) return "Snow showers";
            if (c >= 95) return "Thunderstorm";
            return "—";
        }
        static string WxGlyph(int c, bool day)
        {
            if (c == 0 || c == 1) return day ? "☀" : "☾";        // sun / moon
            if (c == 2) return day ? "⛅" : "☁";
            if (c == 3 || c == 45 || c == 48) return "☁";
            if ((c >= 71 && c <= 77) || c == 85 || c == 86) return "❄";
            if (c >= 95) return "⚡";
            return "☔";                                                // umbrella with rain
        }
        public string WeatherGlyph() { return wx != null ? WxGlyph(wx.Code, wx.Day) : "☁"; }
        public string WeatherShort() { return wx != null ? Math.Round(wx.Temp) + "°" : "Weather"; }
        public string WeatherHeader() { return wx != null ? Math.Round(wx.Temp) + "°C  " + WxWords(wx.Code) : wxBusy ? "…" : null; }
        public string WeatherCity() { return wxCity ?? ""; }
        public SkWeather Weather { get { return wx; } }

        void WeatherRows(List<SkRow> rows, string city)
        {
            if (!string.IsNullOrEmpty(city) && !city.Equals(wxCity, StringComparison.OrdinalIgnoreCase)) { CityRows(rows, city); return; }
            if (wx == null)
            {
                rows.Add(new SkRow { Who = "Bubbles", Icon = "☁", Title = wxBusy ? "Asking the sky about " + wxCity + "…" : "No weather yet", Sub = wxError ?? "needs the internet",
                                     Click = delegate { wxNext = DateTime.MinValue; }, Right = delegate { return wxBusy ? "…" : ""; } });
                if (!wxBusy) FetchWeather(wxCity, wxLat, wxLon, delegate { if (skBox != null && skBox.Visible) skBox.Rebuild(); });
                rows.Add(new SkRow { Who = "Bubbles", Icon = Sk.IGlobe, Title = "Change the city…", Sub = "now " + wxCity, Click = delegate { AskCity(); } });
                return;
            }
            var w = wx;
            rows.Add(new SkRow { Who = "Bubbles", Icon = WxGlyph(w.Code, w.Day), Primary = true, Title = Math.Round(w.Temp) + "°C, " + WxWords(w.Code).ToLowerInvariant() + " in " + w.City,
                                 Sub = "feels " + Math.Round(w.Feels) + "° · wind " + Math.Round(w.Wind) + " km/h · humidity " + Math.Round(w.Humidity) + "% · " + Ago(w.Got),
                                 Click = delegate { Launch("https://open-meteo.com/en/docs#latitude=" + w.Lat.ToString(CultureInfo.InvariantCulture) + "&longitude=" + w.Lon.ToString(CultureInfo.InvariantCulture)); } }
                     .Btn(Sk.IRefresh, delegate { FetchWeather(wxCity, wxLat, wxLon, delegate { if (skBox != null && skBox.Visible) skBox.Rebuild(); }); }));
            // the next 12 hours, every 2 (in the city's own time)
            if (w.HourT != null)
            {
                var there = DateTime.UtcNow.AddSeconds(w.Offset);
                int start = Array.FindIndex(w.HourT, t => t > there.AddMinutes(-30));
                if (start >= 0)
                {
                    var cells = new List<string[]>();
                    for (int i = start; i < w.HourT.Length && cells.Count < 8; i += 2)
                    {
                        bool day = w.HourT[i].Hour >= 6 && w.HourT[i].Hour < 18;
                        cells.Add(new[] { cells.Count == 0 ? "now" : w.HourT[i].ToString("HH:mm"), WxGlyph(w.HourCode[i], day), Math.Round(w.HourTemp[i]) + "°", w.HourRain[i] >= 20 ? w.HourRain[i] + "%" : "" });
                    }
                    rows.Add(new SkRow { Cells = cells.ToArray() });
                }
            }
            if (w.DayT != null)
                for (int i = 0; i < w.DayT.Length && i < 3; i++)
                    rows.Add(new SkRow { Who = "Bubbles", Icon = WxGlyph(w.DayCode[i], true), Title = (i == 0 ? "Today" : i == 1 ? "Tomorrow" : w.DayT[i].ToString("dddd")) + " · " + WxWords(w.DayCode[i]),
                                         Sub = w.DayRain[i] > 0 ? w.DayRain[i] + "% chance of rain" : null, Right = Fixed(Math.Round(w.DayMax[i]) + "° / " + Math.Round(w.DayMin[i]) + "°") });
            rows.Add(new SkRow { Who = "Bubbles", Icon = Sk.IGlobe, Title = "Change the city…", Sub = "now " + wxCity + " (or type 'weather Paris' for a quick look)", Click = delegate { AskCity(); } });
        }
        static string Ago(DateTime t)
        {
            var s = DateTime.Now - t;
            return s.TotalMinutes < 2 ? "just now" : (int)s.TotalMinutes + " min ago";
        }

        // ---- "city Tokyo": find it, show its weather; Enter keeps it
        string cityAsked; SkWeather cityWx; string cityErr; bool cityBusy;
        void CityRows(List<SkRow> rows, string q)
        {
            if (q.Length < 2) { rows.Add(new SkRow { Who = "Bubbles", Icon = Sk.IGlobe, Title = "city Tokyo", Sub = "type a city" }); return; }
            if (!q.Equals(cityAsked, StringComparison.OrdinalIgnoreCase))
            {
                cityAsked = q; cityWx = null; cityErr = null; cityBusy = true;
                var asked = q;
                var ui = SynchronizationContext.Current;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    SkWeather w = null; string err = null;
                    try
                    {
                        Thread.Sleep(450);                       // wait for the typing to settle
                        if (asked != cityAsked) return;
                        string name; double la, lo;
                        if (Geocode(asked, out name, out la, out lo)) { w = GetWeather(la, lo); w.City = name; }
                        else err = "No place called '" + asked + "'";
                    }
                    catch (Exception ex) { err = ex.Message; }
                    SendOrPostCallback back = delegate
                    {
                        if (asked != cityAsked) return;
                        cityWx = w; cityErr = err; cityBusy = false;
                        if (skBox != null && skBox.Visible) skBox.Rebuild();
                    };
                    if (ui != null) ui.Post(back, null);
                });
            }
            if (cityBusy) { rows.Add(new SkRow { Who = "Bubbles", Icon = Sk.IGlobe, Title = "Looking for " + q + "…" }); return; }
            if (cityWx == null) { rows.Add(new SkRow { Who = "Bubbles", Icon = Sk.IGlobe, Title = cityErr ?? "Nothing found", Sub = "try another spelling" }); return; }
            var c = cityWx;
            var there = DateTime.UtcNow.AddSeconds(c.Offset);
            rows.Add(new SkRow { Who = "Bubbles", Icon = WxGlyph(c.Code, c.Day), Primary = true, Title = "Use " + c.City + " for the weather",
                                 Sub = Math.Round(c.Temp) + "°C, " + WxWords(c.Code).ToLowerInvariant() + " · it's " + there.ToString("HH:mm") + " there · Enter",
                                 Click = delegate { SetCity(c); } });
            rows.Add(new SkRow { Who = "Bubbles", Icon = Sk.IClock, Title = "Add a clock for " + c.City, Click = delegate { AddClock(c); } });
        }
        void SetCity(SkWeather c)
        {
            wxCity = c.City.Split(',')[0]; wxLat = c.Lat; wxLon = c.Lon; wx = c;
            SkSet("City", wxCity); SkSet("Lat", c.Lat.ToString("R", CultureInfo.InvariantCulture)); SkSet("Lon", c.Lon.ToString("R", CultureInfo.InvariantCulture));
            wxNext = DateTime.Now.AddMinutes(30);
            SkShow("Bubbles", "Weather for " + wxCity, Math.Round(c.Temp) + "°C, " + WxWords(c.Code).ToLowerInvariant(), 4, null, null, false);
        }

        // ================================================================ world clocks and the calendar
        void ClockEditRows(List<SkRow> rows, bool add, string city)
        {
            if (add) { CityRows(rows, city); rows.Reverse(); foreach (var r in rows) r.Primary = r.Title != null && r.Title.StartsWith("Add a clock"); return; }
            var k = skClocks.Find(c => c.City.StartsWith(city, StringComparison.OrdinalIgnoreCase));
            if (k == null) { rows.Add(new SkRow { Who = "Bubbles", Icon = Sk.IGlobe, Title = "No clock for '" + city + "'" }); return; }
            rows.Add(new SkRow { Who = "Bubbles", Icon = Sk.IClose, Primary = true, Title = "Remove the " + k.City + " clock", Sub = "Enter", Click = delegate { skClocks.Remove(k); SkSaveClocks(); } });
        }
        void AddClock(SkWeather c)
        {
            string name = c.City.Split(',')[0];
            skClocks.RemoveAll(k => k.City.Equals(name, StringComparison.OrdinalIgnoreCase));
            skClocks.Add(new SkClock { City = name, Offset = c.Offset, Fetched = DateTime.Now });
            SkSaveClocks();
            SkShow("Bubbles", "Clock added: " + name, "it's " + DateTime.UtcNow.AddSeconds(c.Offset).ToString("HH:mm") + " there", 4, null, null, false);
        }
        void ClockRows(List<SkRow> rows)
        {
            var now = DateTime.Now;
            rows.Add(new SkRow { Who = "Bubbles", Icon = Sk.IClock, Title = now.ToString("dddd d MMMM yyyy"), Sub = AmLich.Long(now) + " · week " + CultureInfo.InvariantCulture.Calendar.GetWeekOfYear(now, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday),
                                 Right = delegate { return DateTime.Now.ToString("HH:mm:ss"); } });
            rows.Add(new SkRow { Month = now });
            if (skClocks.Count > 0) rows.Add(new SkRow { Head = true, Title = "WORLD CLOCKS" });
            foreach (var k in skClocks)
            {
                var kk = k;
                int diff = (int)Math.Round((kk.Offset - TimeZoneInfo.Local.GetUtcOffset(DateTime.UtcNow).TotalSeconds) / 3600.0 * 2) ;
                string d = diff == 0 ? "same time" : (diff > 0 ? "+" : "−") + (Math.Abs(diff) / 2.0).ToString("0.#", CultureInfo.InvariantCulture) + " h";
                rows.Add(new SkRow { Who = "Bubbles", Icon = Sk.IGlobe, Title = kk.City, Sub = d,
                                     Right = delegate { var t = DateTime.UtcNow.AddSeconds(kk.Offset); return (t.Date != DateTime.Now.Date ? t.ToString("ddd ") : "") + t.ToString("HH:mm"); },
                                     RightColor = Sk.Ice, Close = delegate { skClocks.Remove(kk); SkSaveClocks(); } });
            }
            rows.Add(new SkRow { Who = "Bubbles", Icon = Sk.IAdd, Title = "Add a clock…", Sub = "for another city", Click = delegate { AskClock(); } });
            if (NextMeeting(36) != null) { rows.Add(new SkRow { Head = true, Title = "MEETINGS" }); MeetingRows(rows, false); }
        }
    }
}
