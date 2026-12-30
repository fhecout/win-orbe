namespace WinOrbe;

/// O painel aberto: abas, página de widgets ou painel central, avisos e resposta do ChatGPT.
sealed class ExpandedView : Grid {
    readonly Grid header = new Grid(), stage = new Grid { ClipToBounds = false }, sheetHost = new Grid(), toastHost = new Grid(); readonly Flex left = U.H(1), right = U.H(2); readonly Border middle = new Border { Background = Brushes.Transparent }; readonly ContentControl gallery = new ContentControl { Focusable = false };
    readonly OrbeCorner orbe = new OrbeCorner(); readonly MusicCorner music = new MusicCorner(); readonly Spring width; readonly Manager m = App.Manager; UIElement page; string pageKey, headKey; bool revealed, open; Activity toast; IconButton pin; readonly RotateTransform pinTurn = new RotateTransform(38);

    public ExpandedView() {
        HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Top; Visibility = Visibility.Hidden; Opacity = 0;
        width = new Spring(m.ExpandedW, v => Width = Math.Max(10, v)); Width = m.ExpandedW;
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(Manager.NotchH) }); RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) }); RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        header.Background = Brushes.Transparent;
        header.ColumnDefinitions.Add(new ColumnDefinition()); header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); header.ColumnDefinitions.Add(new ColumnDefinition());
        left.HorizontalAlignment = HorizontalAlignment.Right; left.Margin = new Thickness(12, 0, 10, 0); right.HorizontalAlignment = HorizontalAlignment.Left; right.Margin = new Thickness(10, 0, 12, 0);
        SetColumn(middle, 1); SetColumn(right, 2); header.Children.Add(left); header.Children.Add(middle); header.Children.Add(right);
        orbe.HorizontalAlignment = HorizontalAlignment.Right; SetColumnSpan(orbe, 3); orbe.RenderTransformOrigin = new Point(0.5, 0.5); header.Children.Add(orbe); SetColumnSpan(music, 3); header.Children.Add(music); left.SizeChanged += (s, e) => FitMusic(); header.SizeChanged += (s, e) => FitMusic();
        middle.OnTap(() => m.Close(true)); middle.Tip("Recolher"); middle.ContextMenu = new ContextMenu(); middle.ContextMenuOpening += (s, e) => { middle.ContextMenu = Island.SharedMenu(); m.Active?.TakeFocus(); };
        // Puxar a barra de cima para baixo prende ou solta o painel.
        Point? from = null; bool pulling = false;
        header.PreviewMouseLeftButtonDown += (s, e) => { from = e.GetPosition(m.Active); pulling = false; };
        header.PreviewMouseMove += (s, e) => {
            if (from == null || e.LeftButton != MouseButtonState.Pressed) return; var d = e.GetPosition(m.Active) - from.Value;
            if (!pulling && d.Y > 8 && Math.Abs(d.Y) > Math.Abs(d.X)) { pulling = true; header.CaptureMouse(); }
            if (pulling) m.DragPull(d.Y);
        };
        header.PreviewMouseLeftButtonUp += (s, e) => { from = null; if (pulling) { pulling = false; header.ReleaseMouseCapture(); m.EndPull(); e.Handled = true; } };
        header.LostMouseCapture += (s, e) => { if (pulling) { pulling = false; from = null; m.EndPull(); } };
        SetRow(stage, 2); SetRow(gallery, 3); SetRow(sheetHost, 2); SetRowSpan(sheetHost, 2); SetRowSpan(toastHost, 4); toastHost.VerticalAlignment = VerticalAlignment.Bottom; sheetHost.VerticalAlignment = VerticalAlignment.Top;
        foreach (var c in new UIElement[] { header, stage, gallery, sheetHost, toastHost }) Children.Add(c);
        Build();
    }

    void FitMusic() { double w = m.ExpandedW, inset = w >= 700 ? 18 : 10; music.Margin = new Thickness(inset, 3, 0, -3); music.Fit((w - m.ClosedW) / 2 - left.ActualWidth - 22 - inset, m.State != State.editing); }
    public void Reveal(State s) {
        bool now = s.Expanded(), op = s.Open() && s != State.collapsing;
        if (now != revealed) {
            revealed = now; IsHitTestVisible = now;
            if (now) { Visibility = Visibility.Visible; BeginAnimation(OpacityProperty, null); Opacity = 0; this.Fade(1, Motion.Scaled(0.26)); if (page is PageView p) p.Enter(); }
            else { this.Fade(0, Motion.Scaled(0.12)); Ui.After(Motion.Scaled(0.16), () => { if (!revealed) { Visibility = Visibility.Hidden; if (!m.IsOpen) App.Trim(); } }); }
        }
        if (op != open) { open = op; orbe.SetOpen(op); }
    }
    public void Gaze(Point? p) => orbe.Gaze(p, new Point(ActualWidth / 2 - 29, 14));

    public void Sync() {
        double w = m.ExpandedW;
        if (!m.IsOpen || Motion.Still) width.Snap(w); else if (Math.Abs(width.Target - w) > 0.5) width.To(w, Motion.OpenWidth.Item1, Motion.OpenWidth.Item2);
        Build(); FitMusic(); orbe.Pull = m.Pull;
        Height = m.ExpandedSize.Height;
        if (pin != null) { bool a = m.Pinned || m.Pull >= Manager.PullThreshold; pin.Active = a; pin.Tint = a ? App.Settings.AccentColor : C.Text; pin.Symbol = m.Pinned ? "pin.fill" : "pin"; pinTurn.Angle = m.Pinned ? 0 : 38 * (1 - Math.Min(m.Pull, Manager.PullThreshold) / Manager.PullThreshold); }
        if (m.Toast != toast) {
            toast = m.Toast; toastHost.Children.Clear();
            if (toast != null) {
                var t = toast; var b = U.Card(U.H(6, new Ico(t.Symbol, 11, t.Tint), U.Label(t.Title), t.ActionTitle == null ? null : new Pill(t.ActionTitle, t.Action)), 15, C.Raised.B(), 12, 0).Sized(-1, 30).Center();
                b.BorderBrush = C.White(0.12).B(); b.BorderThickness = new Thickness(0.75); b.Margin = new Thickness(0, 0, 0, 14); var tr = new TranslateTransform(0, 30); b.RenderTransform = tr; new Spring(30, v => tr.Y = v).To(0, 0.3, 0.8); toastHost.Children.Add(b);
            }
        }
        if (App.Chat.Expanded && m.State != State.editing) { if (sheetHost.Children.Count == 0) { var s = new ChatSheet { Margin = new Thickness(12, 0, 12, 0), Opacity = 0 }; sheetHost.Children.Add(s); s.Fade(1, 0.2); } ((FrameworkElement)sheetHost.Children[0]).Height = Math.Max(190, m.ExpandedSize.Height - Manager.NotchH - 6 - 12 - m.Pull); }
        else sheetHost.Children.Clear();
    }

    void Build() {
        var L = App.Layout; bool editing = m.State == State.editing; middle.Width = m.ClosedW; double w = m.ExpandedW;
        bool names = L.Pages.Count <= 4 && !editing && w >= 820, wide = w >= 700;
        var hk = string.Join(",", L.Pages.Select(p => p.Id + p.Name + p.Symbol)) + L.Index + m.Central + editing + names + wide + App.Settings.Accent;
        if (hk != headKey) {
            headKey = hk; left.Children.Clear(); right.Children.Clear(); pin = null;
            for (int i = 0; i < L.Pages.Count; i++) { int n = i; left.Children.Add(new HeadTab(L.Pages[i].Symbol, L.Pages[i].Name, i == L.Index && m.Central == null, names, 10, () => m.SelectPage(n))); }
            if (editing) {
                left.Children.Add(new IconButton("plus", 11, L.AddPage, "Nova página"));
                if (L.Pages.Count > 1) left.Children.Add(new IconButton("minus", 11, L.RemovePage, "Remover esta página"));
                right.Children.Add(new IconButton("arrow.right.and.line.vertical.and.arrow.left", 11, () => L.SetColumns(L.Current.Cols - 2), "Página mais estreita"));
                right.Children.Add(new IconButton("arrow.left.and.line.vertical.and.arrow.right", 11, () => L.SetColumns(L.Current.Cols + 2), "Página mais larga"));
                right.Children.Add(new Pill("Padrão", L.Reset).Pad(2, 0)); right.Children.Add(new Pill("Concluir", () => m.SetEditing(false), App.Settings.AccentFill));
            } else {
                foreach (var t in wide ? Tabs.All : new[] { CentralTab.sound }) right.Children.Add(new HeadTab(t.Symbol(), t.Title(), m.Central == t, false, 11, () => m.ShowCentral(t)));
                if (wide) right.Children.Add(new Border { Width = 1, Height = 12, Background = C.White(0.14).B(), Margin = new Thickness(4, 0, 4, 0) });
                right.Children.Add(new IconButton("square.grid.2x2", 12, () => m.SetEditing(true), "Editar widgets"));
                pin = new IconButton("pin", 12, m.TogglePin, "Fixar ou soltar o painel"); right.Children.Add(new Border { Child = pin, RenderTransform = pinTurn, RenderTransformOrigin = new Point(0.5, 0.5) });
                right.Children.Add(new IconButton("gearshape", 12, () => App.ShowSettings(), "Configurações"));
            }
            orbe.Margin = new Thickness(0, 3, wide ? 16 : 2, -3); orbe.Show(!editing);
            gallery.Content = editing ? Gallery() : null; gallery.Height = editing ? 50 : 0;
        }
        var pk = m.Central?.ToString() ?? L.Current.Id;
        if (pk != pageKey) {
            bool fwd = m.Central != null || pageKey != null && Tabs.All.Any(t => t.ToString() == pageKey) ? m.CentralForward && m.Central != null : L.Forward; pageKey = pk;
            var old = page; page = m.Central is CentralTab t2 ? CentralView.Make(t2) : new PageView(L.Current); stage.Children.Add(page);
            if (old != null) { if (revealed && App.Settings.WidgetTransitions && !Motion.Still) { Slide(old, 0, fwd ? -28 : 28, 0); var o = old; o.IsHitTestVisible = false; Ui.After(0.2, () => stage.Children.Remove(o)); } else stage.Children.Remove(old); }
            if (old != null && revealed && App.Settings.WidgetTransitions && !Motion.Still) { page.Opacity = 0; Slide(page, fwd ? 28 : -28, 0, 1); }
        } else (page as PageView)?.Sync();
    }
    static void Slide(UIElement e, double from, double to, double opacity) { var t = new TranslateTransform(from, 0); e.RenderTransform = t; new Spring(from, v => t.X = v).To(to, Motion.Widget.Item1, Motion.Widget.Item2); e.Fade(opacity, opacity > 0 ? 0.2 : 0.12); }
    static UIElement Gallery() {
        var row = U.H(6); foreach (var k in Kinds.All) row.Children.Add(new Pill(k.Title(), () => App.Layout.Add(k), null, "plus"));
        var s = U.Scroll(row, true); s.Padding = new Thickness(12, 0, 12, 0); s.PreviewMouseWheel += (a, e) => { s.ScrollToHorizontalOffset(s.HorizontalOffset - e.Delta); e.Handled = true; }; return s;
    }
}

