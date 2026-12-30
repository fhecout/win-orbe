namespace WinOrbe;

enum UsageKind { fiveHours, week, month }
sealed class UsageWindow { public UsageKind Kind; public double Percent; public DateTime? Resets; public string Name => Kind == UsageKind.fiveHours ? "5 horas" : Kind == UsageKind.week ? "Semana" : "Mês"; public double Now => Resets.HasValue && Resets < DateTime.UtcNow ? 0 : Percent; }
sealed class UsageItem {
    public string Id, Agent, Label; public List<UsageWindow> Windows = new List<UsageWindow>(); public DateTime? At; public string Error; public bool Busy; public DateTime Tried;
    public UsageWindow Main => Windows.OrderBy(w => w.Kind).FirstOrDefault(); public bool Stale => At == null || (DateTime.UtcNow - At.Value).TotalMinutes > (Agent == "claude" ? 10 : 20);
    public string Title => Names.TryGetValue(Agent, out var n) ? Agent == "claude" && App.Usage.Visible.Count(x => x.Agent == "claude") > 1 ? "Claude · " + Label : n : Agent; public static readonly Dictionary<string, string> Names = new Dictionary<string, string> { ["claude"] = "Claude", ["codex"] = "Codex", ["antigravity"] = "Antigravity", ["grok"] = "Grok" };
    public static Color TintOf(double p) => p >= 95 ? C.Red : p >= 80 ? C.Yellow : Colors.White; public Color Tint(UsageWindow w) => Stale ? C.Rgb(0x8E8E93) : TintOf(w.Now);
    public string Age { get { if (Error != null) return Error; if (At == null) return "Lendo…"; int m = (int)(DateTime.UtcNow - At.Value).TotalMinutes; return m < 1 ? "Atualizado agora" : m < 60 ? $"Atualizado há {m} min" : $"Atualizado há {m / 60} h"; } }
    public static string Reset(DateTime? r) {
        if (r == null) return ""; var t = r.Value.ToLocalTime(); if (t < DateTime.Now) return "Renovado"; if (t.Date == DateTime.Today || (t - DateTime.Now).TotalHours < 12) return "Renova às " + t.ToString("HH:mm"); if ((t.Date - DateTime.Today).TotalDays < 7) { var d = t.ToString("dddd", App.Pt).Replace("-feira", ""); return "Renova " + (t.DayOfWeek == DayOfWeek.Saturday || t.DayOfWeek == DayOfWeek.Sunday ? "no " : "na ") + d; } return "Renova em " + t.ToString("dd/MM");
    }
}

