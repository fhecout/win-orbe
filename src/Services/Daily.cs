using System.Text.RegularExpressions;

namespace WinOrbe;

enum TimerMode { timer, pomodoro, stopwatch }

sealed class TimerService : Observable {
    public static readonly int[] Presets = { 5, 10, 15, 25, 45, 60 };
    public bool Active { get; private set; } public bool Running { get; private set; } public bool Paused => Active && !Running; public bool IsBreak { get; private set; }
    double total, left, elapsed; DateTime mark; Delay end;
    public TimerMode Mode { get => (TimerMode)App.Settings.Raw("timerMode", 0); set { if (Mode == value) return; Stop(); IsBreak = false; App.Settings.SetRaw("timerMode", (int)value); Raise(); } }
    public int FocusMinutes { get => App.Settings.Raw("focusMinutes", 25); set { App.Settings.SetRaw("focusMinutes", value); Raise(); } }
    public int BreakMinutes { get => App.Settings.Raw("breakMinutes", 5); set { App.Settings.SetRaw("breakMinutes", value); Raise(); } }
    public int GoalMinutes { get => App.Settings.Raw("goalMinutes", 120); set { App.Settings.SetRaw("goalMinutes", value); Raise(); } }
    static string Today => DateTime.Today.ToString("yyyy-MM-dd");
    public int FocusedToday => App.Settings.Raw("focusDay", "") == Today ? App.Settings.Raw("focusMinutesDone", 0) : 0;
    public double GoalProgress => GoalMinutes > 0 ? Math.Min(1, FocusedToday / (double)GoalMinutes) : 0;
    double Left => Running ? Math.Max(0, left - (DateTime.UtcNow - mark).TotalSeconds) : left; double Elapsed => Running ? elapsed + (DateTime.UtcNow - mark).TotalSeconds : elapsed;
    public double Progress => Mode == TimerMode.stopwatch || total <= 0 ? 0 : 1 - Left / total;
    public string Display { get { double v = Mode == TimerMode.stopwatch ? Elapsed : Active ? Math.Ceiling(Left) : (Mode == TimerMode.pomodoro ? (IsBreak ? BreakMinutes : FocusMinutes) : 25) * 60; int s = (int)v; return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60:00}:{s % 60:00}"; } }
    public void StartDefault() { if (Mode == TimerMode.stopwatch) { total = 0; elapsed = 0; Begin(); } else Start(Mode == TimerMode.pomodoro ? IsBreak ? BreakMinutes : FocusMinutes : 25); }
    public void Start(int minutes) { total = left = minutes * 60; Begin(); }
    void Begin() { Active = true; Resume(); ShowLive(); }
    void Resume() { mark = DateTime.UtcNow; Running = true; Schedule(); Raise(); }
    public void TogglePause() { if (!Active) { StartDefault(); return; } if (Running) { if (Mode == TimerMode.stopwatch) elapsed = Elapsed; else left = Left; Running = false; end?.Cancel(); Raise(); } else Resume(); }
    public void Stop() { end?.Cancel(); Active = Running = false; elapsed = left = total = 0; App.Activities.RemoveLive("timer"); Raise(); }
    /// Refaz a contagem depois que o PC volta do repouso.
    public void Schedule() { end?.Cancel(); if (!Running || Mode == TimerMode.stopwatch) return; end = Ui.After(Math.Max(0.05, Left), () => { if (Left > 0.3) Schedule(); else Finish(); }); }
    void Finish() {
        var mode = Mode; bool rest = IsBreak; int minutes = (int)Math.Round(total / 60); Stop(); string title = "Tempo esgotado", sub = minutes + " min", act = "Repetir"; Action go = () => Start(minutes);
        if (mode == TimerMode.pomodoro) {
            if (!rest) { int done = FocusedToday + minutes; App.Settings.SetRaw("focusDay", Today); App.Settings.SetRaw("focusMinutesDone", done); title = "Foco concluído"; sub = $"{done} de {GoalMinutes} min hoje"; act = "Pausa"; } else { title = "Pausa terminada"; sub = "Pronto para outro foco?"; act = "Focar"; }
            IsBreak = !rest; go = StartDefault; Raise();
        }
        if (App.Settings.TimerSound) SoundFx.Play(SoundFx.Kind.done); App.Orbe.Cheer();
        App.Activities.Post(new Activity { Symbol = rest ? "timer" : "checkmark.circle.fill", Tint = C.Orange, Title = title, Subtitle = sub, ActionTitle = act, Action = go, Duration = 10 });
    }
    void ShowLive() => App.Activities.SetLive(new Live { Id = "timer", Priority = 30, Kind = WidgetKind.timer, Leading = () => new Clock(), Trailing = () => new ClockRing() });
    sealed class Clock : View {
        readonly TextBlock t = U.Digits("", 11, C.Orange).Middle(); System.Windows.Threading.DispatcherTimer tick; public Clock() { Children.Add(t); Watch(App.Timer); }
        protected override void Shown() => tick = Ui.Every(0.5, Refresh); protected override void Hidden() => tick?.Stop(); protected override void Refresh() { t.Text = App.Timer.Display; t.Opacity = App.Timer.Paused ? 0.5 : 1; }
    }
    sealed class ClockRing : View {
        readonly Ring r = new Ring(14, 2.2, C.Orange); readonly Ico i = new Ico("stopwatch.fill", 11, C.Orange); System.Windows.Threading.DispatcherTimer tick; public ClockRing() { HorizontalAlignment = HorizontalAlignment.Right; Margin = new Thickness(0, 0, 2, 0); Children.Add(r); Children.Add(i); Watch(App.Timer); }
        protected override void Shown() => tick = Ui.Every(1, Refresh); protected override void Hidden() => tick?.Stop(); protected override void Refresh() { bool sw = App.Timer.Mode == TimerMode.stopwatch; r.Show(!sw); i.Show(sw); r.Set(App.Timer.Progress, C.Orange, true); }
    }
}
static class TimerModes { public static string Title(this TimerMode m) => m == TimerMode.timer ? "Temporizador" : m == TimerMode.pomodoro ? "Pomodoro" : "Cronômetro"; }

sealed class Note {
    public string Id { get; set; } = Guid.NewGuid().ToString("N"); public string Text { get; set; } = ""; public bool Pinned { get; set; } public DateTime Updated { get; set; } = DateTime.UtcNow;
    [System.Web.Script.Serialization.ScriptIgnore] public string Heading { get { var l = Text.Split('\n').Select(x => x.Trim().TrimStart('#', '-', '*', ' ')).FirstOrDefault(x => x.Length > 0) ?? "Nota vazia"; l = Regex.Replace(l, @"^\[( |x)\]\s*", ""); return l.Length > 60 ? l.Substring(0, 60) : l; } }
}
sealed class NotesService : Observable {
    List<Note> all = Store.Load<List<Note>>("notas") ?? new List<Note>(); public string SelectedId { get; private set; } public int FocusPulse { get; private set; }
    public NotesService() => SelectedId = Sorted.FirstOrDefault()?.Id;
    public List<Note> Sorted => all.OrderByDescending(n => n.Pinned).ThenByDescending(n => n.Updated).ToList(); public Note Selected => all.Find(n => n.Id == SelectedId);
    void Save() { Store.SaveSoon(() => all, "notas", 0.6); Raise(); }
    public void Select(string id) { SelectedId = id; Raise(); }
    public Note Create(string text = "") { var n = new Note { Text = text }; all.Add(n); SelectedId = n.Id; Save(); return n; }
    public void Update(string id, string text) { var n = all.Find(x => x.Id == id); if (n == null) { n = Create(text); return; } if (n.Text == text) return; n.Text = text; n.Updated = DateTime.UtcNow; Save(); }
    public void TogglePin(string id) { var n = all.Find(x => x.Id == id); if (n != null) { n.Pinned = !n.Pinned; Save(); } }
    public void Delete(string id) { all.RemoveAll(x => x.Id == id); if (SelectedId == id) SelectedId = Sorted.FirstOrDefault()?.Id; Save(); }
    public void ToggleCheck(string id, int line) {
        var n = all.Find(x => x.Id == id); if (n == null) return; var l = n.Text.Split('\n'); if (line < 0 || line >= l.Length) return;
        l[line] = l[line].Contains("[ ]") ? l[line].Replace("[ ]", "[x]") : l[line].Replace("[x]", "[ ]"); n.Text = string.Join("\n", l); n.Updated = DateTime.UtcNow; Save();
    }
    public void Focus() { FocusPulse++; Raise(); }
}

/// Água e pausa. Só olha há quanto tempo o mouse e o teclado estão parados.
sealed class WellbeingService {
    DateTime water = DateTime.UtcNow, rest = DateTime.UtcNow, last = DateTime.UtcNow; System.Windows.Threading.DispatcherTimer timer;
    public static int Cups { get => App.Settings.Raw("waterDay", "") == DateTime.Today.ToString("yyyy-MM-dd") ? App.Settings.Raw("waterCups", 0) : 0; set { App.Settings.SetRaw("waterDay", DateTime.Today.ToString("yyyy-MM-dd")); App.Settings.SetRaw("waterCups", value); } }
    public void Start() { App.Settings.Changed += Sync; Sync(); }
    void Sync() { bool on = App.Settings.WaterReminders || App.Settings.BreakReminders; if (on && timer == null) { water = rest = last = DateTime.UtcNow; timer = Ui.Every(30, Tick); } else if (!on) { timer?.Stop(); timer = null; } }
    void Tick() {
        var now = DateTime.UtcNow; bool slept = (now - last).TotalSeconds > 300; last = now; if (slept || Native.IdleSeconds() > 300) { rest = now; if (slept) water = now; return; }
        if (App.Manager.Locked || App.Settings.PauseActivities || App.Manager.IsOpen) return; var s = App.Settings;
        if (s.WaterReminders && (now - water).TotalMinutes >= s.WaterInterval) { water = now; Water(); }
        else if (s.BreakReminders && (now - rest).TotalMinutes >= s.BreakInterval) { int m = (int)(now - rest).TotalMinutes; rest = now; Break(m); }
    }
    public void Water() => App.Activities.Post(new Activity {
        Symbol = "drop.fill", Tint = C.Blue, Title = "Hora de beber água", Subtitle = Cups == 0 ? "Primeiro copo do dia" : Cups == 1 ? "1 copo hoje" : Cups + " copos hoje", ActionTitle = "Bebi", SecondaryTitle = "Depois",
        Action = () => { Cups++; App.Orbe.Cheer(3); }, Secondary = () => water = DateTime.UtcNow.AddMinutes(10 - App.Settings.WaterInterval), Duration = 12, Art = () => new OrbeBadge(OrbeMood.idle, "cup")
    });
    public void Break(int minutes) => App.Activities.Post(new Activity {
        Symbol = "figure.walk", Tint = C.Green, Title = minutes + " min direto no PC", Subtitle = "Levanta, estica e olha para longe", ActionTitle = "Pausa de 5 min", SecondaryTitle = "Agora não",
        Action = () => { App.Timer.Mode = TimerMode.timer; App.Timer.Start(5); }, Secondary = () => { }, Duration = 12, Art = () => new OrbeBadge(OrbeMood.idle, "coffee")
    });
}

/// Pull requests novos em repositórios públicos escolhidos.
sealed class PullRequestService : Observable {
    public readonly Dictionary<string, string> Status = new Dictionary<string, string>(); System.Windows.Threading.DispatcherTimer timer; string list = "";
    public void Start() { App.Settings.Changed += Sync; Sync(); }
    void Sync() { var l = string.Join(",", App.Settings.WatchedRepos); if (l == list) return; list = l; timer?.Stop(); timer = null; if (l.Length == 0) { Status.Clear(); Raise(); return; } timer = Ui.Every(300, Check); Check(); }
    /// Aceita dono/nome ou o endereço inteiro.
    public static string Normalize(string s) { var m = Regex.Match(s.Trim(), @"^(?:https?://github\.com/)?([\w.-]+)/([\w.-]+?)(?:\.git)?/?$"); return m.Success ? m.Groups[1].Value + "/" + m.Groups[2].Value : null; }
    void Check() { foreach (var r in App.Settings.WatchedRepos.Take(6).ToArray()) Ui.Run(() => One(r)); }
    async Task One(string repo) {
        try {
            var o = Json.Parse(await Web.Get($"https://api.github.com/repos/{repo}/pulls?state=open&per_page=20&sort=created&direction=desc")) as object[]; if (o == null) throw new Exception("resposta");
            var seen = App.Settings.Raw("pr:" + repo, -1.0); double max = Math.Max(0, seen);
            foreach (var p in o.Reverse()) { double n = Json.Num(p, "number") ?? 0; if (n > max) max = n; if (seen >= 0 && n > seen) { var url = Json.Text(p, "html_url"); App.Activities.Post(new Activity { Symbol = "arrow.triangle.pull", Tint = C.Purple, Title = "Pull request novo em " + repo.Split('/')[1], Subtitle = "#" + n + " " + Json.Text(p, "title"), ActionTitle = "Abrir", Action = () => { if (Shell.IsWebUrl(url)) Shell.Open(url); }, Duration = 9 }); } }
            App.Settings.SetRaw("pr:" + repo, max); Status[repo] = o.Length == 0 ? "Nenhum aberto" : o.Length == 1 ? "1 aberto" : o.Length + " abertos";
        } catch (System.Net.WebException e) { var c = (e.Response as System.Net.HttpWebResponse)?.StatusCode; Status[repo] = c == System.Net.HttpStatusCode.NotFound ? "Não achei. Repositório privado não aparece." : c == System.Net.HttpStatusCode.Forbidden ? "O GitHub pediu para esperar um pouco." : "Sem conexão com o GitHub."; }
        catch { Status[repo] = "Sem conexão com o GitHub."; }
        Raise();
    }
}

static class Web {
    public static async Task<string> Get(string url, int limit = 8_000_000) => System.Text.Encoding.UTF8.GetString(await Bytes(url, limit, 25).ConfigureAwait(false));
    public static async Task<byte[]> Bytes(string url, int limit, int seconds) {
        var r = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url); r.UserAgent = "WinOrbe"; r.Timeout = 20000; r.ReadWriteTimeout = 20000; r.AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate; r.MaximumAutomaticRedirections = 5;
        using (var stop = new System.Threading.CancellationTokenSource(seconds * 1000)) using (stop.Token.Register(r.Abort)) using (var res = await r.GetResponseAsync().ConfigureAwait(false)) using (var s = res.GetResponseStream()) {
            var ms = new System.IO.MemoryStream(); var b = new byte[32768]; int n; while ((n = await s.ReadAsync(b, 0, b.Length).ConfigureAwait(false)) > 0) { ms.Write(b, 0, n); if (ms.Length > limit) throw new Exception("resposta grande demais"); } return ms.ToArray();
        }
    }
}

