namespace WinOrbe;

/// Moldura dos cartões de aplicativo: ícone, nome, estado e brilho.
abstract class AppCard : View {
    protected static readonly Dictionary<string, string[]> Names = new Dictionary<string, string[]> { ["Claude"] = new[] { "Claude" }, ["ChatGPT"] = new[] { "ChatGPT", "Codex" }, ["WhatsApp"] = new[] { "WhatsApp", "WhatsApp Beta" }, ["Discord"] = new[] { "Discord" } }; readonly string name; readonly Color color;
    protected AppCard(string name, Color color) { this.name = name; this.color = color; Background = Brushes.Transparent; Apps.Ready += () => { if (Live) Refresh(); }; } protected InstalledApp Installed => Apps.Find(Names[name]);
    protected void Card(bool active, UIElement status, UIElement content) {
        var i = Apps.IconOf(Installed); string logo = name == "Claude" ? "claude" : name == "ChatGPT" ? "codex" : null; var icon = i != null ? U.Pic(i, 20) : logo != null ? Ico.Logo(logo, 18).Sized(20, 20) : (FrameworkElement)new Ico(name.ToLowerInvariant(), 15, color).Sized(20, 20);
        Fill(Blocks.Glow(color, active ? 0.34 : 0.16), U.V(6, U.H(6, icon, U.Title(name, 0.95).Grow(), status).Sized(-1, 20), content).Top());
    }
    protected static IconButton Arrow(string help, Action a) => new IconButton("arrow.up.forward", 9, a, help, 18, C.Text2);
    protected static TextBlock Missing() => U.Caption("Não instalado neste PC", C.Text3, 0.95); protected static TextBlock Hint(string s) => U.Micro(s, C.Text3, 1.05);
}

sealed class ClaudeCard : AppCard {
    readonly AgentService a = App.Agents; public ClaudeCard(WidgetSize s) : base("Claude", C.Claude) { Watch(a); this.OnTap(() => { var x = Session; if (x != null && x.Status != AgentStatus.done) a.Open(x); else Open(); }); }
    AgentSession Session { get { var m = a.Sessions.Where(s => s.Source.IndexOf("claude", StringComparison.OrdinalIgnoreCase) >= 0).ToList(); return m.Find(s => s.Status == AgentStatus.waiting) ?? m.Find(s => s.Active) ?? m.FirstOrDefault(); } }
    void Open() { if (Installed != null) Apps.Open(Installed); else Shell.Open("https://claude.ai"); }
    protected override void Refresh() {
        var s = Session; bool on = s?.Active ?? false; string where = string.IsNullOrEmpty(s?.Project) ? "" : " em " + s.Project; UIElement st = s == null ? null : on && s.Status != AgentStatus.waiting ? new PulseDot(C.Claude) : new Ico(s.Status.Symbol(), 10, s.Status.Tint());
        string h = s == null ? "Sem atividade agora" : (s.Status switch { AgentStatus.waiting => "Esperando você", AgentStatus.done => "Terminou", AgentStatus.error => "Erro", _ => "Trabalhando" }) + where, d = s == null ? "Clique para abrir" : s.Status == AgentStatus.done ? "Clique para abrir o Claude" : s.Title;
        var t = U.Caption(h, on ? Colors.White : C.Text2); t.FontWeight = FontWeights.Medium; Card(on, st, U.V(1, t, Hint(d)));
        ContextMenu = U.Menu(U.Item("Abrir Claude", Open), U.Item("Nova conversa", () => Shell.Open(Installed != null ? "claude://claude.ai/new" : "https://claude.ai/new")), s?.Path != null ? U.Item("Abrir a pasta do projeto", () => { if (Directory.Exists(s.Path)) Shell.Open("explorer.exe", "\"" + s.Path.TrimEnd('\\') + "\""); }) : null, "-", U.Item("Como funciona a integração", () => App.ShowSettings("privacy")));
    }
}

