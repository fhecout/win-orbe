using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media.Effects;

namespace WinOrbe;

/// A forma da ilha: cantos de cima côncavos, cantos de baixo redondos.
static class IslandShape {
    public static StreamGeometry Path(double mid, double w, double h, double rt, double rb) {
        w = Math.Max(2, w); h = Math.Max(2, h); rt = Math.Max(0, Math.Min(rt, h / 2)); rb = Math.Max(0, Math.Min(rb, Math.Min(h - rt, w / 2)));
        double x0 = mid - w / 2, x1 = mid + w / 2; const double k = 0.38;
        var g = new StreamGeometry();
        using (var c = g.Open()) {
            c.BeginFigure(new Point(x0 - rt, -1), true, true);
            c.LineTo(new Point(x0 - rt, 0), true, false);
            c.BezierTo(new Point(x0 - rt * k, 0), new Point(x0, rt * k), new Point(x0, rt), true, true);
            c.LineTo(new Point(x0, h - rb), true, true);
            c.BezierTo(new Point(x0, h - rb * k), new Point(x0 + rb * k, h), new Point(x0 + rb, h), true, true);
            c.LineTo(new Point(x1 - rb, h), true, true);
            c.BezierTo(new Point(x1 - rb * k, h), new Point(x1, h - rb * k), new Point(x1, h - rb), true, true);
            c.LineTo(new Point(x1, rt), true, true);
            c.BezierTo(new Point(x1, rt * k), new Point(x1 + rt * k, 0), new Point(x1 + rt, 0), true, true);
            c.LineTo(new Point(x1 + rt, -1), true, false);
        }
        g.Freeze(); return g;
    }
}

/// Fundo da ilha, com o tema escolhido.
sealed class Backdrop : FrameworkElement {
    public Geometry Shape; public double H, NotchH = Manager.NotchH; public Theme Theme; public Color Ambient;
    protected override void OnRender(DrawingContext dc) {
        if (Shape == null) return;
        double blur = App.Settings.Blur;
        LinearGradientBrush G(params (Color, double)[] stops) => new LinearGradientBrush(new GradientStopCollection(stops.Select(s => new GradientStop(s.Item1, Math.Max(0, Math.Min(1, s.Item2))))), new Point(0, 0), new Point(0, H)) { MappingMode = BrushMappingMode.Absolute };
        double solid = NotchH / Math.Max(H, 1), fade = Math.Min(1, (NotchH + 46) / Math.Max(H, 1));
        switch (Theme) {
            case Theme.black: dc.DrawGeometry(Brushes.Black, null, Shape); break;
            case Theme.edge:
                double lip = Math.Min(96, Math.Max(0, H - NotchH - 8)) / Math.Max(H, 1);
                dc.DrawGeometry(G((Colors.Black, 0), (Colors.Black, 1 - lip), (C.Black(0.9), 1 - lip * 0.55), (C.Black(0.5 + (1 - blur) * 0.3), 1)), null, Shape);
                dc.DrawGeometry(G((Ambient.Fade(0), 1 - lip * 0.7), (Ambient.Fade(0.34), 1)), null, Shape); break;
            case Theme.translucent: dc.DrawGeometry(G((Colors.Black, 0), (Colors.Black, solid), (C.Black(0.94 - blur * 0.3), fade), (C.Black(0.94 - blur * 0.3), 1)), null, Shape); break;
            case Theme.glass:
                dc.DrawGeometry(G((Colors.Black, 0), (Colors.Black, solid), (C.Rgb(0x14161C, 0.86 - blur * 0.36), fade), (C.Rgb(0x1C2029, 0.8 - blur * 0.36), 1)), null, Shape);
                dc.DrawGeometry(G((C.White(0), solid), (C.White(0.07), 1)), null, Shape); break;
        }
        if (Theme != Theme.black) dc.DrawGeometry(null, new Pen(G((C.White(0), Math.Max(0, 1 - 90 / Math.Max(H, 1))), (C.White(Theme == Theme.edge ? 0.42 : 0.22), 1)), 1), Shape);
    }
}