/// Aba do cabeçalho: ícone, e o nome quando escolhida ou quando cabe.
sealed class HeadTab : Press {
    public HeadTab(string symbol, string name, bool selected, bool showName, double size, Action a) : base(null, a, 0.94) {
        var ico = new Ico(symbol, size, selected ? Colors.White : C.Text2); var label = selected || showName ? U.Label(name, selected ? Colors.White : C.Text2, 1.03) : null;
        Child = U.H(4, ico, label).Center(); Height = 22; MinWidth = 26; CornerRadius = new CornerRadius(11); Padding = new Thickness(label != null ? 8 : 5, 0, label != null ? 8 : 5, 0); BorderThickness = new Thickness(0.5);
        void paint(bool h) { Background = C.White(selected ? 0.16 : h ? 0.1 : 0.001).B(); BorderBrush = C.White(selected ? 0.08 : 0).B(); if (!selected) { ico.Color = h ? C.White(0.9) : C.Text2; if (label != null) label.Foreground = ico.Color.B(); } }
        Hovering = paint; paint(false); this.Tip(name);
    }
}

/// Uma página de widgets. Cada cartão desliza até o lugar novo quando algo muda.
sealed class PageView : Canvas {
    readonly WidgetPage page; readonly Dictionary<string, WidgetHost> hosts = new Dictionary<string, WidgetHost>(); FrameworkElement empty; bool first = true;
    public PageView(WidgetPage p) { page = p; HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Top; Sync(); first = false; }
    public void Sync() {
        var m = App.Manager; double sp = App.Settings.Spacing, inner = m.PageWidth(page) - 24, unit = (inner - sp * (page.Cols - 1)) / page.Cols, y = 0;
        var rows = App.Layout.Rows(page); Width = inner; var seen = new HashSet<string>(); int order = 0;
        for (int r = 0; r < rows.Count; r++) {
            double h = m.RowHeight(rows[r]), x = 0;
            foreach (var w in rows[r]) {
                int span = page.Span(w); double wd = span * unit + (span - 1) * sp; seen.Add(w.Id);
                if (!hosts.TryGetValue(w.Id, out var host)) { host = hosts[w.Id] = new WidgetHost(w); Children.Add(host); host.Place(new Rect(x, y, wd, h), true); if (!first) host.Pop(); } else host.Place(new Rect(x, y, wd, h), first || !IsVisible);
                host.Order = r * 2 + order++ % 12; host.Sync(); x += wd + sp;
            }
            y += h + sp;
        }
        foreach (var id in hosts.Keys.Where(k => !seen.Contains(k)).ToArray()) { var h = hosts[id]; hosts.Remove(id); h.Leave(() => Children.Remove(h)); }
        if (rows.Count == 0) {
            if (empty == null) { empty = Blocks.Empty("square.grid.2x2", "Esta página está vazia.", "Adicionar widgets", () => m.SetEditing(true)); Children.Add(empty); }
            empty.Width = inner; empty.Height = 132 * m.Scale; y = 132 * m.Scale + sp;
        } else if (empty != null) { Children.Remove(empty); empty = null; }
        Height = Math.Max(0, y - sp);
    }
    /// Entrada em cascata quando o painel abre.
    public void Enter() { foreach (var h in hosts.Values) h.Enter(); }
}