sealed class ChatCard : AppCard {
    readonly TextBox box = new TextBox(); string pending, note, key; public ChatCard(WidgetSize s) : base("ChatGPT", Colors.White) { Watch(App.Chat, App.Settings); box.KeyDown += (a, e) => { if (e.Key == Key.Enter) { e.Handled = true; Send(); } }; }
    void Open() { if (Installed != null) Apps.Open(Installed); else Shell.Open("https://chatgpt.com"); }
    protected override void Refresh() {
        var k = pending + "|" + note + ChatService.Available + Apps.All.Count + App.Settings.Accent; if (k == key) return; key = k; UIElement body; if (box.Parent is Grid g) g.Children.Remove(box);
        if (pending != null) body = U.H(5, new Pill("Aqui", () => { App.Settings.ChatMode = "inline"; var q = pending; pending = null; App.Chat.Ask(q); Refresh(); }, C.White(0.24), "sparkles").Tip("Responder dentro do Win Orbe, pelo Codex com a sua conta do ChatGPT"), new Pill("No app", () => { App.Settings.ChatMode = "app"; var q = pending; pending = null; HandOff(q); }).Tip("Copiar a pergunta e abrir o ChatGPT")).Sized(-1, 26);
        else { var go = new IconButton("arrow.up.circle.fill", 15, Send, "Perguntar", 20); var c = U.Card(U.H(4, U.Field(box, note ?? "Pergunte alguma coisa").Grow(), go), 13, C.White(0.08).B(), 0).Sized(-1, 26); c.Padding = new Thickness(9, 0, 4, 0); void v() => go.Visibility = box.Text.Length > 0 ? Visibility.Visible : Visibility.Hidden; box.TextChanged += (s, e) => v(); v(); box.GotKeyboardFocus += (s, e) => c.Background = C.White(0.14).B(); box.LostKeyboardFocus += (s, e) => c.Background = C.White(0.08).B(); body = c; }
        Card(false, Arrow("Abrir o ChatGPT", Open), body);
    }
    void Send() { var t = box.Text.Trim(); if (t.Length == 0) { Open(); return; } box.Text = ""; if (!ChatService.Available || App.Settings.ChatMode == "app") HandOff(t); else if (App.Settings.ChatMode == "inline") App.Chat.Ask(t); else { pending = t; Refresh(); } }
    void HandOff(string t) { Copy.Text(t); note = "Copiado. Cole com Ctrl+V"; Refresh(); Open(); Ui.After(4, () => { note = null; Refresh(); }); }
}

/// Resposta do ChatGPT por cima da página.
sealed class ChatSheet : View {
    readonly ChatService c = App.Chat; readonly TextBox next = new TextBox(); public ChatSheet() { Watch(c); next.KeyDown += (s, e) => { if (e.Key == Key.Enter && next.Text.Trim().Length > 0) { var t = next.Text; next.Text = ""; c.Ask(t); } }; }
    protected override void Refresh() {
        if (next.Parent is Grid g) g.Children.Remove(next); var i = Apps.IconOf(Apps.Find("ChatGPT", "Codex")); Pill copy = null; copy = c.State == ChatService.Phase.answer ? new Pill("Copiar", () => { Copy.Text(c.Answer); copy.Text = "Copiado"; Ui.After(1.2, () => copy.Text = "Copiar"); }) : null;
        var head = U.H(7, i != null ? U.Pic(i, 18) : Ico.Logo("codex", 16), U.Title(c.Question).Grow(), copy, new IconButton("xmark", 10, c.Close, "Fechar a resposta", 22)); FrameworkElement body;
        if (c.State == ChatService.Phase.thinking) body = U.H(10, new StyledOrbe(22) { Mood = OrbeMood.busy }.Sized(28, 24), new Dots(4, C.White(0.95), 0.4), U.Caption("Pensando")).Left().Top();
        else body = new TextBox { Text = c.Answer, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = (c.State == ChatService.Phase.failed ? C.Orange : C.Text).B(), FontSize = 12.5, FontFamily = F.Family, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, SelectionBrush = App.Settings.AccentFill.B(), Padding = new Thickness(0) };
        var field = c.State == ChatService.Phase.thinking ? null : U.Card(U.Field(next, "Outra pergunta"), 13, C.White(0.08).B(), 10).Sized(-1, 26); var b = U.Card(U.V(8, head, body.Grow(), field), 18, C.Widget.B(), 12, 12); b.BorderBrush = C.White(0.1).B(); b.BorderThickness = new Thickness(0.75); Fill(b);
    }
}