/// Brilho na borda que segue o cursor.
sealed class Glow : FrameworkElement {
    public Geometry Shape; Point? at; double strength; readonly Spring fade; Point last;
    public Glow() { IsHitTestVisible = false; fade = new Spring(0, v => { strength = v; InvalidateVisual(); }); }
    public Point? At { set { if (value == at) return; at = value; if (value is Point p) last = p; fade.To(value == null ? 0 : 1, 0.3, 1); InvalidateVisual(); } }
    protected override void OnRender(DrawingContext dc) {
        if (Shape == null || strength < 0.01) return;
        RadialGradientBrush R(double r, params (double, double)[] s) => new RadialGradientBrush(new GradientStopCollection(s.Select(x => new GradientStop(C.White(x.Item1 * Math.Min(1, strength)), x.Item2)))) { MappingMode = BrushMappingMode.Absolute, Center = last, GradientOrigin = last, RadiusX = r, RadiusY = r };
        dc.DrawGeometry(R(190, (0.055, 0), (0, 1)), null, Shape);
        dc.DrawGeometry(null, new Pen(R(170, (0.8, 0), (0.18, 0.5), (0, 1)), 1.3), Shape);
    }
}

/// Uma janela transparente no topo de um monitor. Só a ilha recebe cliques; o resto deixa passar.
sealed class Island : Window {
    /// Verdadeiro enquanto um arquivo sai da bandeja, para a ilha não achar que ele está chegando.
    public static bool DraggingOut;
    readonly Manager m; public ScreenInfo Screen { get; private set; } public IntPtr Handle { get; private set; }
    public bool Fullscreen, Maximized; public bool Hidden2 => Fullscreen && App.Settings.Fullscreen == FullscreenBehavior.hide;
    readonly Backdrop back = new Backdrop(); readonly Glow glow = new Glow(); readonly Grid clip = new Grid(), closed = new Grid(), openHost = new Grid(); readonly Border pad;
    readonly Spring w, h, rt, rb; Size target; string key; FrameworkElement shown; readonly TranslateTransform hide = new TranslateTransform(); ExpandedView panel; IntPtr previous;
    readonly DropShadowEffect shadow = new DropShadowEffect { BlurRadius = 26, ShadowDepth = 8, Direction = 270, Color = Colors.Black, RenderingBias = RenderingBias.Performance, Opacity = 0 };

    public Island(Manager m, ScreenInfo s) {
        this.m = m; Screen = s; Title = "Win Orbe";
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual; Left = s.X; Top = s.Y; Width = Math.Min(Manager.CanvasW, s.W); Height = Math.Min(Manager.CanvasH, s.H); UseLayoutRounding = true; FontFamily = F.Family; Focusable = false;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal); TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
        var size = m.BodySize(m.BaseState); target = size; var r = m.Radii(m.BaseState);
        w = new Spring(size.Width, _ => Draw()); h = new Spring(size.Height, _ => Draw()); rt = new Spring(r.Item1, _ => { }); rb = new Spring(r.Item2, _ => { });
        pad = new Border { Background = C.Black(0.005).B(), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
        pad.Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
        closed.HorizontalAlignment = HorizontalAlignment.Center; closed.VerticalAlignment = VerticalAlignment.Top; closed.Background = Brushes.Transparent;
        openHost.HorizontalAlignment = HorizontalAlignment.Center; openHost.VerticalAlignment = VerticalAlignment.Top;
        clip.Children.Add(closed); clip.Children.Add(openHost);
        var root = new Grid { RenderTransform = hide }; root.Children.Add(pad); root.Children.Add(back); root.Children.Add(clip); root.Children.Add(glow); Content = root;

        MouseEnter += (a, e) => m.HoverClosed(this); MouseMove += (a, e) => { if (m.State == State.collapsed || m.State == State.compact) m.HoverClosed(this); };
        closed.MouseLeftButtonUp += (a, e) => m.Tap(this); pad.MouseLeftButtonUp += (a, e) => m.Tap(this);
        closed.ContextMenuOpening += (a, e) => { closed.ContextMenu = Menu(); TakeFocus(); }; closed.ContextMenu = new ContextMenu();
        PreviewMouseDown += (a, e) => { if (HasField(e.OriginalSource as DependencyObject)) TakeFocus(); };
        MouseWheel += (a, e) => m.Wheel(Keyboard.Modifiers == ModifierKeys.Shift ? -e.Delta : 0, Keyboard.Modifiers == ModifierKeys.Shift ? 0 : e.Delta, Cursor());
        PreviewKeyDown += (a, e) => { if (e.Key == Key.Escape && m.IsOpen) { m.Close(true); e.Handled = true; } };
        AllowDrop = true;
        DragEnter += OnDrag; DragOver += OnDrag; DragLeave += (a, e) => m.DragOut();
        Drop += (a, e) => { e.Handled = true; if (DraggingOut || e.Data.GetDataPresent(WidgetHost.Format)) return; m.Dropped(App.Files.Receive(e.Data)); };
        SourceInitialized += (a, e) => {
            Handle = new WindowInteropHelper(this).Handle;
            Native.SetWindowLong(Handle, Native.GWL_EXSTYLE, Native.GetWindowLong(Handle, Native.GWL_EXSTYLE) | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW);
            HwndSource.FromHwnd(Handle).AddHook(Hook); Place();
        };
        DpiChanged += (a, e) => Ui.Later(Place); Loaded += (a, e) => { Place(); Sync(); };
    }
    void OnDrag(object s, DragEventArgs e) {
        if (DraggingOut || e.Data.GetDataPresent(WidgetHost.Format)) return;
        bool ok = FileService.Accepts(e.Data); e.Effects = ok ? DragDropEffects.Copy | DragDropEffects.Link : DragDropEffects.None;
        e.Effects &= e.AllowedEffects; e.Handled = true; if (ok) m.DragOver(this);
    }
    static bool HasField(DependencyObject o) { while (o != null) { if (o is TextBoxBase || o is ComboBox) return true; o = o is Visual ? VisualTreeHelper.GetParent(o) : LogicalTreeHelper.GetParent(o); } return false; }
    static ContextMenu Menu() {
        var m = App.Manager; var s = App.Settings;
        return U.Menu(U.Item(m.IsOpen ? "Recolher" : "Abrir a ilha", m.Toggle), U.Item(m.Pinned ? "Desafixar painel" : "Fixar painel", m.TogglePin), U.Item("Editar widgets", () => m.SetEditing(true)), "-",
            U.Item("Modo discreto", () => s.DiscreetMode = !s.DiscreetMode, s.DiscreetMode), U.Item("Pausar atividades", () => s.PauseActivities = !s.PauseActivities, s.PauseActivities), "-",
            U.Item("Configurações…", () => App.ShowSettings()), U.Item("Encerrar Win Orbe", App.Quit));
    }
    public static ContextMenu SharedMenu() => Menu();