/// Cartão de um widget, com o modo de edição por cima.
sealed class WidgetHost : Grid {
    public const string Format = "WinOrbe.Widget"; readonly WidgetInstance w; readonly Border card; readonly Grid body = new Grid { ClipToBounds = false }; readonly Border edge; Grid edit; WidgetSize built; bool made, editing; public int Order;
    readonly Spring x, y, wd, ht, lift, enter; readonly ScaleTransform scale = new ScaleTransform(1, 1); readonly RotateTransform wiggle = new RotateTransform(); readonly TranslateTransform move = new TranslateTransform();
    readonly ScaleTransform content = new ScaleTransform(1, 1);

    public WidgetHost(WidgetInstance w) {
        this.w = w; card = new Border { CornerRadius = new CornerRadius(Sp.CardRadius), BorderThickness = new Thickness(0.75), Child = body, Padding = new Thickness(Sp.CardPadding) };
        edge = new Border { CornerRadius = new CornerRadius(Sp.CardRadius), BorderThickness = new Thickness(0.75), IsHitTestVisible = false }; body.LayoutTransform = content;
        Children.Add(card); Children.Add(edge); RenderTransformOrigin = new Point(0.5, 0.5); RenderTransform = new TransformGroup { Children = { scale, wiggle, move } };
        x = new Spring(0, v => Canvas.SetLeft(this, v)); y = new Spring(0, v => Canvas.SetTop(this, v)); wd = new Spring(100, v => Width = Math.Max(1, v)); ht = new Spring(100, v => { Height = Math.Max(1, v); });
        lift = new Spring(1, v => scale.ScaleX = scale.ScaleY = v); enter = new Spring(1, v => { move.Y = -10 * (1 - v); Opacity = Math.Max(0, Math.Min(1, v)); if (v < 1) scale.ScaleX = scale.ScaleY = 0.95 + 0.05 * v; });
        MouseEnter += (s, e) => Hover(true); MouseLeave += (s, e) => Hover(false);
        AllowDrop = true; DragEnter += Over; DragOver += Over; DragLeave += (s, e) => { if (editing) lift.To(1, 0.2, 0.8); };
        Drop += (s, e) => { if (e.Data.GetData(Format) is string id) { e.Handled = true; lift.To(1, 0.2, 0.8); if (id != w.Id) App.Layout.MoveOnto(id, w.Id); } };
        SizeChanged += (s, e) => card.Clip = null;
    }
    void Over(object s, DragEventArgs e) { if (!e.Data.GetDataPresent(Format)) return; e.Handled = true; e.Effects = DragDropEffects.Move; lift.To(1.03, 0.2, 0.8); }
    void Hover(bool on) { if (editing) return; edge.BorderBrush = C.White(on ? 0.16 : 0).B(); Panel.SetZIndex(this, on ? 1 : 0); if (w.Size != WidgetSize.full && !Motion.Still) lift.To(on ? 1.018 : 1, 0.24, 0.78); }

