using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading;
using Windows.ApplicationModel.Appointments;

namespace WinOrbe;

/// O calendário do próprio Windows: as contas que a pessoa já tem em Configurações > Contas. Só leitura.
static class WindowsCalendar {
    static object store; static bool watching;
    /// Nulo quando o Windows não tem ou não libera nenhuma agenda.
    public static async Task<List<CalendarEvent>> Read(DateTime from, DateTime to) {
        if (Environment.OSVersion.Version.Major < 10) return null;
        try { return await Load(from, to); } catch (Exception e) { Log.Once("calendário do Windows: " + e.GetType().Name + " 0x" + e.HResult.ToString("X")); return null; }
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    static async Task<List<CalendarEvent>> Load(DateTime from, DateTime to) {
        var s = store as AppointmentStore ?? await AppointmentManager.RequestStoreAsync(AppointmentStoreAccessType.AllCalendarsReadOnly); if (s == null) return null; store = s;
        if (!watching) { watching = true; try { s.StoreChanged += (a, b) => Ui.Post(() => Ui.After(1, () => App.Calendar.Reload(true))); } catch { } }
        var cals = await s.FindAppointmentCalendarsAsync(); if (cals.Count == 0) return null; var r = new List<CalendarEvent>();
        foreach (var c in cals) {
            var o = new FindAppointmentsOptions { MaxCount = 100, IncludeHidden = false }; foreach (var p in new[] { AppointmentProperties.Subject, AppointmentProperties.Location, AppointmentProperties.StartTime, AppointmentProperties.Duration, AppointmentProperties.AllDay, AppointmentProperties.Details, AppointmentProperties.OnlineMeetingLink, AppointmentProperties.IsCanceledMeeting }) o.FetchProperties.Add(p);
            var k = Color.FromRgb(c.DisplayColor.R, c.DisplayColor.G, c.DisplayColor.B); if (k.R + k.G + k.B < 60) k = C.Blue;
            foreach (var a in await c.FindAppointmentsAsync(new DateTimeOffset(from), to - from, o)) {
                if (a.IsCanceledMeeting) continue; var start = a.AllDay ? a.StartTime.DateTime.Date : a.StartTime.LocalDateTime;
                r.Add(new CalendarEvent { Uid = a.LocalId, Title = string.IsNullOrWhiteSpace(a.Subject) ? "Sem título" : a.Subject, Location = a.Location ?? "", Notes = (a.OnlineMeetingLink ?? "") + " " + (a.Details ?? ""), Start = start, End = start + (a.Duration > TimeSpan.Zero ? a.Duration : a.AllDay ? TimeSpan.FromDays(1) : TimeSpan.FromMinutes(30)), AllDay = a.AllDay, Color = k });
            }
        }
        return r;
    }
}

/// O Outlook clássico, quando está aberto. O Orbe só pergunta a ele: não abre nem muda nada.
static class OutlookCalendar {
    [System.Runtime.InteropServices.DllImport("ole32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int CLSIDFromProgID(string id, out Guid clsid);
    [System.Runtime.InteropServices.DllImport("oleaut32.dll")] static extern int GetActiveObject(ref Guid clsid, IntPtr reserved, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.IUnknown)] out object o);
    static List<CalendarEvent> last; static DateTime day;
    /// Se o Outlook for fechado, vale o que ele informou por último hoje.
    public static async Task<List<CalendarEvent>> Read(DateTime from, DateTime to) {
        if (CLSIDFromProgID("Outlook.Application", out var id) != 0) return null; var done = new TaskCompletionSource<List<CalendarEvent>>();
        var t = new Thread(() => { try { done.TrySetResult(Load(id, from, to)); } catch (Exception e) { Log.Once("Outlook: " + e.GetType().Name + " 0x" + e.HResult.ToString("X")); done.TrySetResult(null); } }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
        var r = await Task.WhenAny(done.Task, Task.Delay(20000)) == done.Task ? done.Task.Result : null; if (r != null) { last = r; day = from; } return r ?? (day == from ? last : null);
    }
    static List<CalendarEvent> Load(Guid id, DateTime from, DateTime to) {
        if (GetActiveObject(ref id, IntPtr.Zero, out var o) != 0 || o == null) return null; dynamic app = o; dynamic items = app.GetNamespace("MAPI").GetDefaultFolder(9).Items; items.Sort("[Start]"); items.IncludeRecurrences = true;
        // O filtro do Outlook usa o formato de data do próprio Windows.
        dynamic few = items.Restrict("[Start] < '" + to.ToString("g") + "' AND [End] > '" + from.ToString("g") + "'"); var r = new List<CalendarEvent>(); dynamic a = few.GetFirst();
        for (int n = 0; a != null && n < 100; n++, a = few.GetNext()) try {
            int busy = a.MeetingStatus; if (busy == 5 || busy == 7) continue; string title = a.Subject, where = a.Location ?? "", notes = ""; try { notes = a.Body ?? ""; } catch { }
            r.Add(new CalendarEvent { Uid = a.EntryID, Title = string.IsNullOrWhiteSpace(title) ? "Sem título" : title, Location = where, Notes = notes, Start = a.Start, End = a.End, AllDay = a.AllDayEvent, Color = C.Blue });
        } catch (Exception e) { Log.Once("compromisso do Outlook: " + e.GetType().Name); }
        return r;
    }
}

/// Compromissos criados no próprio Orbe. Ficam só neste PC.
sealed class OwnEvent { public string Id { get; set; } = Guid.NewGuid().ToString("N"); public string Title { get; set; } public DateTime Start { get; set; } public int Minutes { get; set; } = 60; public bool AllDay { get; set; } }

/// Entende "Dentista amanhã 15h30", "reunião sexta às 9" e "25/12 almoço".
static class QuickEvent {
    static readonly string[] Week = { "domingo", "segunda", "terça", "quarta", "quinta", "sexta", "sábado" };
    public static OwnEvent Parse(string text, DateTime now) {
        var t = " " + text.Trim() + " "; DateTime? day = null; TimeSpan? hour = null; const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        Match cut(string pattern) { var m = Regex.Match(t, pattern, I); if (m.Success) t = t.Remove(m.Index, m.Length).Insert(m.Index, " "); return m; }
        var d = cut(@"\s(?:(?:no\s+)?dia\s+)?(\d{1,2})/(\d{1,2})(?:/(\d{2,4}))?(?=\s)");
        if (d.Success) { int y = d.Groups[3].Success ? int.Parse(d.Groups[3].Value) : now.Year; if (y < 100) y += 2000; try { day = new DateTime(y, int.Parse(d.Groups[2].Value), int.Parse(d.Groups[1].Value)); if (!d.Groups[3].Success && day < now.Date) day = day.Value.AddYears(1); } catch { return new OwnEvent { Title = text.Trim(), Start = Next(now) }; } }
        if (day == null && cut(@"\sdepois de amanh[ãa](?=\s)").Success) day = now.Date.AddDays(2); if (day == null && cut(@"\samanh[ãa](?=\s)").Success) day = now.Date.AddDays(1); if (day == null && cut(@"\shoje(?=\s)").Success) day = now.Date;
        if (day == null) { var w = cut(@"\s(?:n[ao]\s+)?(domingo|segunda|ter[çc]a|quarta|quinta|sexta|s[áa]bado)(?:-feira)?(?=\s)"); if (w.Success) { var n = w.Groups[1].Value.ToLowerInvariant().Replace("terca", "terça").Replace("sabado", "sábado"); int k = (Array.IndexOf(Week, n) - (int)now.DayOfWeek + 7) % 7; day = now.Date.AddDays(k == 0 ? 7 : k); } }
        var h = cut(@"\s(?:[àa]s?\s+)?([01]?\d|2[0-3])(?::([0-5]\d)|\s?h(?:oras?|([0-5]\d))?)(?=\s)"); if (!h.Success) h = cut(@"\s[àa]s\s+([01]?\d|2[0-3])(?=\s)");
        if (h.Success) hour = new TimeSpan(int.Parse(h.Groups[1].Value), h.Groups[2].Success ? int.Parse(h.Groups[2].Value) : h.Groups[3].Success ? int.Parse(h.Groups[3].Value) : 0, 0);
        var title = Regex.Replace(t, @"\s+", " ").Trim(' ', ',', '-'); if (title.Length == 0) title = "Compromisso"; title = char.ToUpper(title[0]) + title.Substring(1);
        if (day == null && hour == null) return new OwnEvent { Title = title, Start = Next(now) }; if (hour == null) return new OwnEvent { Title = title, Start = day.Value, AllDay = true, Minutes = 1440 };
        var s = (day ?? now.Date) + hour.Value; if (day == null && s <= now) s = s.AddDays(1); return new OwnEvent { Title = title, Start = s };
    }
    static DateTime Next(DateTime n) => n.Date.AddHours(n.Hour + 1);
}
