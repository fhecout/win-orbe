namespace WinOrbe;

/// Anel de um agente com o símbolo dele no meio.
static class UsageMark {
    public static Grid Ring(UsageItem i, double d, double line) { var w = i.Main; return U.Z(new Ring(d, line, w == null ? Colors.Transparent : i.Tint(w), (w?.Now ?? 0) / 100), Ico.Logo(i.Agent, d * 0.52)).Sized(d, d).Center(); }
    public static string Text(UsageWindow w) => w == null ? "–" : Math.Round(w.Now) + "%"; public static Color Tint(UsageItem i, UsageWindow w) => w == null ? C.Text2 : i.Tint(w);
}

sealed class UsageSide : Grid {
    public UsageSide(bool leading, double height) {
        var row = U.H(0); var v = App.Usage.Visible; for (int n = 0; n < v.Count; n++) if ((n % 2 == 0) == leading) { var i = v[n]; var r = UsageMark.Ring(i, Math.Min(24, height - 8), 2); var hold = new Border { Width = Sp.UsageRing, Child = r }; var t = App.Settings.UsagePercent ? U.Digits(UsageMark.Text(i.Main), 11, UsageMark.Tint(i, i.Main)).Sized(Sp.UsagePercent, -1) : null; if (t != null) t.TextAlignment = leading ? TextAlignment.Left : TextAlignment.Right; row.Children.Add(leading ? U.H(0, hold, t) : U.H(0, t, hold)); }
        Width = App.Usage.SideWidth; Height = height; row.HorizontalAlignment = leading ? HorizontalAlignment.Left : HorizontalAlignment.Right; Children.Add(row);
    }
}

sealed class UsageWidget : View {
    readonly WidgetSize size; readonly UsageService u = App.Usage; public UsageWidget(WidgetSize s) { size = s; Watch(u, App.Settings); } protected override void Shown() => u.Opened();
    static TextBlock Detail(string s) => U.Micro(s);
    protected override void Refresh() {
        var v = u.Visible; if (v.Count == 0) { Fill(Blocks.Empty(WidgetKind.usage.Symbol(), "Nenhum agente escolhido.", "Escolher", () => App.ShowSettings("widgets"))); return; }
        if (size == WidgetSize.small) {
            int n = v.Count; var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = Math.Min(2, n), VerticalAlignment = VerticalAlignment.Center };
            foreach (var i in v.Take(4)) { var w = i.Main; g.Children.Add(U.V(n > 2 ? 3 : 5, UsageMark.Ring(i, n == 1 ? 60 : n == 2 ? 48 : 30, n > 2 ? 2.5 : 3.5), U.Digits(UsageMark.Text(w), n > 2 ? 11.5 : 14, UsageMark.Tint(i, w)).Middle(), n > 2 ? null : Detail(i.Error != null || i.Stale && i.At != null ? i.Age : w == null ? "Lendo…" : n == 2 ? w.Name : UsageItem.Reset(w.Resets)).Middle()).Pad(2, 3).Tip(i.Title + " · " + i.Age)); } Fill(g); return;
        }
        if (v.Count == 1) { var i = v[0]; var c = U.V(9, U.H(7, Ico.Logo(i.Agent, 16), U.Title(i.Title).Grow(), Detail(i.Age))); foreach (var w in Windows(i)) c.Children.Add(Line(i, w, false)); Fill(c.MidY()); return; }
        bool dense = v.Count > 2; var col = U.V(0); foreach (var i in v) { if (i != v[0] && !dense) col.Children.Add(U.Line()); var row = U.H(12, Ico.Logo(i.Agent, dense ? 16 : 20).Sized(dense ? 16 : 30, -1)); foreach (var w in Windows(i)) row.Children.Add(Line(i, w, dense).Grow()); col.Children.Add(row.Sized(-1, dense ? 30 : 55).Tip(i.Title + " · " + i.Age)); } Fill(U.Scroll(col));
    }
    static IEnumerable<UsageWindow> Windows(UsageItem i) => i.Windows.Count == 0 ? new UsageWindow[] { null } : i.Windows.OrderBy(w => w.Kind);
    static Flex Line(UsageItem i, UsageWindow w, bool dense) { var t = UsageMark.Tint(i, w); return U.V(dense ? 3 : 4, U.H(5, U.Label(w?.Name ?? i.Title), dense && w != null ? Detail(UsageItem.Reset(w.Resets).Replace("Renova ", "")) : null, U.Space(), U.Digits(UsageMark.Text(w), 10, t)), new Bar(4, w == null ? Colors.Transparent : t, (w?.Now ?? 0) / 100), dense ? null : Detail(i.Error ?? (w == null || i.Stale ? i.Age : UsageItem.Reset(w.Resets)))).MidY(); }
}