/// Avisa quando um download termina.
sealed class DownloadService {
    static readonly HashSet<string> Partial = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".crdownload", ".download", ".part", ".partial", ".tmp", ".opdownload", ".aria2" };
    [System.Runtime.InteropServices.DllImport("shell32.dll")] static extern int SHGetKnownFolderPath([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPStruct)] Guid id, uint f, IntPtr t, out IntPtr p);
    public static string Folder { get { try { if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out var p) == 0) { var s = System.Runtime.InteropServices.Marshal.PtrToStringUni(p); System.Runtime.InteropServices.Marshal.FreeCoTaskMem(p); return s; } } catch { } return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"); } }
    System.IO.FileSystemWatcher w; readonly HashSet<string> watching = new HashSet<string>(StringComparer.OrdinalIgnoreCase); readonly Dictionary<string, DateTime> told = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
    public void Start() { App.Settings.Changed += Sync; Sync(); }
    void Sync() {
        bool on = App.Settings.DownloadAlerts; if (on == (w != null)) return; if (!on) { w.Dispose(); w = null; return; }
        try { w = new System.IO.FileSystemWatcher(Folder) { NotifyFilter = System.IO.NotifyFilters.FileName, InternalBufferSize = 32768 }; w.Created += (s, e) => Ui.Post(() => Look(e.FullPath)); w.Renamed += (s, e) => { bool finished = Partial.Contains(Path.GetExtension(e.OldFullPath)); Ui.Post(() => { if (finished) Look(e.FullPath); }); }; w.EnableRaisingEvents = true; } catch (Exception e) { Log.Error("downloads", e); w = null; }
    }
    void Look(string f) { if (Partial.Contains(Path.GetExtension(f)) || Path.GetFileName(f).StartsWith("~") || Path.GetFileName(f).StartsWith(".") || !watching.Add(f)) return; Wait(f, -1, 0); }
    /// Espera o tamanho parar de mudar.
    void Wait(string f, long size, int tries) => Ui.After(0.8, () => {
        long now; try { now = new System.IO.FileInfo(f).Length; } catch { watching.Remove(f); return; }
        if (now == 0 && tries < 4 || now != size) { if (tries < 4000) Wait(f, now, tries + 1); else watching.Remove(f); return; } watching.Remove(f); Announce(f);
    });
    void Announce(string f) {
        if (told.TryGetValue(f, out var t) && (DateTime.Now - t).TotalSeconds < 10) return; told[f] = DateTime.Now; App.Orbe.Cheer(3); bool hide = App.Settings.PrivacyMode;
        App.Activities.Post(new Activity { Symbol = "arrow.down.circle.fill", Tint = C.Green, Title = "Download terminou", Subtitle = hide ? "Arquivo novo em Downloads" : Path.GetFileName(f), Icon = Apps.Icon(f, 64, true), ActionTitle = "Abrir", Action = () => Shell.Open(f), SecondaryTitle = "Mostrar", Secondary = () => Shell.Reveal(f), Duration = 8 });
    }
}

