using System.Net;
using System.Net.Sockets;
using System.Text;

namespace WinOrbe;

enum AgentStatus { running, waiting, processing, done, error }
static class AgentStates {
    public static string Title(this AgentStatus s) => s switch { AgentStatus.running => "Trabalhando", AgentStatus.waiting => "Aguardando você", AgentStatus.processing => "Processando", AgentStatus.done => "Concluído", _ => "Erro" };
    public static Color Tint(this AgentStatus s) => s switch { AgentStatus.waiting => C.Orange, AgentStatus.done => C.Green, AgentStatus.error => C.Red, _ => C.Blue };
    public static string Symbol(this AgentStatus s) => s switch { AgentStatus.waiting => "hand.raised.fill", AgentStatus.done => "checkmark.circle.fill", AgentStatus.error => "exclamationmark.triangle.fill", _ => "sparkles" };
    public static AgentStatus Parse(string s) => (s ?? "").ToLowerInvariant() switch { "waiting" or "needs_input" or "awaiting" or "confirm" or "permission" => AgentStatus.waiting, "processing" or "thinking" => AgentStatus.processing, "done" or "completed" or "finished" or "success" or "stopped" => AgentStatus.done, "error" or "failed" or "failure" => AgentStatus.error, _ => AgentStatus.running };
}
sealed class AgentSession {
    public string Id, Source, Title = "", Project, Path; public AgentStatus Status; public double? Progress; public DateTime Started = DateTime.UtcNow, Updated = DateTime.UtcNow;
    public bool Active => Status == AgentStatus.running || Status == AgentStatus.processing || Status == AgentStatus.waiting; public string Header => string.IsNullOrEmpty(Project) ? Source : Source + " · " + Project;
    bool Has(string s) => Source.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0;
    public string LogoName => Has("claude") ? "claude" : Has("codex") ? "codex" : Has("antigravity") ? "antigravity" : Has("grok") ? "grok" : null; public Color Accent => LogoName == "claude" ? C.Claude : Status.Tint();
    public ImageSource Icon => LogoName != null ? null : Has("chatgpt") ? Apps.IconOf(Apps.Find("ChatGPT")) : Has("cursor") ? Apps.IconOf(Apps.Find("Cursor")) : null;
    public FrameworkElement Mark(double side) => LogoName != null ? Ico.Logo(LogoName, side) : new Ico(Status.Symbol(), side * 0.8, Status.Tint());
}