    public void Place(Rect r, bool snap) {
        var a = Motion.Reorder;
        void go(Spring s, double v) { if (snap || Motion.Still) s.Snap(v); else if (Math.Abs(s.Target - v) > 0.01) s.To(v, a.Item1, a.Item2); }
        go(x, r.X); go(y, r.Y); go(wd, r.Width); go(ht, r.Height);
    }
    public void Pop() { scale.ScaleX = scale.ScaleY = 0.8; lift.Value = 0.8; lift.To(1, 0.32, 0.7); }
    public void Leave(Action done) { IsHitTestVisible = false; this.Fade(0, 0.14); Ui.After(0.16, done); }
    public void Enter() { if (Motion.Still) return; enter.Snap(0); Ui.After(0.001 + Motion.Scaled(0.032) * Math.Min(Order, 10), () => enter.To(1, 0.34, 0.86)); }

    public void Sync() {
        Skin(); double k = App.Manager.Scale; content.ScaleX = content.ScaleY = k;
        if (!made || built != w.Size) { made = true; built = w.Size; body.Children.Clear(); body.Children.Add(Registro.Make(w)); }
        bool ed = App.Manager.State == State.editing;
        if (ed != editing) {
            editing = ed; body.IsHitTestVisible = !ed; body.Opacity = ed ? 0.25 : 1;
            if (ed) {
                edit = Overlay(); Children.Add(edit); edge.BorderBrush = C.White(0).B(); lift.To(1, 0.2, 1);
                if (!Motion.Still) { var a = new System.Windows.Media.Animation.DoubleAnimation(-0.7, 0.7, TimeSpan.FromSeconds(0.14)) { AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever, BeginTime = TimeSpan.FromMilliseconds(Order * 23 % 140) }; System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(a, 30); wiggle.BeginAnimation(RotateTransform.AngleProperty, a); }
            } else { Children.Remove(edit); edit = null; wiggle.BeginAnimation(RotateTransform.AngleProperty, null); wiggle.Angle = 0; }
        } else if (ed && edit != null && (string)edit.Tag != w.Size.ToString()) { Children.Remove(edit); edit = Overlay(); Children.Add(edit); }
    }
    Theme? skin;
    void Skin() {
        var t = App.Settings.EffectiveTheme; if (t == skin) return; skin = t;
        card.Background = t switch { Theme.black => C.Down(C.Rgb(0x202022), C.Rgb(0x161617)), Theme.edge => C.Down(C.Rgb(0x1D1D1F, 0.92), C.Rgb(0x151516, 0.88)), Theme.translucent => C.White(0.09).B(), _ => C.Down(C.White(0.13), C.White(0.06)) };
        card.BorderBrush = t switch { Theme.black => C.Down(C.White(0.11), C.White(0.025)), Theme.translucent => Brushes.Transparent, _ => C.Down(C.White(0.18), C.White(0.04)) };
    }
    Grid Overlay() {
        var L = App.Layout; var bg = new Border { CornerRadius = new CornerRadius(Sp.CardRadius), Background = C.Black(0.72).B(), Cursor = Cursors.SizeAll }; Point? from = null;
        bg.MouseLeftButtonDown += (s, e) => { from = e.GetPosition(this); bg.CaptureMouse(); }; bg.MouseLeftButtonUp += (s, e) => { from = null; bg.ReleaseMouseCapture(); };
        bg.MouseMove += (s, e) => {
            if (from == null || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(this) - from.Value).Length < 5) return;
            from = null; bg.ReleaseMouseCapture(); Opacity = 0.45; App.Manager.MenuHold++;
            try { DragDrop.DoDragDrop(this, new DataObject(Format, w.Id), DragDropEffects.Move); } catch (Exception ex) { Log.Error("mover widget", ex); } finally { Opacity = 1; App.Manager.MenuHold = Math.Max(0, App.Manager.MenuHold - 1); }
        };
        bool tiny = w.Size == WidgetSize.compact;
        var size = new Press(U.H(3, U.Micro(w.Size.Title(), Colors.White), new Ico("chevron.down", 8, C.Text2)), null, 0.95) { HorizontalAlignment = HorizontalAlignment.Center }; size.Tip("Tamanho");
        size.Click = () => { App.Manager.Active?.TakeFocus(); U.Menu(w.Kind.Sizes().Select(s => (object)U.Item(s.Title(), () => L.Resize(w.Id, s), s == w.Size)).Append("-").Append(U.Item("Tornar principal", () => L.MakePrimary(w.Id))).ToArray()).Popup(size); };
        var name = tiny ? (UIElement)new Ico(w.Kind.Symbol(), 13, C.Text) : U.H(4, new Ico(w.Kind.Symbol(), 10, C.Text), U.Label(w.Kind.Title())).Center();
        var arrows = U.H(4, new IconButton("chevron.left", 10, () => L.Move(w.Id, -1), "Mover para antes", 22), new IconButton("chevron.right", 10, () => L.Move(w.Id, 1), "Mover para depois", 22)).Center();
        var minus = new Press(new Ico("minus", 9, Colors.Black), () => L.Remove(w.Id)) { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = C.White(0.9).B(), Margin = new Thickness(6), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }.Tip("Remover widget");
        var g = U.Z(bg, U.V(4, name, size, arrows).Center(), minus); g.Tag = w.Size.ToString(); return g;
    }
}

