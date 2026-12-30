namespace WinOrbe;

enum WidgetKind { music, calendar, fileTray, clipboard, mirror, shortcuts, system, timer, notes, agents, usage, claude, chatgpt, whatsapp, discord, prompter }
enum WidgetSize { compact, small, medium, large, wide, full }

static class Kinds {
    public static readonly WidgetKind[] All = (WidgetKind[])Enum.GetValues(typeof(WidgetKind));
    public static string Title(this WidgetKind k) => k switch {
        WidgetKind.music => "Música", WidgetKind.calendar => "Calendário", WidgetKind.fileTray => "Bandeja",
        WidgetKind.clipboard => "Área de transferência", WidgetKind.mirror => "Espelho", WidgetKind.shortcuts => "Atalhos",
        WidgetKind.system => "Sistema", WidgetKind.timer => "Temporizador", WidgetKind.notes => "Notas",
        WidgetKind.agents => "Agentes de IA", WidgetKind.usage => "Uso dos agentes", WidgetKind.claude => "Claude",
        WidgetKind.chatgpt => "ChatGPT", WidgetKind.whatsapp => "WhatsApp", WidgetKind.discord => "Discord", _ => "Pauta de reunião"
    };
    public static string Symbol(this WidgetKind k) => k switch {
        WidgetKind.music => "music.note", WidgetKind.calendar => "calendar", WidgetKind.fileTray => "tray.full",
        WidgetKind.clipboard => "doc.on.clipboard", WidgetKind.mirror => "web.camera", WidgetKind.shortcuts => "square.grid.2x2",
        WidgetKind.system => "gauge.with.dots.needle.33percent", WidgetKind.timer => "timer", WidgetKind.notes => "note.text",
        WidgetKind.agents => "sparkles", WidgetKind.usage => "gauge.with.dots.needle.67percent", WidgetKind.claude => "sparkle",
        WidgetKind.chatgpt => "bubble.left.and.text.bubble.right", WidgetKind.whatsapp => "phone.bubble",
        WidgetKind.discord => "headphones", _ => "text.bubble"
    };
    public static Color Tint(this WidgetKind k) => k switch {
        WidgetKind.music => C.Pink, WidgetKind.calendar => C.Red, WidgetKind.fileTray => C.Blue, WidgetKind.clipboard => C.Rgb(0x8E8E93),
        WidgetKind.mirror => C.Purple, WidgetKind.shortcuts => C.Rgb(0x5E5CE6), WidgetKind.system => C.Rgb(0x248A3D), WidgetKind.timer => C.Orange,
        WidgetKind.notes => C.Rgb(0xB8860B), WidgetKind.agents => C.Purple, WidgetKind.usage => C.Claude, WidgetKind.claude => C.Claude,
        WidgetKind.chatgpt => C.Rgb(0x10A37F), WidgetKind.whatsapp => C.Rgb(0x1FA855), WidgetKind.discord => C.Discord, _ => C.Rgb(0x636366)
    };
    public static string Summary(this WidgetKind k) => k switch {
        WidgetKind.music => "Capa e controles do que está tocando no PC.", WidgetKind.calendar => "Os próximos compromissos do dia.",
        WidgetKind.fileTray => "Arquivos que você arrastou até a ilha.", WidgetKind.clipboard => "O que você copiou, guardado só neste PC.",
        WidgetKind.mirror => "Sua câmera, para se ver antes de uma chamada.", WidgetKind.shortcuts => "Seus aplicativos a um clique.",
        WidgetKind.system => "Processador, memória, disco e rede.", WidgetKind.timer => "Pomodoro e contagem regressiva.",
        WidgetKind.notes => "Anotações rápidas.", WidgetKind.agents => "O que os agentes de código estão fazendo.",
        WidgetKind.usage => "Quanto do limite dos seus agentes de código você já usou.", WidgetKind.claude => "Atalho para o Claude.",
        WidgetKind.chatgpt => "Atalho e perguntas para o ChatGPT.", WidgetKind.whatsapp => "Atalho para o WhatsApp.",
        WidgetKind.discord => "Atalho para o Discord.", _ => "Pauta para ler durante a reunião."
    };
    public static WidgetSize[] Sizes(this WidgetKind k) {
        const WidgetSize c = WidgetSize.compact, s = WidgetSize.small, m = WidgetSize.medium, l = WidgetSize.large, w = WidgetSize.wide, f = WidgetSize.full;
        return k switch {
            WidgetKind.music => new[] { s, m, l, w, f }, WidgetKind.calendar => new[] { s, m, l },
            WidgetKind.fileTray or WidgetKind.clipboard or WidgetKind.shortcuts or WidgetKind.notes => new[] { m, l, w, f },
            WidgetKind.prompter => new[] { l, w, f }, WidgetKind.system => new[] { c, s, m, l },
            WidgetKind.timer => new[] { c, s, m }, WidgetKind.usage => new[] { s, l }, _ => new[] { s, m, l }
        };
    }
    public static WidgetSize DefaultSize(this WidgetKind k) => k switch {
        WidgetKind.music or WidgetKind.calendar or WidgetKind.clipboard or WidgetKind.notes or WidgetKind.usage => WidgetSize.large,
        WidgetKind.fileTray or WidgetKind.shortcuts or WidgetKind.prompter => WidgetSize.full,
        WidgetKind.mirror or WidgetKind.claude or WidgetKind.chatgpt or WidgetKind.whatsapp or WidgetKind.discord => WidgetSize.small,
        _ => WidgetSize.medium
    };
    public static int Columns(this WidgetSize s) => s switch { WidgetSize.compact => 2, WidgetSize.small => 3, WidgetSize.medium => 4, WidgetSize.large => 6, WidgetSize.wide => 8, _ => 12 };
    public static string Title(this WidgetSize s) => s switch { WidgetSize.compact => "Mini", WidgetSize.small => "Pequeno", WidgetSize.medium => "Médio", WidgetSize.large => "Grande", WidgetSize.wide => "Largo", _ => "Largura completa" };
}