/// Recebe avisos de agentes e comandos em 127.0.0.1. Ninguém de fora do PC alcança.
sealed class AgentService : Observable {
    TcpListener server; public bool Listening => server != null; public int Port => App.Settings.AgentsPort; public List<AgentSession> Sessions { get; private set; } = new List<AgentSession>();
    public AgentSession Primary => Sessions.Find(s => s.Status == AgentStatus.waiting) ?? Sessions.Find(s => s.Active); System.Windows.Threading.DispatcherTimer sweep;
    public void Start() {
        Stop(); if (!App.Settings.AgentsEnabled) { Raise(); return; }
        try { var l = new TcpListener(IPAddress.Loopback, Port) { ExclusiveAddressUse = true }; l.Start(); server = l; Accept(l); } catch (Exception e) { Log.Write("agentes: " + e.Message); server = null; }
        sweep = Ui.Every(300, () => { int n = Sessions.RemoveAll(s => s.Active && (DateTime.UtcNow - s.Updated).TotalMinutes > 30); if (n > 0) Update(); }); Raise();
    }
    public void Stop() { sweep?.Stop(); try { server?.Stop(); } catch { } server = null; }
    async void Accept(TcpListener l) { while (true) { TcpClient c; try { c = await l.AcceptTcpClientAsync(); } catch { return; } _ = Task.Run(() => Serve(c)); } }
    async Task Serve(TcpClient c) {
        using (c) using (var limit = new System.Threading.CancellationTokenSource(4000)) using (limit.Token.Register(c.Close)) try {
            var s = c.GetStream(); var buf = new List<byte>(); var b = new byte[4096]; int head = -1, len = 0; string text = "";
            while (true) {
                if (head < 0) { text = Encoding.UTF8.GetString(buf.ToArray()); head = text.IndexOf("\r\n\r\n", StringComparison.Ordinal); if (head >= 0) { head = Encoding.UTF8.GetByteCount(text.Substring(0, head)) + 4; var m = System.Text.RegularExpressions.Regex.Match(text, @"(?im)^content-length:\s*(\d{1,9})"); len = m.Success ? int.Parse(m.Groups[1].Value) : 0; } }
                if (head >= 0 && buf.Count >= head + len || buf.Count > 65536 || len > 65536) break; int n = await s.ReadAsync(b, 0, b.Length); if (n <= 0) break; buf.AddRange(b.Take(n));
            }
            // Página da internet não pode mandar avisos: navegador sempre envia Origin e um Host que não é o nosso.
            var first = text.Split('\r')[0]; bool web = System.Text.RegularExpressions.Regex.IsMatch(text, @"(?im)^(origin|sec-fetch-site):"); bool host = System.Text.RegularExpressions.Regex.IsMatch(text, @"(?im)^host:\s*(127\.0\.0\.1|localhost)(:\d+)?\s*$"); string reply = "{\"ok\":true}"; int code = 200;
            if (head < 0 || buf.Count > 65536 || len > 65536) code = 413; else if (web || !host) code = 403; else if (first.StartsWith("GET /health")) reply = "{\"ok\":true,\"app\":\"Win Orbe\"}";
            else if (first.StartsWith("POST /event")) { var o = Json.Parse(Encoding.UTF8.GetString(buf.Skip(head).Take(len).ToArray())) as Dictionary<string, object>; if (o == null) code = 400; else Ui.Post(() => Receive(o)); } else code = 404;
            if (code != 200) reply = "{\"ok\":false}"; var r = Encoding.UTF8.GetBytes($"HTTP/1.1 {code} {(code == 200 ? "OK" : "Erro")}\r\nContent-Type: application/json\r\nContent-Length: {reply.Length}\r\nConnection: close\r\n\r\n{reply}"); await s.WriteAsync(r, 0, r.Length);
        } catch { }
    }
    static string Cut(object o, string k, int n) { var s = (Json.Text(o, k) ?? "").Replace("\n", " ").Replace("\r", " ").Trim(); return s.Length > n ? s.Substring(0, n) : s; }
    void Receive(Dictionary<string, object> o) {
        if (!App.Settings.AgentsEnabled) return; var src = Cut(o, "source", 40); if (src.Length == 0) src = "Agente"; var project = Cut(o, "project", 60); var id = Cut(o, "session", 120); if (id.Length == 0) id = src + "|" + project; var raw = Cut(o, "status", 40).ToLowerInvariant();
        if (raw == "ended" || raw == "closed" || raw == "remove") { Sessions.RemoveAll(s => s.Id == id); Update(); return; }
        var old = Sessions.Find(s => s.Id == id); var title = Cut(o, "title", 120); if (title.Length == 0) title = Cut(o, "message", 120); var path = Cut(o, "path", 500); double? p = Json.Num(o, "progress");
        var a = new AgentSession { Id = id, Source = src, Project = project, Title = title, Status = AgentStates.Parse(raw), Progress = p.HasValue ? Math.Max(0, Math.Min(1, p.Value)) : (double?)null, Path = path.Length > 0 ? path : old?.Path, Started = old?.Started ?? DateTime.UtcNow };
        Sessions = Sessions.Where(s => s.Id != id).Prepend(a).Take(8).ToList(); Update(); if (old != null && old.Status == a.Status && !(a.Status == AgentStatus.waiting && old.Title != a.Title)) return;
        if (a.Status == AgentStatus.done) { SoundFx.Play(SoundFx.Kind.done); App.Orbe.Cheer(); } if (a.Status == AgentStatus.done || a.Status == AgentStatus.error || a.Status == AgentStatus.waiting)
            App.Activities.Post(new Activity { Symbol = a.Status.Symbol(), Tint = a.Status.Tint(), Title = a.Header, Subtitle = a.Title.Length == 0 ? a.Status.Title() : a.Title, Icon = a.Icon, Art = a.LogoName != null ? () => U.Card(a.Mark(20), 10, C.White(0.08).B()).Sized(34, 34) : (Func<FrameworkElement>)null, ActionTitle = "Abrir", Action = () => Open(a), Duration = a.Status == AgentStatus.waiting ? 8 : 6 });
    }
    public void Test() { Start(); Receive(new Dictionary<string, object> { ["source"] = "Claude Code", ["status"] = "done", ["title"] = "Tudo funcionando.", ["project"] = "Win Orbe" }); }
    string shown;
    void Update() {
        var p = Primary; var k = p == null ? null : p.Id + p.Status + p.Progress + Sessions.Count(s => s.Active); if (k != shown) { shown = k; App.Activities.RemoveLive("agents"); }
        if (p != null) App.Activities.SetLive(new Live { Id = "agents", Priority = 20, Kind = WidgetKind.agents,
            Leading = () => { int n = Sessions.Count(s => s.Active); return U.H(3, p.Icon != null ? U.Pic(p.Icon, 16) : (UIElement)p.Mark(15), n > 1 ? U.Digits(n.ToString(), 10) : null).Left(); },
            Trailing = () => (p.Status == AgentStatus.waiting ? new Ico("hand.raised.fill", 11, C.Orange) : p.Progress.HasValue ? new Ring(14, 2.2, p.Accent, p.Progress.Value) : (FrameworkElement)new Dots(4, p.Accent)).Right().Pad(0, 0, 2, 0) }); Raise();
    }
    public void ClearFinished() { Sessions = Sessions.Where(s => s.Active).ToList(); Update(); } public void Dismiss(AgentSession s) { Sessions = Sessions.Where(x => x != s).ToList(); Update(); }
    /// Traz para a frente o editor ou terminal de onde o agente fala. Só abre pasta, nunca executa um arquivo recebido.
    public void Open(AgentSession s) {
        foreach (var e in s.Source.IndexOf("cursor", StringComparison.OrdinalIgnoreCase) >= 0 ? new[] { "Cursor" } : s.Source.IndexOf("chatgpt", StringComparison.OrdinalIgnoreCase) >= 0 ? new[] { "ChatGPT" } : new[] { "WindowsTerminal", "Code", "Cursor", "claude", "cmd", "powershell", "pwsh" }) { var w = Apps.WindowOf(e); if (w == IntPtr.Zero) continue; if (Native.IsIconic(w)) Native.ShowWindow(w, 9); Native.SetForegroundWindow(w); App.Manager.Close(); return; }
        if (s.Path != null && Directory.Exists(s.Path)) Shell.Open("explorer.exe", "\"" + s.Path.TrimEnd('\\') + "\"");
    }
}