/// Versão nova no GitHub: avisa, e atualiza por dentro do próprio Orbe.
sealed class UpdateService : Observable {
    /// De onde vêm as versões. Precisa ser público: o Orbe não leva senha nem chave de ninguém.
    public const string Repo = "fhecout/win-orbe"; public const string Page = "https://github.com/" + Repo + "/releases/latest"; const string Api = "https://api.github.com/repos/" + Repo + "/releases/latest";
    public enum Kind { idle, checking, upToDate, none, failed, available, installing, broken }
    public Kind State; public string Latest; string url, sha; bool waiting; System.Windows.Threading.DispatcherTimer timer;
    public static string Current => typeof(App).Assembly.GetName().Version.ToString(3);
    static bool Wanted => App.Settings.CheckForUpdates || App.Settings.AutoUpdate;
    public string Status => State switch { Kind.checking => "Verificando…", Kind.upToDate => "Você está na versão mais recente", Kind.none => "Ainda não há versão publicada para baixar", Kind.failed => "Não foi possível verificar", Kind.available => $"Versão {Latest} disponível", Kind.installing => $"Baixando a versão {Latest}…", Kind.broken => "Não deu para atualizar por aqui. Baixe pela página.", _ => "Versão " + Current };
    public void Start() {
        App.Settings.Changed += Sync; Sync(); var was = App.Settings.Raw("updatedFrom", "");
        if (was.Length > 0) { App.Settings.SetRaw("updatedFrom", ""); if (was != Current) App.Activities.Post(new Activity { Symbol = "checkmark.circle.fill", Tint = C.Green, Title = "Win Orbe atualizado", Subtitle = "Agora na versão " + Current, Duration = 5 }); }
        // A versão anterior fica guardada até a nova abrir.
        Ui.After(10, () => Task.Run(() => { foreach (var d in new[] { Home, Scripts() }) if (d != null) try { foreach (var f in Directory.GetFiles(d, "*.antigo")) File.Delete(f); } catch { } }));
    }
    void Sync() { if (Wanted && timer == null) { timer = Ui.Every(6 * 3600, () => Check()); Ui.After(20, () => Check()); } else if (!Wanted) { timer?.Stop(); timer = null; } if (App.Settings.AutoUpdate && State == Kind.available) WhenQuiet(); }
    public void Check(bool byHand = false) {
        if (State == Kind.checking || State == Kind.installing || !byHand && !Wanted) return; State = Kind.checking; Raise();
        Ui.Run(async () => {
            try {
                var o = Json.Parse(await Web.Get(Api)); var tag = (Json.Text(o, "tag_name") ?? "").TrimStart('v');
                if (Version.TryParse(tag, out var v) && v > Version.Parse(Current)) {
                    State = Kind.available; Latest = tag; url = sha = null;
                    foreach (var a in Json.List(o, "assets")) if (Json.Text(a, "name") == "Win-Orbe.zip") { url = Json.Text(a, "browser_download_url"); var d = Json.Text(a, "digest") ?? ""; sha = d.StartsWith("sha256:") ? d.Substring(7) : null; }
                    if (!byHand && App.Settings.AutoUpdate) WhenQuiet();
                    else if (!byHand && App.Settings.Raw("updateTold", "") != tag) { App.Settings.SetRaw("updateTold", tag); App.Activities.Post(new Activity { Symbol = "arrow.down.circle.fill", Tint = C.Blue, Title = $"Win Orbe {tag} saiu", Subtitle = "Atualiza e reabre sozinho", ActionTitle = "Atualizar", Action = Install, Duration = 9 }); }
                } else State = Kind.upToDate;
            } catch (System.Net.WebException e) when ((e.Response as System.Net.HttpWebResponse)?.StatusCode == System.Net.HttpStatusCode.NotFound) { State = Kind.none; } catch { State = Kind.failed; } Raise();
        });
    }
    /// No automático, espera você não estar usando o Orbe nem em chamada.
    void WhenQuiet() {
        if (waiting) return; waiting = true; void look() {
            if (!App.Settings.AutoUpdate || State != Kind.available) { waiting = false; return; }
            if (App.Manager.IsOpen || App.Timer.Active || App.Audio.DiscordMic || App.Calendar.Soon != null || App.Current.Windows.OfType<SettingsWindow>().Any()) { Ui.After(60, look); return; } waiting = false; Install();
        } Ui.After(5, look);
    }
    static string Home => Path.GetDirectoryName(Paths.Exe);
    static string Scripts() => new[] { Path.Combine(Home, "scripts"), Path.GetFullPath(Path.Combine(Home, "..", "scripts")) }.FirstOrDefault(d => File.Exists(Path.Combine(d, "instalar.ps1")));
    /// Baixa, confere, troca os arquivos e reabre. Se algo falhar, tudo volta como estava.
    public void Install() {
        if (State != Kind.available) return; State = Kind.installing; Raise(); string want = Latest, link = url, sum = sha;
        Ui.Run(async () => {
            try {
                if (link == null || sum == null || !link.StartsWith("https://github.com/" + Repo + "/")) throw new Exception("lançamento sem o arquivo esperado");
                var zip = await Web.Bytes(link, 60_000_000, 300); await Task.Run(() => Swap(zip, sum, want)); App.Settings.SetRaw("updatedFrom", Current); App.Restart();
            } catch (Exception e) { Log.Error("atualizar", e); State = Kind.broken; Raise(); if (App.Settings.Raw("updateBroken", "") != want) { App.Settings.SetRaw("updateBroken", want); App.Activities.Post(new Activity { Symbol = "arrow.down.circle.fill", Tint = C.Orange, Title = $"Não consegui atualizar para a {want}", Subtitle = "Nada mudou no seu Orbe", ActionTitle = "Baixar", Action = () => Shell.Open(Page), Duration = 9 }); } }
        });
    }
    static void Swap(byte[] zip, string sum, string want) {
        using (var h = System.Security.Cryptography.SHA256.Create()) if (!string.Equals(BitConverter.ToString(h.ComputeHash(zip)).Replace("-", ""), sum, StringComparison.OrdinalIgnoreCase)) throw new Exception("o arquivo baixado não confere");
        var temp = Path.Combine(Home, "nova-versao"); if (Directory.Exists(temp)) Directory.Delete(temp, true); Directory.CreateDirectory(temp); var moves = new List<(string From, string To)>(); var scripts = Scripts();
        try {
            using (var z = new System.IO.Compression.ZipArchive(new System.IO.MemoryStream(zip))) foreach (var e in z.Entries) {
                var parts = e.FullName.Replace('\\', '/').Split('/'); if (parts.Length != 3 || e.Name.Length == 0 || e.Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) continue;
                var to = parts[1] == "app" && (e.Name == "WinOrbe.exe" || e.Name == "WinOrbe.exe.config") ? Home : parts[1] == "scripts" ? scripts : null; if (to == null) continue;
                var file = Path.Combine(temp, parts[1] + "-" + e.Name); using (var i = e.Open()) using (var f = File.Create(file)) i.CopyTo(f); moves.Add((file, Path.Combine(to, e.Name)));
            }
            var exe = moves.FirstOrDefault(m => Path.GetFileName(m.To) == "WinOrbe.exe").From; if (exe == null) throw new Exception("o zip não tem o programa");
            var name = global::System.Reflection.AssemblyName.GetAssemblyName(exe); if (name.Name != "WinOrbe" || name.Version.ToString(3) != want) throw new Exception("o programa do zip é de outra versão");
            // O Windows não deixa apagar um programa aberto, mas deixa trocar o nome dele.
            var done = new List<string>();
            try { foreach (var (from, to) in moves) { var old = to + ".antigo"; if (File.Exists(old)) File.Delete(old); if (File.Exists(to)) File.Move(to, old); done.Add(to); File.Move(from, to); } }
            catch { foreach (var to in done) try { if (File.Exists(to)) File.Delete(to); if (File.Exists(to + ".antigo")) File.Move(to + ".antigo", to); } catch { } throw; }
        } finally { try { Directory.Delete(temp, true); } catch { } }
    }
}