/// Quanto do limite dos agentes de código já foi usado. Pergunta às próprias ferramentas instaladas; o Win Orbe não lê login nenhum.
sealed class UsageService : Observable {
    readonly Dictionary<string, UsageItem> items = new Dictionary<string, UsageItem>(); System.Windows.Threading.DispatcherTimer timer; string sel = "";
    public List<UsageItem> Visible { get; private set; } = new List<UsageItem>(); public static double ItemWidth => Sp.UsageRing + (App.Settings.UsagePercent ? Sp.UsagePercent : 0); public double SideWidth => Visible.Count == 0 ? 0 : (Visible.Count + 1) / 2 * ItemWidth;
    public string Key => string.Join(",", Visible.Select(i => i.Id + i.Main?.Now + i.Stale + i.Error));
    /// Cada pasta .claude* com projetos é uma conta.
    public static List<(string dir, string label)> Accounts() {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); try { return Directory.GetDirectories(home, ".claude*").Where(d => Directory.Exists(Path.Combine(d, "projects"))).OrderBy(d => d.Length).Select(d => (Path.GetFileName(d), Path.GetFileName(d) == ".claude" ? "padrão" : Path.GetFileName(d).Substring(7).TrimStart('-', '_', '.'))).ToList(); } catch { return new List<(string, string)>(); }
    }
    public static string Command(string agent) => agent == "antigravity" ? "agy" : agent;
    public void Start() { App.Settings.Changed += Sync; Sync(); }
    void Sync() {
        var s = App.Settings; var k = string.Join(",", s.UsageAccounts) + "|" + string.Join(",", s.UsageAgents); if (k == sel) return; sel = k; var now = new List<UsageItem>();
        foreach (var (d, l) in Accounts().Where(a => s.UsageAccounts.Contains(a.dir))) now.Add(Item("claude:" + d, "claude", l)); foreach (var a in new[] { "codex", "antigravity", "grok" }.Where(s.UsageAgents.Contains)) now.Add(Item(a, a, null));
        Visible = now; timer?.Stop(); timer = null; if (now.Count > 0) { timer = Ui.Every(60, () => Refresh(300, 900)); Refresh(0, 0); } Raise();
    }
    UsageItem Item(string id, string agent, string label) => items.TryGetValue(id, out var i) ? i : items[id] = new UsageItem { Id = id, Agent = agent, Label = label };
    /// Ao abrir o painel, atualiza o que já está um pouco velho.
    public void Opened() => Refresh(60, 120);
    void Refresh(double claude, double others) { foreach (var i in Visible) if (!i.Busy && (DateTime.UtcNow - i.Tried).TotalSeconds >= (i.Agent == "claude" ? claude : others)) { i.Busy = true; i.Tried = DateTime.UtcNow; var x = i; Ui.Run(async () => { try { var w = await Task.Run(() => Ask(x)); if (w.Count == 0) throw new Exception("sem limites"); x.Windows = w; x.At = DateTime.UtcNow; x.Error = null; } catch (Missing) { x.Error = UsageItem.Names[x.Agent] + " não encontrado"; } catch (Exception e) { Log.Write("uso " + x.Agent + ": " + e.Message); x.Error = "Sem resposta. Confira se a conta está conectada."; } x.Busy = false; Raise(); }); } }
    sealed class Missing : Exception { }
    static DateTime? Unix(double? s) => s.HasValue ? DateTimeOffset.FromUnixTimeSeconds((long)s.Value).UtcDateTime : (DateTime?)null; static DateTime? Iso(object o, params object[] p) { var v = Json.Get(o, p); if (v is string s && DateTimeOffset.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var d)) return d.UtcDateTime; return Unix(Json.Num(o, p)); }
    static UsageKind Of(string s) => s != null && s.IndexOf("month", StringComparison.OrdinalIgnoreCase) >= 0 ? UsageKind.month : s != null && s.IndexOf("week", StringComparison.OrdinalIgnoreCase) >= 0 ? UsageKind.week : UsageKind.fiveHours;
    static async Task<List<UsageWindow>> Ask(UsageItem i) {
        var exe = Tool.Find(Command(i.Agent)) ?? throw new Missing(); var r = new List<UsageWindow>(); void add(UsageKind k, double? p, DateTime? t) { if (p.HasValue) r.Add(new UsageWindow { Kind = k, Percent = Math.Max(0, Math.Min(100, p.Value)), Resets = t }); }
        if (i.Agent == "claude") {
            var dir = i.Id.Substring(7); var env = dir == ".claude" ? null : new Dictionary<string, string> { ["CLAUDE_CONFIG_DIR"] = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), dir) }; object hit = null;
            await Tool.Run(exe, new[] { "-p", "--input-format", "stream-json", "--output-format", "stream-json", "--verbose", "--strict-mcp-config", "--no-session-persistence", "--settings", "{\"disableAllHooks\":true}" },
                "{\"type\":\"control_request\",\"request_id\":\"init\",\"request\":{\"subtype\":\"initialize\"}}\n{\"type\":\"control_request\",\"request_id\":\"usage\",\"request\":{\"subtype\":\"get_usage\",\"skip_behaviors\":true}}\n", 40, l => { if (!l.Contains("\"usage\"")) return false; var o = Json.Parse(l); if (Json.Text(o, "response", "request_id") != "usage") return false; hit = Json.Get(o, "response", "response", "rate_limits"); return true; }, env);
            add(UsageKind.fiveHours, Json.Num(hit, "five_hour", "utilization"), Iso(hit, "five_hour", "resets_at")); add(UsageKind.week, Json.Num(hit, "seven_day", "utilization"), Iso(hit, "seven_day", "resets_at"));
        } else if (i.Agent == "codex") {
            object hit = null; await Tool.Run(exe, new[] { "app-server", "--disable", "plugins" }, "{\"id\":1,\"method\":\"initialize\",\"params\":{\"clientInfo\":{\"name\":\"win-orbe\",\"version\":\"" + UpdateService.Current + "\"}}}\n{\"method\":\"initialized\"}\n{\"id\":2,\"method\":\"account/rateLimits/read\"}\n", 30, l => { var o = Json.Parse(l); if (Json.Num(o, "id") != 2) return false; hit = Json.Get(o, "result", "rateLimits"); return true; });
            foreach (var k in new[] { "primary", "secondary" }) { double m = Json.Num(hit, k, "windowDurationMins") ?? 0; add(m >= 28 * 1440 ? UsageKind.month : m >= 10000 ? UsageKind.week : UsageKind.fiveHours, Json.Num(hit, k, "usedPercent"), Unix(Json.Num(hit, k, "resetsAt"))); }
        } else {
            var (_, text) = await Tool.Run(exe, new[] { "usage", "--json" }, null, 30); int a = text.IndexOf('{'), b = text.LastIndexOf('}'); var o = a >= 0 && b > a ? Json.Parse(text.Substring(a, b - a + 1)) : null;
            if (i.Agent == "grok") add(Of(Json.Text(o, "period")), Json.Num(o, "usedPercent"), Iso(o, "resetsAt"));
            else { var best = new Dictionary<UsageKind, UsageWindow>(); foreach (var g in Json.List(o, "command", "data", "groups")) foreach (var k in Json.List(g, "buckets")) { var rem = Json.Num(k, "remaining_fraction"); if (rem == null) continue; var w = new UsageWindow { Kind = Of(Json.Text(k, "window")), Percent = Math.Max(0, Math.Min(100, (1 - rem.Value) * 100)), Resets = Iso(k, "reset_time") }; if (!best.TryGetValue(w.Kind, out var c) || w.Percent > c.Percent) best[w.Kind] = w; } r.AddRange(best.Values); }
        }
        return r;
    }
}