/// Uma ferramenta de linha de comando instalada pelo usuário.
static class Tool {
    static readonly Dictionary<string, string> found = new Dictionary<string, string>();
    public static string Find(string name, bool again = false) {
        lock (found) if (!again && found.TryGetValue(name, out var f) && File.Exists(f)) return f; var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var dirs = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';').Concat(new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm"), Path.Combine(home, @".local\bin"), Path.Combine(home, @".bun\bin"), Path.Combine(home, @".volta\bin"), Path.Combine(home, @"scoop\shims"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps") });
        foreach (var d in dirs) foreach (var x in new[] { ".exe", ".cmd" }) try { var p = Path.Combine(d.Trim().Trim('"'), name + x); if (Path.IsPathRooted(p) && File.Exists(p)) { lock (found) found[name] = p; return p; } } catch { } return null;
    }
    static string Quote(string a) => a.Length > 0 && a.IndexOfAny(" \t\"{}&|<>^".ToCharArray()) < 0 ? a : "\"" + System.Text.RegularExpressions.Regex.Replace(a, @"(\\*)(""|$)", m => m.Groups[1].Value + m.Groups[1].Value + (m.Groups[2].Value == "\"" ? "\\\"" : "")) + "\"";
    /// Roda sem janela. O texto do usuário vai pela entrada, nunca pela linha de comando. `until` encerra assim que a resposta chega.
    public static async Task<(int code, string output)> Run(string exe, string[] args, string input, double seconds, Func<string, bool> until = null, Dictionary<string, string> env = null, string dir = null) {
        var line = string.Join(" ", args.Select(Quote)); bool cmd = exe.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase);
        var i = new System.Diagnostics.ProcessStartInfo(cmd ? Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe" : exe, cmd ? $"/d /s /c \"\"{exe}\" {line}\"" : line) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = dir ?? Paths.Folder(Paths.In("vazio")) };
        if (env != null) foreach (var e in env) i.Environment[e.Key] = e.Value; var all = new StringBuilder(); var hit = new TaskCompletionSource<bool>();
        using (var p = new System.Diagnostics.Process { StartInfo = i, EnableRaisingEvents = true }) {
            var closed = new TaskCompletionSource<bool>(); p.OutputDataReceived += (s, e) => { if (e.Data == null) { closed.TrySetResult(true); return; } lock (all) if (all.Length < 4_000_000) all.AppendLine(e.Data); if (until != null && until(e.Data)) hit.TrySetResult(true); }; p.ErrorDataReceived += (s, e) => { };
            p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine(); if (input != null) { var b = new UTF8Encoding(false).GetBytes(input); try { await p.StandardInput.BaseStream.WriteAsync(b, 0, b.Length); await p.StandardInput.BaseStream.FlushAsync(); } catch { } } if (until == null) p.StandardInput.Close();
            var first = await Task.WhenAny(closed.Task, hit.Task, Task.Delay(TimeSpan.FromSeconds(seconds))); bool timeout = first != closed.Task && first != hit.Task; if (first != closed.Task) Kill(p); else p.WaitForExit(3000);
            lock (all) return (timeout ? -1 : hit.Task.IsCompleted ? 0 : p.HasExited ? p.ExitCode : 0, all.ToString());
        }
    }
    /// Encerra só o processo que o Win Orbe abriu e os filhos dele.
    static void Kill(System.Diagnostics.Process p) { try { if (!p.HasExited) using (var k = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "taskkill.exe"), "/PID " + p.Id + " /T /F") { UseShellExecute = false, CreateNoWindow = true })) k.WaitForExit(4000); } catch { } }
}