sealed class WidgetInstance {
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public WidgetKind Kind { get; set; }
    public WidgetSize Size { get; set; }
    public WidgetInstance() { }
    public WidgetInstance(WidgetKind k, WidgetSize s) { Kind = k; Size = s; }
}

sealed class WidgetPage {
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; }
    public string Symbol { get; set; }
    public int Columns { get; set; } = 12;
    public List<WidgetInstance> Widgets { get; set; } = new List<WidgetInstance>();
    [System.Web.Script.Serialization.ScriptIgnore] public int Cols => Math.Min(26, Math.Max(8, Columns));
    public int Span(WidgetInstance w) => w.Size == WidgetSize.full ? Cols : Math.Min(w.Size.Columns(), Cols);
}

sealed class LayoutStore : Observable {
    public List<WidgetPage> Pages { get; private set; }
    public int CurrentIndex { get; private set; }
    public bool Forward { get; private set; } = true;

    public LayoutStore() {
        Pages = Store.Load<List<WidgetPage>>("paineis");
        if (Pages == null || Pages.Count == 0 || Pages.Any(p => p?.Widgets == null)) Pages = Defaults();
    }

    static WidgetPage Page(string name, string symbol, int cols, params (WidgetKind, WidgetSize)[] w) =>
        new WidgetPage { Name = name, Symbol = symbol, Columns = cols, Widgets = w.Select(x => new WidgetInstance(x.Item1, x.Item2)).ToList() };

    public static List<WidgetPage> Defaults() => new List<WidgetPage> {
        Page("Início", "house.fill", 24, (WidgetKind.music, WidgetSize.wide), (WidgetKind.claude, WidgetSize.small), (WidgetKind.chatgpt, WidgetSize.small),
            (WidgetKind.whatsapp, WidgetSize.small), (WidgetKind.discord, WidgetSize.small), (WidgetKind.calendar, WidgetSize.medium), (WidgetKind.shortcuts, WidgetSize.full)),
        Page("Foco", "timer", 20, (WidgetKind.timer, WidgetSize.medium), (WidgetKind.system, WidgetSize.medium), (WidgetKind.agents, WidgetSize.medium), (WidgetKind.notes, WidgetSize.wide)),
        Page("Reunião", "text.bubble.fill", 14, (WidgetKind.prompter, WidgetSize.full)),
        Page("Arquivos", "tray.full.fill", 20, (WidgetKind.fileTray, WidgetSize.wide), (WidgetKind.clipboard, WidgetSize.large), (WidgetKind.mirror, WidgetSize.large)),
    };