    IntPtr Hook(IntPtr hwnd, int msg, IntPtr wp, IntPtr lp, ref bool handled) {
        if (msg == Native.WM_MOUSEHWHEEL) { m.Wheel((short)((long)wp >> 16), 0, Cursor()); handled = true; }
        // Fora da ilha, quem recebe é a janela de baixo, mesmo onde há sombra.
        if (msg == 0x84) {
            double k = ScaleX, x = ((short)(long)lp - Screen.X - Screen.W / 2.0) / k, y = ((short)((long)lp >> 16) - Screen.Y) / k;
            if (Math.Abs(x) > Math.Max(w.Value, target.Width) / 2 + 26 || y > Math.Max(h.Value, target.Height) + 26) { handled = true; return new IntPtr(-1); }
        }
        return IntPtr.Zero;
    }

    /// Recebe o teclado (campos de texto e menus) e lembra quem estava na frente.
    public void TakeFocus() { var fg = Native.GetForegroundWindow(); if (fg == Handle) return; previous = fg; Native.SetForegroundWindow(Handle); Activate(); }
    public void GiveBackFocus() { if (!IsActive) return; Keyboard.ClearFocus(); if (previous != IntPtr.Zero) Native.SetForegroundWindow(previous); previous = IntPtr.Zero; }
    public bool PopupOpen => m.MenuHold > 0;

