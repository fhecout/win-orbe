using System.Text.RegularExpressions;

namespace WinOrbe;

sealed class CalendarEvent {
    public string Title = "", Location = "", Notes = "", Uid; public DateTime Start, End; public bool AllDay, Own; public Color Color = C.Blue; string meeting; bool looked;
    static readonly Regex Links = new Regex(@"https://(?:meet\.google\.com/[a-z0-9-]+|[\w.-]*zoom\.us/(?:j|my|w|s)/[^\s<>""\\]+|teams\.microsoft\.com/(?:l/meetup-join|meet)/[^\s<>""\\]+|teams\.live\.com/meet/[^\s<>""\\]+|[\w.-]+\.webex\.com/[^\s<>""\\]+)", RegexOptions.IgnoreCase);
    public string Meeting { get { if (!looked) { looked = true; var m = Links.Match(Location + " " + Notes); meeting = m.Success ? m.Value.TrimEnd('.', ',', ')', ';') : null; } return meeting; } }
    public string DurationText { get { int m = (int)(End - Start).TotalMinutes; return m < 60 ? m + " min" : m % 60 == 0 ? m / 60 + " h" : $"{m / 60} h {m % 60} min"; } }
}

/// Junta sozinho o calendário do Windows, o Outlook clássico, o que foi criado no Orbe e, se a pessoa quiser, links iCal.
sealed class CalendarService : Observable {
    static readonly Color[] Palette = { C.Blue, C.Green, C.Orange, C.Purple, C.Pink, C.Red }; List<CalendarEvent> all = new List<CalendarEvent>(); DateTime read; bool busy; System.Windows.Threading.DispatcherTimer timer; readonly HashSet<string> told = new HashSet<string>(); string links = null; List<OwnEvent> own = Store.Load<List<OwnEvent>>("compromissos") ?? new List<OwnEvent>();
    public string Error { get; private set; } public bool Connected => App.Settings.CalendarEnabled;
    /// Falso enquanto nenhuma agenda de fora do Orbe foi encontrada.
    public bool HasAccount { get; private set; } public bool Loaded { get; private set; } public string Sources { get; private set; } = "";
    public List<CalendarEvent> Upcoming { get { var n = DateTime.Now; return Connected ? all.Where(e => e.End > n && (e.Own || e.Start < DateTime.Today.AddDays(2))).OrderBy(e => !e.AllDay || e.Start > n).ThenBy(e => e.Start).OrderBy(e => e.AllDay).ToList() : new List<CalendarEvent>(); } }
    public CalendarEvent Soon { get { var n = DateTime.Now; return Connected ? all.Where(e => !e.AllDay && e.End > n && (e.Start - n).TotalMinutes <= 15 && (n - e.Start).TotalMinutes <= 5).OrderBy(e => e.Start).FirstOrDefault() : null; } }
    public static string Countdown(DateTime start) { double m = (start - DateTime.Now).TotalMinutes; return m > 0 ? "em " + Math.Max(1, (int)Math.Ceiling(m)) + " min" : "agora"; }
    public void Start() { App.Settings.Changed += Sync; Sync(); }
    void Sync() {
        var l = Connected ? "1" + string.Join("\n", App.Settings.CalendarLinks) : ""; if (l != links) { links = l; all = Own(); Error = null; Raise(); if (Connected) Reload(true); }
        if (Connected && timer == null) timer = Ui.Every(15, Tick); else if (!Connected) { timer?.Stop(); timer = null; App.Activities.RemoveLive("meeting"); }
    }
    void Tick() {
        if ((DateTime.UtcNow - read).TotalSeconds > 300) Reload(); var s = Soon;
        if (s == null || !App.Settings.MeetingAlerts) App.Activities.RemoveLive("meeting");
        else App.Activities.SetLive(new Live { Id = "meeting", Priority = 40, Kind = WidgetKind.prompter, Leading = () => new Ico("video.fill", 12, C.Green).Left().MidY(), Trailing = () => new Left() });
        if (App.Settings.MeetingAlerts) foreach (var e in all) { double sec = (e.Start - DateTime.Now).TotalSeconds; if (!e.AllDay && sec > 0 && sec <= 330 && told.Add(e.Uid + e.Start.Ticks)) Alert(e); } Raise();
    }
    void Alert(CalendarEvent e) => App.Activities.Post(new Activity {
        Symbol = e.Meeting != null ? "video.fill" : "calendar", Tint = C.Green, Title = App.Settings.PrivacyMode ? "Compromisso" : e.Title, Subtitle = "Começa " + Countdown(e.Start), ActionTitle = e.Meeting != null ? "Entrar" : null, Action = () => Shell.Open(e.Meeting), SecondaryTitle = "Ver pauta", Secondary = () => App.Manager.Open(WidgetKind.prompter, true), Duration = 8
    });
    sealed class Left : View {
        readonly TextBlock t = U.Digits("", 10, C.Green); System.Windows.Threading.DispatcherTimer tick; public Left() { t.HorizontalAlignment = HorizontalAlignment.Right; Children.Add(t); }
        protected override void Shown() => tick = Ui.Every(10, Refresh); protected override void Hidden() => tick?.Stop(); protected override void Refresh() { var s = App.Calendar.Soon; double m = s == null ? 0 : (s.Start - DateTime.Now).TotalMinutes; t.Text = m > 0 ? (int)Math.Ceiling(m) + " min" : "agora"; }
    }
    List<CalendarEvent> Own() => own.Where(e => e.Title != null).Select(e => new CalendarEvent { Uid = e.Id, Title = e.Title, Start = DateTime.SpecifyKind(e.Start, DateTimeKind.Unspecified), End = DateTime.SpecifyKind(e.Start, DateTimeKind.Unspecified).AddMinutes(e.Minutes), AllDay = e.AllDay, Own = true, Color = C.Purple }).ToList();
    bool again;
    public void Reload(bool now = false) {
        if (!Connected) return; if (busy) { again |= now; return; } if (!now && (DateTime.UtcNow - read).TotalSeconds < 45) return; busy = true; read = DateTime.UtcNow; var urls = App.Settings.CalendarLinks.ToArray(); DateTime from = DateTime.Today, to = from.AddDays(2);
        Task.Run(async () => {
            var found = new List<CalendarEvent>(); var from2 = new List<string>(); string err = null; int i = 0;
            var win = await WindowsCalendar.Read(from, to); if (win != null) { found.AddRange(win); from2.Add("Windows"); } var ol = await OutlookCalendar.Read(from, to); if (ol != null) { found.AddRange(ol); from2.Add("Outlook"); }
            foreach (var u in urls) { var color = Palette[i++ % Palette.Length]; try { var url = Regex.Replace(u, "^webcal://", "https://"); if (!url.StartsWith("https://")) throw new Exception("link"); var ics = await Web.Get(url); if (!ics.Contains("BEGIN:VCALENDAR")) throw new Exception("não é um calendário"); foreach (var e in Ics.Read(ics, from, to)) { e.Color = color; found.Add(e); } from2.Add("link " + i); } catch (Exception e) { Log.Write("calendário: " + e.GetType().Name); err = "Não consegui ler o link do calendário. Confira nas configurações."; } }
            // A mesma reunião pode vir de dois lugares.
            found = found.GroupBy(e => e.Title.Trim().ToLowerInvariant() + e.Start.Ticks + e.AllDay).Select(g => g.OrderByDescending(e => e.Meeting != null).First()).ToList();
            Ui.Post(() => { busy = false; Loaded = true; Error = err; HasAccount = from2.Count > 0 || urls.Length > 0; Sources = string.Join(", ", from2); if (Connected) { all = found.Concat(Own()).ToList(); Raise(); if (timer != null) Tick(); } if (again) { again = false; Reload(true); } });
        });
    }
    /// Abre o calendário do Windows (hoje, o Outlook).
    public void OpenApp() { if (Installed("outlookcal")) { if (Shell.Open("outlookcal:")) return; } var l = links ?? ""; Shell.Open(l.Contains("google") ? "https://calendar.google.com" : "https://outlook.live.com/calendar"); }
    static bool Installed(string scheme) { try { using (var k = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(scheme)) return k != null; } catch { return false; } }
    public static void AddAccount() { if (Environment.OSVersion.Version.Major >= 10) Shell.Open("ms-settings:emailandaccounts"); }
    /// Fica guardado no Orbe, com aviso 5 minutos antes.
    public OwnEvent CreateEvent(string text) { var e = QuickEvent.Parse(text, DateTime.Now); own = own.Where(x => x.Start.AddMinutes(x.Minutes) > DateTime.Now.AddDays(-7)).Append(e).ToList(); Store.SaveSoon(() => own, "compromissos"); all = all.Where(x => !x.Own).Concat(Own()).ToList(); Raise(); return e; }
    public void Delete(string id) { own = own.Where(x => x.Id != id).ToList(); Store.SaveSoon(() => own, "compromissos"); all = all.Where(x => !x.Own).Concat(Own()).ToList(); Raise(); }
}