sealed class Contact { public string Name { get; set; } public string Phone { get; set; } }
sealed class WhatsAppCard : AppCard {
    static List<Contact> all = Store.Load<List<Contact>>("whatsapp") ?? new List<Contact>(); static readonly Observable changed = new Observable(); readonly WidgetSize size;
    public WhatsAppCard(WidgetSize s) : base("WhatsApp", C.WhatsApp) { size = s; Watch(changed); }
    static void Save() { Store.Save(all, "whatsapp"); changed.Raise(); } public static void Forget() { all = new List<Contact>(); changed.Raise(); }
    static string Initials(string n) => string.Concat(n.Split(' ').Where(x => x.Length > 0).Take(2).Select(x => x[0])).ToUpper();
    protected override void Refresh() {
        var row = U.H(5); foreach (var c in all.Take(size == WidgetSize.small ? 3 : 6)) { var x = c; var t = U.Text(Initials(c.Name), 9.5, Colors.White, FontWeights.Bold).Middle(); row.Children.Add(new Press(t, () => Shell.Open("whatsapp://send?phone=" + x.Phone), 0.85) { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = C.Down(C.WhatsApp.Fade(0.75), C.WhatsApp.Fade(0.35)), ContextMenu = U.Menu(U.Item("Remover dos favoritos", () => { all.Remove(x); Save(); })) }.Tip("Conversar com " + c.Name)); }
        row.Children.Add(new Press(U.Z(new System.Windows.Shapes.Ellipse { Stroke = C.White(0.22).B(), StrokeDashArray = new DoubleCollection { 3, 2.5 }, StrokeThickness = 1, Width = 26, Height = 26 }, new Ico("plus", 10, C.Text2)), Add, 0.85).Tip("Adicionar conversa favorita")); if (all.Count == 0) row.Children.Add(Hint("Conversas favoritas"));
        Card(false, Arrow("Abrir o WhatsApp", () => { if (Installed != null) Apps.Open(Installed); else Shell.Open("https://web.whatsapp.com"); }), row);
    }
    static void Add() => Dialogs.Ask("Conversa favorita", "O número fica guardado só neste PC. Use o código do país, por exemplo 55 11 99999 8888.", new[] { "Nome", "Telefone com código do país" }, v => { var d = new string(v[1].Where(char.IsDigit).ToArray()); if (d.Length >= 8 && v[0].Length > 0) { all.Add(new Contact { Name = v[0], Phone = d }); Save(); } }, "Adicionar");
}

sealed class DiscordCard : AppCard {
    readonly AudioWatch a = App.Audio; public DiscordCard(WidgetSize s) : base("Discord", C.Discord) { Watch(a); }
    protected override void Refresh() {
        UIElement body = Installed == null && !a.DiscordRunning ? Missing() : !a.DiscordRunning ? Hint("Fechado. Clique na seta para abrir.") : U.H(5, new ControlButton(a.DiscordMuted == true ? "mic.slash.fill" : "mic.fill", () => a.Send(true), a.DiscordMuted == true ? "Ligar o microfone" : "Mutar o microfone", a.DiscordMuted == true ? C.Red : (Color?)null), new ControlButton(a.DiscordDeaf == true ? "headphones.slash" : "headphones", () => a.Send(false), a.DiscordDeaf == true ? "Ligar o áudio" : "Desligar o áudio", a.DiscordDeaf == true ? C.Red : (Color?)null), U.Micro(a.LastAction ?? (a.DiscordMuted == true ? "Mutado" : a.DiscordMic ? "Mic em uso" : "Sem chamada"), a.DiscordMuted == true ? C.Red : a.DiscordMic ? C.Green : C.Text3, 1.05));
        Card(a.DiscordMic, U.H(4, a.DiscordMic ? new PulseDot(C.Green) : null, Arrow("Abrir o Discord", a.OpenDiscord)), body);
    }
}