    public int Index => Math.Min(Math.Max(0, CurrentIndex), Math.Max(0, Pages.Count - 1));
    public WidgetPage Current => Pages[Index];
    public void Save() { Store.SaveSoon(() => Pages, "paineis"); Raise(); }
    public void Import(List<WidgetPage> pages) { Pages = pages; CurrentIndex = 0; Save(); }

    public List<List<WidgetInstance>> Rows(WidgetPage page) {
        var rows = new List<List<WidgetInstance>>();
        var cur = new List<WidgetInstance>();
        int used = 0;
        foreach (var w in page.Widgets) {
            if (used + page.Span(w) > page.Cols && cur.Count > 0) { rows.Add(cur); cur = new List<WidgetInstance>(); used = 0; }
            cur.Add(w); used += page.Span(w);
        }
        if (cur.Count > 0) rows.Add(cur);
        return rows;
    }

    public void Select(int i) {
        if (i == Index || i < 0 || i >= Pages.Count) return;
        Forward = i > Index; CurrentIndex = i; Raise();
    }
    public void Step(int d) => Select(Math.Min(Math.Max(0, Index + d), Pages.Count - 1));
    public bool Select(WidgetKind kind) {
        if (Current.Widgets.Any(w => w.Kind == kind)) return true;
        int i = Pages.FindIndex(p => p.Widgets.Any(w => w.Kind == kind));
        if (i < 0) return false;
        Select(i); return true;
    }
    public WidgetInstance Add(WidgetKind k) { var w = new WidgetInstance(k, k.DefaultSize()); Current.Widgets.Add(w); Save(); return w; }
    public void Remove(string id) { Current.Widgets.RemoveAll(w => w.Id == id); Save(); }
    public void Resize(string id, WidgetSize s) { var w = Current.Widgets.Find(x => x.Id == id); if (w != null) { w.Size = s; Save(); } }
    void MoveTo(int from, int to) { var l = Current.Widgets; if (from < 0 || from == to) return; var w = l[from]; l.RemoveAt(from); l.Insert(to, w); Save(); }
    public void Move(string id, int delta) {
        int i = Current.Widgets.FindIndex(w => w.Id == id);
        if (i >= 0) MoveTo(i, Math.Min(Math.Max(0, i + delta), Current.Widgets.Count - 1));
    }
    public void MoveOnto(string id, string target) {
        int a = Current.Widgets.FindIndex(w => w.Id == id), b = Current.Widgets.FindIndex(w => w.Id == target);
        if (a >= 0 && b >= 0) MoveTo(a, b);
    }
    public void MakePrimary(string id) => MoveTo(Current.Widgets.FindIndex(w => w.Id == id), 0);
    public void AddPage() { Pages.Add(new WidgetPage { Name = "Página " + (Pages.Count + 1), Symbol = "square.grid.2x2.fill" }); Forward = true; CurrentIndex = Pages.Count - 1; Save(); }
    public void RemovePage() { if (Pages.Count < 2) return; Pages.RemoveAt(Index); CurrentIndex = Math.Min(CurrentIndex, Pages.Count - 1); Save(); }
    public void SetColumns(int n) { Current.Columns = Math.Min(26, Math.Max(8, n)); Save(); }
    public void MovePage(int d) { int a = Index, b = a + d; if (b < 0 || b >= Pages.Count) return; (Pages[a], Pages[b]) = (Pages[b], Pages[a]); CurrentIndex = b; Save(); }
    public void DuplicatePage() {
        var p = Current;
        Pages.Insert(Index + 1, new WidgetPage { Name = p.Name + " (cópia)", Symbol = p.Symbol, Columns = p.Columns, Widgets = p.Widgets.Select(w => new WidgetInstance(w.Kind, w.Size)).ToList() });
        CurrentIndex = Index + 1; Save();
    }
    public void Reset() { Pages = Defaults(); CurrentIndex = 0; Save(); }
}