static class Registro {
    public static FrameworkElement Make(WidgetInstance w) {
        try {
            return w.Kind switch {
                WidgetKind.music => new MusicWidget(w.Size), WidgetKind.calendar => new CalendarWidget(w.Size), WidgetKind.fileTray => new TrayWidget(w.Size), WidgetKind.clipboard => new ClipboardWidget(w.Size),
                WidgetKind.mirror => new MirrorWidget(), WidgetKind.shortcuts => new DockWidget(w.Size), WidgetKind.system => new SystemWidget(w.Size), WidgetKind.timer => new TimerWidget(w.Size), WidgetKind.notes => new NotesWidget(w.Size),
                WidgetKind.agents => new AgentsWidget(w.Size), WidgetKind.usage => new UsageWidget(w.Size), WidgetKind.claude => new ClaudeCard(w.Size), WidgetKind.chatgpt => new ChatCard(w.Size),
                WidgetKind.whatsapp => new WhatsAppCard(w.Size), WidgetKind.discord => new DiscordCard(w.Size), _ => new PrompterWidget(w.Size)
            };
        } catch (Exception e) { Log.Error("widget " + w.Kind, e); return Blocks.Empty(w.Kind.Symbol(), "Este widget não abriu. Veja o erros.log."); }
    }
}