/// Pergunta ao ChatGPT pelo Codex instalado neste PC, com a conta que já está conectada nele.
sealed class ChatService : Observable {
    public enum Phase { idle, thinking, answer, failed } public Phase State { get; private set; } public string Question { get; private set; } = ""; public string Answer { get; private set; } = ""; public bool Expanded { get; private set; } int turn; string before = "";
    public static bool Available => Tool.Find("codex") != null;
    public void Ask(string q) {
        q = q.Trim(); if (q.Length == 0 || State == Phase.thinking) return; if (q.Length > 6000) q = q.Substring(0, 6000); var exe = Tool.Find("codex"); before = State == Phase.answer && Expanded ? "Pergunta anterior: " + Question + "\nSua resposta: " + Answer + "\n\n" : ""; Question = q; Answer = ""; State = Phase.thinking; Expanded = true; int me = ++turn; Raise(); if (exe == null) { Fail("Não consegui iniciar o Codex."); return; }
        Ui.Run(async () => {
            var dir = Paths.Folder(Paths.In("conversa")); var file = Path.Combine(dir, "resposta-" + Guid.NewGuid().ToString("N") + ".txt"); string err = null, text = null;
            var prompt = "Você está respondendo dentro de um painel pequeno no topo da tela do computador. Responda no idioma da pergunta, direto ao ponto, em no máximo seis frases curtas, sem títulos nem tabelas. Não leia nem mude arquivos e não rode comandos.\n\n" + before + "Pergunta: " + q;
            try { var r = await Tool.Run(exe, new[] { "exec", "--skip-git-repo-check", "--ephemeral", "--sandbox", "read-only", "--color", "never", "-C", dir, "-o", file, "-" }, prompt, 120, null, null, dir); if (File.Exists(file)) text = File.ReadAllText(file).Trim(); if (string.IsNullOrEmpty(text)) err = r.code == -1 ? "Demorou mais de dois minutos e eu parei de esperar." : "O Codex não respondeu. Abra o Codex uma vez e confira se a sua conta está conectada."; } catch (Exception e) { Log.Error("codex", e); err = "Não consegui iniciar o Codex."; } finally { try { File.Delete(file); } catch { } }
            if (me != turn) return; if (err != null) { Fail(err); return; } Answer = text.Length > 6000 ? text.Substring(0, 6000) : text; State = Phase.answer; Raise();
            if (!App.Manager.IsOpen) App.Activities.Post(new Activity { Symbol = "bubble.left.and.text.bubble.right", Tint = C.Green, Title = "ChatGPT respondeu", Subtitle = Answer.Split('\n')[0], ActionTitle = "Ler", Action = () => { Expanded = true; App.Manager.Open(true); Raise(); }, Duration = 8 });
        });
    }
    void Fail(string s) { Answer = s; State = Phase.failed; Raise(); }
    public void Close() { Expanded = false; if (State == Phase.thinking) turn++; State = Phase.idle; Raise(); }
}

/// Liga os avisos do Claude Code sem a pessoa abrir nenhum script.
static class ClaudeLink {
    public static void Set(bool on, Action<string> say) {
        var here = Path.GetDirectoryName(Paths.Exe); var f = new[] { Path.Combine(here, "scripts"), Path.Combine(here, "..", "scripts") }.Select(d => Path.GetFullPath(Path.Combine(d, "ligar-claude.ps1"))).FirstOrDefault(File.Exists); if (f == null) { say("Não achei a pasta scripts. Instale de novo pelo Instalar.cmd."); return; } say("Só um instante…");
        Task.Run(() => {
            string r; try { using (var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -Command \"[Console]::OutputEncoding=[Text.Encoding]::UTF8; & '{f.Replace("'", "''")}'{(on ? "" : " -Desligar")} 6>&1\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = System.Text.Encoding.UTF8 })) { r = p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit(15000); } if (r.Length == 0) r = "Não consegui ligar. Veja o registro de erros."; } catch (Exception e) { Log.Error("ligar o Claude Code", e); r = "Não consegui abrir o PowerShell."; }
            Ui.Post(() => say(r));
        });
    }
}