    double ScaleX => VisualTreeHelper.GetDpi(this).DpiScaleX;
    public double WidthDip => Handle == IntPtr.Zero ? Screen.W : Screen.W / ScaleX;
    void Place() {
        if (Handle == IntPtr.Zero) return;
        double k = ScaleX; int cw = (int)Math.Min(Screen.W, Math.Ceiling(Manager.CanvasW * k)), ch = (int)Math.Min(Screen.H, Math.Ceiling(Manager.CanvasH * k));
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, Screen.X + (Screen.W - cw) / 2, Screen.Y, cw, ch, Native.SWP_NOACTIVATE);
    }
    public void Raise2() { if (Handle != IntPtr.Zero && IsVisible) Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE); }
    public void MoveTo(ScreenInfo s) { bool same = s.X == Screen.X && s.Y == Screen.Y && s.W == Screen.W && s.H == Screen.H; Screen = s; if (!same) { Place(); Ui.After(0.3, Place); } }
    public void Finish() { Release(); Close(); }

    /// Cursor em pontos, com a origem no meio do topo do monitor.
    public new Point Cursor() { Native.GetCursorPos(out var p); double k = ScaleX; return new Point((p.X - Screen.X - Screen.W / 2.0) / k, (p.Y - Screen.Y) / k); }
    public void Pointer(Point? p) {
        Point? local = p is Point q ? new Point(q.X + ActualWidth / 2, q.Y) : (Point?)null;
        glow.At = App.Settings.PointerGlow ? local : null; panel?.Gaze(p);
    }

    public void Adopt(ExpandedView v) { if (panel == v) return; foreach (var i in m.Islands) i.Release(); panel = v; openHost.Children.Add(v); }
    void Release() { openHost.Children.Clear(); panel = null; }

    State Visual2 {
        get {
            if (this == m.Active) return m.State;
            return m.State == State.temporary && App.Settings.MirrorAlerts && m.Temporary != null ? State.temporary : m.BaseState;
        }
    }

    public void Sync() {
        if (!IsLoaded) return;
        var s = Visual2; bool thin = App.Settings.ThinWhenMaximized && Maximized && (s == State.collapsed || s == State.compact);
        var size = m.BodySize(s, thin); var r = thin ? (2.0, 3.0) : m.Radii(s);
        bool themed = s.Open() || s == State.dragging || s == State.temporary;
        back.Theme = themed ? App.Settings.EffectiveTheme : Theme.black; back.Ambient = App.Music.Playing ? App.Music.Tint : App.Settings.AccentColor.Fade(0.45);
        double sh = s.Open() ? App.Settings.Shadow : 0;
        if (sh > 0) { shadow.Opacity = sh; if (back.Effect == null) back.Effect = shadow; } else back.Effect = null;
        hide.Y = Hidden2 && s.Closed() ? -80 : 0; Opacity = Hidden2 && s.Closed() ? 0 : 1;
        if (size != target) {
            double dw = size.Width - w.Value, dh = size.Height - h.Value; bool small = Math.Abs(dw) < 44 && Math.Abs(dh) < 44, grow = dw + dh > 0;
            var a = small ? Motion.Hover : grow ? Motion.OpenWidth : Motion.CloseWidth; var b = small ? Motion.Hover : grow ? Motion.OpenHeight : Motion.CloseHeight;
            target = size;
            if (Motion.Still) { rt.Snap(r.Item1); rb.Snap(r.Item2); w.Snap(size.Width); h.Snap(size.Height); }
            else { rt.To(r.Item1, a.Item1, a.Item2); rb.To(r.Item2, b.Item1, b.Item2); w.To(size.Width, a.Item1, a.Item2); h.To(size.Height, b.Item1, b.Item2); }
        }
        closed.Width = size.Width; closed.Height = size.Height; closed.IsHitTestVisible = !s.Open();
        double p = s.Closed() && !(Fullscreen && App.Settings.Fullscreen != FullscreenBehavior.normal) ? Math.Max(App.Settings.ActivationPadding, thin ? 4 : 0) : 0;
        pad.Width = size.Width + p * 2; pad.Height = size.Height + p; pad.Show(p > 0);
        string k = s == State.temporary ? "aviso" + m.Temporary?.GetHashCode() : s == State.dragging ? "soltar" : s == State.hovering && m.Peeking ? "previa"
            : !thin && (s == State.compact || (s == State.hovering && m.BaseState == State.compact)) ? "lados" + Compact.Key : null;
        if (k != key) Swap(k, s);
        if (panel != null && this == m.Active) panel.Reveal(s);
        Draw();
    }
    void Swap(string k, State s) {
        bool side = k != null && k.StartsWith("lados") && (key == null || key.StartsWith("lados")); key = k;
        var old = shown; shown = k == null ? null : s == State.temporary ? new ActivityView(m.Temporary) : s == State.dragging ? new DropZone() : k == "previa" ? new Peek() : (FrameworkElement)new Compact();
        if (old != null) { if (Motion.Still || side) closed.Children.Remove(old); else { old.IsHitTestVisible = false; old.Fade(0, Motion.Scaled(0.1)); Ui.After(0.14, () => closed.Children.Remove(old)); } }
        if (shown != null) { closed.Children.Add(shown); if (!side) { shown.Opacity = 0; shown.Fade(1, Motion.Scaled(0.22), Motion.Scaled(0.05)); } }
    }
    void Draw() {
        double mid = ActualWidth / 2; if (mid <= 0) return;
        var g = IslandShape.Path(mid, w.Value, h.Value, rt.Value, rb.Value);
        back.Shape = g; back.H = Math.Max(1, h.Value); back.InvalidateVisual(); clip.Clip = g; glow.Shape = g; glow.InvalidateVisual();
    }
    protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new System.Windows.Automation.Peers.WindowAutomationPeer(this);
}