/// Atalhos de teclado que valem em qualquer programa.
sealed class HotkeyService : Observable {
    public sealed class Key2 { public uint Mod { get; set; } public int Vk { get; set; } }
    public static readonly (string Id, string Title, uint Mod, int Vk)[] Actions = {
        ("toggle", "Abrir a ilha", 3, 'N'), ("music", "Abrir na música", 3, 'M'), ("calendar", "Abrir no calendário", 3, 'C'), ("tray", "Abrir na bandeja", 3, 'B'), ("note", "Nova nota", 3, 'O'), ("timer", "Iniciar o temporizador", 3, 'T'), ("pin", "Fixar o painel", 3, 'P'), ("screenshot", "Tirar print da tela", 6, 'S') };
    Dictionary<string, Key2> keys; IntPtr window; public readonly HashSet<string> Failed = new HashSet<string>(); bool escape;
    public HotkeyService() { keys = Store.Load<Dictionary<string, Key2>>("teclas"); if (keys == null) Defaults(); }
    void Defaults() => keys = Actions.ToDictionary(a => a.Id, a => new Key2 { Mod = a.Mod, Vk = a.Vk });
    public void Start(IntPtr w) { window = w; Register(); }
    void Register() { Failed.Clear(); for (int i = 0; i < Actions.Length; i++) { Native.UnregisterHotKey(window, i + 1); if (keys.TryGetValue(Actions[i].Id, out var k) && k != null && k.Vk != 0 && !Native.RegisterHotKey(window, i + 1, k.Mod | 0x4000, (uint)k.Vk)) Failed.Add(Actions[i].Id); } Raise(); }
    public void Pause(bool on) { if (on) for (int i = 0; i < Actions.Length; i++) Native.UnregisterHotKey(window, i + 1); else Register(); }
    public Key2 Get(string id) => keys.TryGetValue(id, out var k) ? k : null;
    /// Uma combinação só pode ter um dono.
    public void Set(string id, Key2 k) { if (k != null) foreach (var o in keys.Keys.ToArray()) if (o != id && keys[o] != null && keys[o].Vk == k.Vk && keys[o].Mod == k.Mod) keys[o] = null; keys[id] = k; Store.Save(keys, "teclas"); Register(); }
    public void ResetDefaults() { Defaults(); Store.Save(keys, "teclas"); Register(); }
    public static string Text(Key2 k) => k == null || k.Vk == 0 ? "Nenhum" : string.Join("+", new[] { (k.Mod & 2) != 0 ? "Ctrl" : null, (k.Mod & 1) != 0 ? "Alt" : null, (k.Mod & 4) != 0 ? "Shift" : null, (k.Mod & 8) != 0 ? "Win" : null, KeyInterop.KeyFromVirtualKey(k.Vk).ToString() }.Where(x => x != null)).Replace("D0", "0");
    /// Esc fecha a ilha mesmo com outro programa na frente; só fica registrado com ela aberta.
    public void Escape(bool on) { if (on == escape || window == IntPtr.Zero) return; escape = on; if (on) Native.RegisterHotKey(window, 99, 0x4000, 27); else Native.UnregisterHotKey(window, 99); }
    public void Pressed(int id) {
        if (id == 99) { App.Manager.Close(true); return; } if (id < 1 || id > Actions.Length) return; var m = App.Manager;
        switch (Actions[id - 1].Id) {
            case "toggle": m.Toggle(); break; case "music": m.Open(WidgetKind.music, true); break; case "calendar": m.Open(WidgetKind.calendar, true); break; case "tray": m.Open(WidgetKind.fileTray, true); break;
            case "note": App.Notes.Create(); m.Open(WidgetKind.notes, true); Ui.After(0.45, App.Notes.Focus); break;
            case "timer": if (!App.Timer.Active) App.Timer.StartDefault(); m.Open(WidgetKind.timer); break; case "pin": m.TogglePin(); break; case "screenshot": App.Screenshot.Start(); break;
        }
    }
}