/// Leitor de arquivos iCal, com repetição.
static class Ics {
    sealed class Item { public string Uid = "", Title = "", Loc = "", Notes = "", Rule, Status; public DateTime Start, End; public bool AllDay; public TimeZoneInfo Zone; public HashSet<DateTime> Except = new HashSet<DateTime>(); public DateTime? Replaces; public TimeSpan? Length; }
    static readonly Dictionary<string, string> Zones = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
        ["America/Sao_Paulo"] = "E. South America Standard Time", ["America/Bahia"] = "Bahia Standard Time", ["America/Fortaleza"] = "SA Eastern Standard Time", ["America/Recife"] = "SA Eastern Standard Time", ["America/Belem"] = "SA Eastern Standard Time", ["America/Manaus"] = "SA Western Standard Time", ["America/Cuiaba"] = "Central Brazilian Standard Time", ["America/Campo_Grande"] = "Central Brazilian Standard Time", ["America/Porto_Velho"] = "SA Western Standard Time", ["America/Rio_Branco"] = "SA Pacific Standard Time",
        ["America/Argentina/Buenos_Aires"] = "Argentina Standard Time", ["America/New_York"] = "Eastern Standard Time", ["America/Chicago"] = "Central Standard Time", ["America/Denver"] = "Mountain Standard Time", ["America/Los_Angeles"] = "Pacific Standard Time", ["America/Toronto"] = "Eastern Standard Time", ["America/Mexico_City"] = "Central Standard Time (Mexico)", ["America/Bogota"] = "SA Pacific Standard Time", ["America/Santiago"] = "Pacific SA Standard Time",
        ["Europe/Lisbon"] = "GMT Standard Time", ["Europe/London"] = "GMT Standard Time", ["Europe/Dublin"] = "GMT Standard Time", ["Europe/Madrid"] = "Romance Standard Time", ["Europe/Paris"] = "Romance Standard Time", ["Europe/Berlin"] = "W. Europe Standard Time", ["Europe/Rome"] = "W. Europe Standard Time", ["Europe/Amsterdam"] = "W. Europe Standard Time", ["Asia/Shanghai"] = "China Standard Time", ["Asia/Hong_Kong"] = "China Standard Time", ["Asia/Tokyo"] = "Tokyo Standard Time", ["Asia/Kolkata"] = "India Standard Time", ["Asia/Dubai"] = "Arabian Standard Time", ["Australia/Sydney"] = "AUS Eastern Standard Time", ["Etc/UTC"] = "UTC", ["UTC"] = "UTC", ["GMT"] = "UTC"
    };
    public static List<CalendarEvent> Read(string text, DateTime from, DateTime to) {
        var items = new List<Item>(); var offsets = new Dictionary<string, TimeZoneInfo>(); Item cur = null; string tz = null; int skip = 0;
        foreach (var line in Regex.Replace(text.Replace("\r\n", "\n"), "\n[ \t]", "").Split('\n')) {
            int c = Colon(line); if (c < 0) continue; var head = line.Substring(0, c); var v = line.Substring(c + 1); int sc = head.IndexOf(';'); var name = (sc < 0 ? head : head.Substring(0, sc)).ToUpperInvariant(); var par = sc < 0 ? "" : head.Substring(sc);
            if (name == "BEGIN") { if (v == "VEVENT") cur = new Item(); else if (cur != null) skip++; continue; } if (name == "END") { if (v == "VEVENT" && cur != null) { if (cur.Start != default) items.Add(cur); cur = null; skip = 0; } else if (skip > 0) skip--; continue; }
            if (cur == null) { if (name == "TZID") tz = v; else if (name == "TZOFFSETTO" && tz != null && !offsets.ContainsKey(tz)) { var m = Regex.Match(v, @"([+-])(\d\d)(\d\d)"); if (m.Success) { var o = new TimeSpan(int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value), 0); if (m.Groups[1].Value == "-") o = -o; try { offsets[tz] = TimeZoneInfo.CreateCustomTimeZone(tz, o, tz, tz); } catch { } } } continue; }
            if (skip > 0) continue;
            switch (name) {
                case "UID": cur.Uid = v; break; case "SUMMARY": cur.Title = Unescape(v); break; case "LOCATION": cur.Loc = Unescape(v); break; case "DESCRIPTION": cur.Notes += " " + Unescape(v); break; case "URL": case "X-GOOGLE-CONFERENCE": case "X-MICROSOFT-SKYPETEAMSMEETINGURL": cur.Notes += " " + v; break; case "RRULE": cur.Rule = v; break; case "STATUS": cur.Status = v; break;
                case "DTSTART": cur.Zone = Zone(par, v, offsets); cur.Start = When(v, out cur.AllDay); break; case "DTEND": { var z = Zone(par, v, offsets); var e = When(v, out bool d); cur.End = d || cur.Zone == null || z.Equals(cur.Zone) ? e : TimeZoneInfo.ConvertTime(e, z, cur.Zone); break; }
                case "DURATION": { var m = Regex.Match(v, @"P(?:(\d+)W)?(?:(\d+)D)?(?:T(?:(\d+)H)?(?:(\d+)M)?)?"); int g(int i) => m.Groups[i].Success ? int.Parse(m.Groups[i].Value) : 0; cur.Length = new TimeSpan(g(1) * 7 + g(2), g(3), g(4), 0); break; }
                case "EXDATE": foreach (var x in v.Split(',')) try { cur.Except.Add(Local(When(x, out bool d), Zone(par, x, offsets), d)); } catch { } break; case "RECURRENCE-ID": cur.Replaces = Local(When(v, out bool a), Zone(par, v, offsets), a); break;
            }
        }
        var moved = items.Where(i => i.Replaces.HasValue).ToLookup(i => i.Uid, i => i.Replaces.Value); var r = new List<CalendarEvent>();
        foreach (var i in items) {
            if (i.End == default) i.End = i.Start + (i.Length ?? (i.AllDay ? TimeSpan.FromDays(1) : TimeSpan.FromMinutes(30))); if (i.Status == "CANCELLED") continue; var len = i.End - i.Start;
            foreach (var s in i.Rule == null || i.Replaces.HasValue ? new[] { i.Start } : Expand(i, from.AddDays(-Math.Max(1, len.TotalDays) - 1), to.AddDays(1))) {
                var a = Local(s, i.Zone, i.AllDay); if (i.Rule != null && !i.Replaces.HasValue && (i.Except.Contains(a) || moved[i.Uid].Contains(a))) continue; var b = Local(s + len, i.Zone, i.AllDay); if (b <= from || a >= to) continue;
                r.Add(new CalendarEvent { Uid = i.Uid, Title = i.Title.Length == 0 ? "Sem título" : i.Title, Location = i.Loc, Notes = i.Notes, Start = a, End = b, AllDay = i.AllDay });
            }
        }
        return r;
    }
    static int Colon(string s) { bool q = false; for (int i = 0; i < s.Length; i++) { if (s[i] == '"') q = !q; else if (s[i] == ':' && !q) return i; } return -1; }
    static string Unescape(string s) => Regex.Replace(s, @"\\([nN,;\\])", m => m.Groups[1].Value.ToLower() == "n" ? "\n" : m.Groups[1].Value);
    static DateTime When(string v, out bool day) { v = v.Trim(); day = v.Length == 8; return DateTime.ParseExact(v.TrimEnd('Z'), day ? "yyyyMMdd" : "yyyyMMdd'T'HHmmss", System.Globalization.CultureInfo.InvariantCulture); }
    static TimeZoneInfo Zone(string par, string v, Dictionary<string, TimeZoneInfo> file) {
        if (v.Trim().EndsWith("Z")) return TimeZoneInfo.Utc; var m = Regex.Match(par, "TZID=\"?([^\";:]+)"); if (!m.Success) return TimeZoneInfo.Local; var id = m.Groups[1].Value;
        try { return TimeZoneInfo.FindSystemTimeZoneById(Zones.TryGetValue(id, out var w) ? w : id); } catch { return file.TryGetValue(id, out var z) ? z : TimeZoneInfo.Local; }
    }
    static DateTime Local(DateTime d, TimeZoneInfo z, bool day) { if (day || z == null) return d; try { return DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(d, DateTimeKind.Unspecified), z, TimeZoneInfo.Local), DateTimeKind.Unspecified); } catch { return d; } }
    static readonly string[] Days = { "SU", "MO", "TU", "WE", "TH", "FR", "SA" };
    static IEnumerable<DateTime> Expand(Item i, DateTime from, DateTime to) {
        var p = i.Rule.Split(';').Select(x => x.Split('=')).Where(x => x.Length == 2).GroupBy(x => x[0].ToUpper()).ToDictionary(x => x.Key, x => x.First()[1]); string f = p.TryGetValue("FREQ", out var q) ? q : ""; int step = p.TryGetValue("INTERVAL", out var iv) && int.TryParse(iv, out int n) ? Math.Max(1, n) : 1, count = p.TryGetValue("COUNT", out var ct) && int.TryParse(ct, out int k) ? k : int.MaxValue;
        var until = DateTime.MaxValue; if (p.TryGetValue("UNTIL", out var un)) try { until = When(un, out bool d); if (d) until = until.AddDays(1).AddSeconds(-1); else if (un.EndsWith("Z") && i.Zone != null) until = TimeZoneInfo.ConvertTimeFromUtc(until, i.Zone); } catch { }
        var by = (p.TryGetValue("BYDAY", out var bd) ? bd.Split(',') : new string[0]).Select(x => Regex.Match(x, @"^([+-]?\d+)?(\w\w)$")).Where(m => m.Success).Select(m => (m.Groups[1].Success ? int.Parse(m.Groups[1].Value) : 0, (DayOfWeek)Math.Max(0, Array.IndexOf(Days, m.Groups[2].Value)))).ToList();
        var md = (p.TryGetValue("BYMONTHDAY", out var bm) ? bm.Split(',') : new string[0]).Select(x => int.TryParse(x, out int d) ? d : 0).Where(d => d != 0).ToList(); int pos = p.TryGetValue("BYSETPOS", out var bp) && int.TryParse(bp, out int ps) ? ps : 0; var ws = p.TryGetValue("WKST", out var wk) && Array.IndexOf(Days, wk) >= 0 ? (DayOfWeek)Array.IndexOf(Days, wk) : DayOfWeek.Monday;
        int made = 0; var s = i.Start;
        for (int round = 0; round < 20000; round++) {
            var set = new List<DateTime>(); DateTime mark;
            if (f == "DAILY") { mark = s.AddDays(round * step); if (by.Count == 0 || by.Any(b => b.Item2 == mark.DayOfWeek)) set.Add(mark); }
            else if (f == "WEEKLY") { var w0 = s.AddDays(-(((int)s.DayOfWeek - (int)ws + 7) % 7)); mark = w0.AddDays(7 * round * step); if (by.Count == 0) set.Add(mark.AddDays((s - w0).TotalDays)); else for (int d = 0; d < 7; d++) if (by.Any(b => b.Item2 == mark.AddDays(d).DayOfWeek)) set.Add(mark.AddDays(d)); }
            else if (f == "MONTHLY" || f == "YEARLY") {
                mark = new DateTime(s.Year, s.Month, 1).Add(s.TimeOfDay); if (f == "MONTHLY") mark = mark.AddMonths(round * step); else { if (s.Year + round * step > 9998) yield break; mark = mark.AddYears(round * step); } int dim = DateTime.DaysInMonth(mark.Year, mark.Month);
                if (by.Count > 0) { foreach (var b in by) { var ds = Enumerable.Range(0, dim).Select(d => mark.AddDays(d)).Where(d => d.DayOfWeek == b.Item2).ToList(); if (b.Item1 == 0) set.AddRange(ds); else { int x = b.Item1 > 0 ? b.Item1 - 1 : ds.Count + b.Item1; if (x >= 0 && x < ds.Count) set.Add(ds[x]); } } set.Sort(); if (pos != 0) { int x = pos > 0 ? pos - 1 : set.Count + pos; set = x >= 0 && x < set.Count ? new List<DateTime> { set[x] } : new List<DateTime>(); } }
                else foreach (var d in md.Count > 0 ? md : new List<int> { s.Day }) { int x = d > 0 ? d : dim + d + 1; if (x >= 1 && x <= dim) set.Add(mark.AddDays(x - 1)); }
            } else { yield return s; yield break; }
            foreach (var d in set) { if (d < s) continue; if (d > until || ++made > count || d > to) yield break; if (d >= from) yield return d; }
            if (mark > to) yield break;
        }
    }
}
