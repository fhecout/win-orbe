using System.Windows.Controls.Primitives;
using System.Windows.Documents;

namespace WinOrbe;

/// Cores do Orbe, iguais às do Mac.
static class C {
    public static Color Rgb(int hex, double a = 1) => Color.FromArgb((byte)Math.Round(a * 255), (byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);
    public static Color White(double a) => Rgb(0xFFFFFF, a);
    public static Color Black(double a) => Rgb(0, a);
    public static Color Fade(this Color c, double a) => Color.FromArgb((byte)(c.A * a), c.R, c.G, c.B);
    static readonly Dictionary<Color, SolidColorBrush> cache = new Dictionary<Color, SolidColorBrush>();
    public static SolidColorBrush B(this Color c) {
        if (cache.TryGetValue(c, out var b)) return b;
        b = new SolidColorBrush(c); b.Freeze();
        if (cache.Count > 600) cache.Clear();
        return cache[c] = b;
    }
    public static LinearGradientBrush Down(Color a, Color b) { var g = new LinearGradientBrush(a, b, 90); g.Freeze(); return g; }
    public static readonly Color Widget = Rgb(0x1C1C1E), Raised = Rgb(0x2C2C2E), Text = Colors.White, Text2 = Rgb(0xA1A1A6), Text3 = Rgb(0x6E6E73),
        Separator = White(0.08), Blue = Rgb(0x0A84FF), Green = Rgb(0x30D158), Orange = Rgb(0xFF9F0A), Red = Rgb(0xFF453A), Purple = Rgb(0xBF5AF2),
        Pink = Rgb(0xFF375F), Yellow = Rgb(0xFFD60A), Claude = Rgb(0xD97757), WhatsApp = Rgb(0x25D366), Discord = Rgb(0x5865F2), Orbe = Rgb(0xFFC429);
    public static readonly string[] AccentNames = { "blue", "green", "orange", "red", "purple", "pink", "white" };
    public static Color AccentNamed(string n) => n switch { "green" => Green, "orange" => Orange, "red" => Red, "purple" => Purple, "pink" => Pink, "white" => Colors.White, _ => Blue };
}

static class Sp {
    public const double PanelInset = 12, CardPadding = 10, CardRadius = 18, RowHeight = 132, CompactSide = 50, UsageRing = 34, UsagePercent = 32, CloseTolerance = 14;
}

static class F {
    public static readonly FontFamily Family = new FontFamily("Segoe UI Variable Text, Segoe UI, Inter, Arial");
    public static readonly FontFamily Display = new FontFamily("Segoe UI Variable Display, Segoe UI, Inter, Arial");
    public static readonly FontFamily Mono = new FontFamily("Cascadia Mono, Consolas, DejaVu Sans Mono, Courier New");
    public const double Title = 13, Body = 12, Caption = 11, Micro = 9.5, Label = 10;
}

/// Ícone vetorial, igual em qualquer versão do Windows.
static partial class Icons {
    static readonly Dictionary<string, Geometry> parsed = new Dictionary<string, Geometry>();
    public static Geometry Get(string name) {
        if (parsed.TryGetValue(name, out var g)) return g;
        g = Data.TryGetValue(name, out var d) ? Geometry.Parse("F1 " + d) : Geometry.Empty;
        g.Freeze();
        return parsed[name] = g;
    }
    public static Geometry Logo(string name) {
        if (parsed.TryGetValue("logo:" + name, out var g)) return g;
        g = Geometry.Parse((name == "claude" ? "F1 " : "F0 ") + Logos[name]); g.Freeze();
        return parsed["logo:" + name] = g;
    }
    public static void Draw(DrawingContext dc, string name, Brush b, Point center, double size) {
        double k = size * 1.18 / 256;
        dc.PushTransform(new MatrixTransform(k, 0, 0, k, center.X - 128 * k, center.Y - 128 * k));
        dc.DrawGeometry(b, null, Get(name));
        dc.Pop();
    }
}

sealed class Ico : FrameworkElement {
    string name; Color color; double size; string logo;
    /// `size` é o tamanho da fonte equivalente no Mac.
    public Ico(string name, double size, Color color) { this.name = name; this.size = size; this.color = color; HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Center; }
    public static Ico Logo(string which, double side) => new Ico(null, side / 1.18, which == "claude" ? C.Claude : Colors.White) { logo = which };
    public string Name2 { get => name; set { if (name != value) { name = value; InvalidateVisual(); } } }
    public Color Color { get => color; set { if (color != value) { color = value; InvalidateVisual(); } } }
    protected override Size MeasureOverride(Size a) => new Size(size * 1.18, size * 1.18);
    protected override void OnRender(DrawingContext dc) {
        double s = size * 1.18;
        if (logo != null) {
            double k = s / 24; dc.PushTransform(new ScaleTransform(k, k)); dc.DrawGeometry(color.B(), null, Icons.Logo(logo)); dc.Pop();
        } else if (name != null) Icons.Draw(dc, name, color.B(), new Point(s / 2, s / 2), size);
    }
}

/// Fila com espaçamento e itens que esticam. É a base de quase todas as telas.
class Flex : Panel {
    public static readonly DependencyProperty GrowProperty = DependencyProperty.RegisterAttached("Grow", typeof(double), typeof(Flex), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsParentMeasure));
    public static void SetGrow(UIElement e, double v) => e.SetValue(GrowProperty, v);
    public static double GetGrow(UIElement e) => (double)e.GetValue(GrowProperty);
    public bool Vertical; public double Spacing;
    public Flex(bool vertical, double spacing, params UIElement[] children) { Vertical = vertical; Spacing = spacing; foreach (var c in children) if (c != null) Children.Add(c); }
    double Main(Size s) => Vertical ? s.Height : s.Width;
    double Cross(Size s) => Vertical ? s.Width : s.Height;
    Size Make(double main, double cross) => Vertical ? new Size(cross, main) : new Size(main, cross);
    IEnumerable<UIElement> Shown => InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed);

    protected override Size MeasureOverride(Size a) {
        var kids = Shown.ToList();
        double gaps = Math.Max(0, kids.Count - 1) * Spacing, avail = Main(a), cross = Cross(a), used = 0, maxCross = 0, grow = kids.Sum(GetGrow);
        foreach (var c in kids.Where(c => GetGrow(c) <= 0)) {
            c.Measure(Make(double.IsInfinity(avail) ? avail : Math.Max(0, avail - gaps - used), cross));
            used += Main(c.DesiredSize); maxCross = Math.Max(maxCross, Cross(c.DesiredSize));
        }
        double rest = Math.Max(0, avail - gaps - used), grown = 0;
        foreach (var c in kids.Where(c => GetGrow(c) > 0)) {
            c.Measure(Make(double.IsInfinity(avail) ? avail : rest * GetGrow(c) / grow, cross));
            grown += Main(c.DesiredSize); maxCross = Math.Max(maxCross, Cross(c.DesiredSize));
        }
        double main = used + gaps + grown;
        if (!double.IsInfinity(avail)) main = Math.Min(avail, main);
        return Make(main, double.IsInfinity(cross) ? maxCross : Math.Min(cross, maxCross));
    }
    protected override Size ArrangeOverride(Size a) {
        var kids = Shown.ToList();
        double gaps = Math.Max(0, kids.Count - 1) * Spacing, grow = kids.Sum(GetGrow);
        double fixedSum = kids.Where(c => GetGrow(c) <= 0).Sum(c => Main(c.DesiredSize));
        double rest = Math.Max(0, Main(a) - gaps - fixedSum), pos = 0;
        foreach (var c in kids) {
            double m = GetGrow(c) > 0 ? rest * GetGrow(c) / grow : Main(c.DesiredSize);
            c.Arrange(Vertical ? new Rect(0, pos, a.Width, m) : new Rect(pos, 0, m, a.Height));
            pos += m + Spacing;
        }
        return a;
    }
}

/// Atalhos para montar telas em poucas linhas.
static class U {
    public static Flex H(double spacing, params UIElement[] c) => new Flex(false, spacing, c);
    public static Flex V(double spacing, params UIElement[] c) => new Flex(true, spacing, c);
    public static T Grow<T>(this T e, double g = 1) where T : UIElement { Flex.SetGrow(e, g); return e; }
    public static T Pad<T>(this T e, double l, double t, double r, double b) where T : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }
    public static T Pad<T>(this T e, double x, double y = 0) where T : FrameworkElement { e.Margin = new Thickness(x, y, x, y); return e; }
    public static T Sized<T>(this T e, double w, double h) where T : FrameworkElement { if (w >= 0) e.Width = w; if (h >= 0) e.Height = h; return e; }
    public static T Center<T>(this T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Center; e.VerticalAlignment = VerticalAlignment.Center; return e; }
    public static T MidY<T>(this T e) where T : FrameworkElement { e.VerticalAlignment = VerticalAlignment.Center; return e; }
    public static T Left<T>(this T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Left; return e; }
    public static T Right<T>(this T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Right; return e; }
    public static T Top<T>(this T e) where T : FrameworkElement { e.VerticalAlignment = VerticalAlignment.Top; return e; }
    public static T Bottom<T>(this T e) where T : FrameworkElement { e.VerticalAlignment = VerticalAlignment.Bottom; return e; }
    public static T Tip<T>(this T e, string tip) where T : FrameworkElement { e.ToolTip = string.IsNullOrEmpty(tip) ? null : tip; System.Windows.Automation.AutomationProperties.SetName(e, tip ?? ""); return e; }
    public static T Show<T>(this T e, bool on) where T : UIElement { e.Visibility = on ? Visibility.Visible : Visibility.Collapsed; return e; }
    public static T NoHit<T>(this T e) where T : UIElement { e.IsHitTestVisible = false; return e; }
    public static T OnTap<T>(this T e, Action a) where T : FrameworkElement {
        e.MouseLeftButtonUp += (s, a2) => { a2.Handled = true; a(); }; e.Cursor = Cursors.Hand; return e;
    }
    public static FrameworkElement Space() => new FrameworkElement().Grow();
    public static FrameworkElement Gap(double w, double h) => new FrameworkElement { Width = w, Height = h };
    public static Grid Z(params UIElement[] c) { var g = new Grid(); foreach (var x in c) if (x != null) g.Children.Add(x); return g; }

    public static TextBlock Text(string s, double size, Color c, FontWeight? w = null) => new TextBlock {
        Text = s ?? "", FontSize = size, Foreground = c.B(), FontWeight = w ?? FontWeights.Normal, FontFamily = size >= 20 ? F.Display : F.Family,
        TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center
    };
    public static TextBlock Title(string s, double k = 1) => Text(s, F.Title * k, C.Text, FontWeights.SemiBold);
    public static TextBlock Body(string s, Color? c = null) => Text(s, F.Body, c ?? C.Text);
    public static TextBlock Caption(string s, Color? c = null, double k = 1) => Text(s, F.Caption * k, c ?? C.Text2);
    public static TextBlock Micro(string s, Color? c = null, double k = 1) => Text(s, F.Micro * k, c ?? C.Text2, FontWeights.Medium);
    public static TextBlock Label(string s, Color? c = null, double k = 1) => Text(s, F.Label * k, c ?? C.Text, FontWeights.SemiBold);
    public static TextBlock Digits(string s, double size, Color? c = null, FontWeight? w = null) {
        var t = Text(s, size, c ?? C.Text, w ?? FontWeights.SemiBold); Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular); return t;
    }
    public static TextBlock Wrap(this TextBlock t, int lines = 0) { t.TextWrapping = TextWrapping.Wrap; if (lines > 0) t.MaxHeight = Math.Ceiling(t.FontSize * 1.42) * lines; return t; }
    public static TextBlock Middle(this TextBlock t) { t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; return t; }

    public static Border Card(UIElement child, double radius, Brush bg, double padX = 0, double padY = 0) => new Border { CornerRadius = new CornerRadius(radius), Background = bg, Child = child, Padding = new Thickness(padX, padY, padX, padY) };
    public static Border Line(double margin = 0) => new Border { Height = 1, Background = C.Separator.B(), Margin = new Thickness(0, margin, 0, margin) };
    public static Image Pic(ImageSource s, double side) { var i = new Image { Source = s, Width = side, Height = side, Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); return i; }
    public static Border RoundPic(ImageSource s, double side, double radius) => new Border {
        Width = side, Height = side, CornerRadius = new CornerRadius(radius), Background = s == null ? (Brush)C.Raised.B() : new ImageBrush(s) { Stretch = Stretch.UniformToFill }
    };
    public static ScrollViewer Scroll(UIElement c, bool horizontal = false) => new ScrollViewer {
        Content = c, Focusable = false, PanningMode = horizontal ? PanningMode.HorizontalOnly : PanningMode.VerticalOnly,
        VerticalScrollBarVisibility = horizontal ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = horizontal ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Disabled
    };

    /// Campo de texto sem moldura, com dica.
    public static Grid Field(TextBox box, string hint, double size = F.Caption, Color? color = null) {
        box.FontSize = size; box.Background = Brushes.Transparent; box.BorderThickness = new Thickness(0); box.Foreground = (color ?? C.Text).B();
        box.CaretBrush = Brushes.White; box.FontFamily = F.Family; box.Padding = new Thickness(0); box.VerticalContentAlignment = VerticalAlignment.Center;
        box.SelectionBrush = App.Settings.AccentFill.B();
        var h = Text(hint, size, C.Text3).NoHit().Pad(2, 0);
        if (box.AcceptsReturn) h.VerticalAlignment = VerticalAlignment.Top;
        if (box.AcceptsReturn) box.VerticalContentAlignment = VerticalAlignment.Top;
        void upd() => h.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
        box.TextChanged += (s, e) => upd(); upd();
        System.Windows.Automation.AutomationProperties.SetName(box, hint);
        return Z(h, box);
    }

    public static ContextMenu Menu(params object[] items) {
        var m = new ContextMenu();
        foreach (var i in items) {
            if (i == null) continue;
            if (i is string) m.Items.Add(new Separator()); else m.Items.Add(i);
        }
        return m;
    }
    public static MenuItem Item(string title, Action a, bool check = false, bool enabled = true, string icon = null) {
        var m = new MenuItem { Header = title, IsChecked = check, IsEnabled = enabled };
        if (icon != null) m.Icon = new Ico(icon, 12, C.Text2);
        m.Click += (s, e) => a(); return m;
    }
    public static MenuItem Sub(string title, IEnumerable<MenuItem> items) { var m = new MenuItem { Header = title }; foreach (var i in items) m.Items.Add(i); return m; }
    public static void Popup(this ContextMenu m, FrameworkElement at) { m.PlacementTarget = at; m.Placement = PlacementMode.Bottom; m.IsOpen = true; }
}

/// Botão com encolhida ao apertar e realce ao passar o mouse.
class Press : Border {
    readonly ScaleTransform scale = new ScaleTransform(1, 1);
    readonly double pressed; readonly Spring spring;
    public Action Click; public Action<bool> Hovering;
    public Press(UIElement child, Action click, double pressed = 0.9) {
        Child = child; Click = click; this.pressed = pressed; Background = Brushes.Transparent; Cursor = Cursors.Hand;
        RenderTransform = scale; RenderTransformOrigin = new Point(0.5, 0.5);
        spring = new Spring(1, v => { scale.ScaleX = scale.ScaleY = v; });
        VerticalAlignment = VerticalAlignment.Center;
    }
    bool down;
    protected override void OnMouseEnter(MouseEventArgs e) { Hovering?.Invoke(true); }
    protected override void OnMouseLeave(MouseEventArgs e) { Hovering?.Invoke(false); Up(); }
    void Up() { if (down) { down = false; Opacity = 1; spring.To(1, 0.18, 0.7); } }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { if (!IsEnabled) return; down = true; Opacity = 0.75; spring.To(pressed, 0.18, 0.7); e.Handled = true; }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!down) return; Up(); e.Handled = true; Click?.Invoke(); }
}

sealed class IconButton : Press {
    readonly Ico ico; bool active, hover;
    public IconButton(string symbol, double size, Action a, string help = "", double diameter = 24, Color? tint = null) : base(null, a) {
        ico = new Ico(symbol, size, tint ?? C.Text); Child = ico; Width = Height = diameter; CornerRadius = new CornerRadius(diameter / 2);
        Hovering = h => { hover = h; Paint(); }; this.Tip(help);
    }
    public string Symbol { set => ico.Name2 = value; }
    public Color Tint { set => ico.Color = value; }
    public bool Active { set { active = value; Paint(); } }
    void Paint() => Background = C.White(active ? 0.18 : hover ? 0.12 : 0.001).B();
}

sealed class Pill : Press {
    readonly TextBlock label; readonly Ico ico; Color tint; bool hover;
    public Pill(string title, Action a, Color? tint = null, string symbol = null, Color? fore = null) : base(null, a, 0.95) {
        this.tint = tint ?? C.White(0.14); label = U.Label(title, fore);
        if (symbol != null) ico = new Ico(symbol, 10, fore ?? C.Text);
        Child = U.H(4, ico, label); Padding = new Thickness(10, 0, 10, 0); Height = 22; CornerRadius = new CornerRadius(11);
        Hovering = h => { hover = h; Paint(); }; Paint();
        System.Windows.Automation.AutomationProperties.SetName(this, title);
    }
    public string Text { set => label.Text = value; }
    public string Symbol { set { if (ico != null) ico.Name2 = value; } }
    public Color Tint { set { tint = value; Paint(); } }
    void Paint() {
        var c = tint;
        if (hover) c = c.A < 255 ? Color.FromArgb((byte)Math.Min(255, c.A + 22), c.R, c.G, c.B) : Color.FromRgb((byte)Math.Min(255, c.R + 18), (byte)Math.Min(255, c.G + 18), (byte)Math.Min(255, c.B + 18));
        Background = c.B();
    }
}

/// Botão em cápsula do cartão do Discord e parecidos.
sealed class ControlButton : Press {
    public readonly Ico Icon;
    public ControlButton(string symbol, Action a, string help, Color? tint = null) : base(null, a, 0.88) {
        Child = Icon = new Ico(symbol, 12, tint ?? C.Text); Width = 30; Height = 26; CornerRadius = new CornerRadius(13); BorderThickness = new Thickness(0.5);
        Hovering = Paint; Paint(false); this.Tip(help);
    }
    void Paint(bool h) { Background = C.White(h ? 0.2 : 0.1).B(); BorderBrush = C.White(h ? 0.18 : 0.06).B(); }
}

/// Medidor circular.
sealed class Ring : FrameworkElement {
    double value; Color tint; readonly double line; readonly Spring spring;
    public Ring(double diameter, double lineWidth, Color tint, double value = 0) {
        Width = Height = diameter; line = lineWidth; this.tint = tint; this.value = value;
        spring = new Spring(value, v => { this.value = v; InvalidateVisual(); }); HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Center;
    }
    public void Set(double v, Color c, bool now = false) { if (c != tint) { tint = c; InvalidateVisual(); } v = Math.Max(0, Math.Min(1, v)); if (now || Motion.Still || !IsVisible) spring.Snap(v); else spring.To(v, 0.35, 1); }
    protected override void OnRender(DrawingContext dc) {
        double r = (Math.Min(ActualWidth, ActualHeight) - line) / 2; if (r <= 0) return;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        dc.DrawEllipse(null, new Pen(C.White(0.12).B(), line), c, r, r);
        if (value <= 0.001 || tint.A == 0) return;
        var pen = new Pen(tint.B(), line) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (value >= 0.999) { dc.DrawEllipse(null, pen, c, r, r); return; }
        dc.DrawGeometry(null, pen, Shapes.Arc(c, r, -90, -90 + 360 * value));
    }
}

sealed class Bar : FrameworkElement {
    double value; Color tint; readonly Spring spring;
    public Bar(double height, Color tint, double value = 0) { Height = height; this.tint = tint; this.value = value; spring = new Spring(value, v => { this.value = v; InvalidateVisual(); }); VerticalAlignment = VerticalAlignment.Center; }
    public void Set(double v, Color c, bool now = false) { if (c != tint) { tint = c; InvalidateVisual(); } v = Math.Max(0, Math.Min(1, v)); if (now || Motion.Still || !IsVisible) spring.Snap(v); else spring.To(v, 0.35, 1); }
    protected override void OnRender(DrawingContext dc) {
        double h = ActualHeight, r = h / 2;
        dc.DrawRoundedRectangle(C.White(0.12).B(), null, new Rect(0, 0, ActualWidth, h), r, r);
        if (tint.A > 0) dc.DrawRoundedRectangle(tint.B(), null, new Rect(0, 0, Math.Max(h, ActualWidth * value), h), r, r);
    }
}

static class Shapes {
    public static Geometry Arc(Point c, double r, double from, double to) {
        Point At(double a) => new Point(c.X + r * Math.Cos(a * Math.PI / 180), c.Y + r * Math.Sin(a * Math.PI / 180));
        var g = new StreamGeometry();
        using (var x = g.Open()) { x.BeginFigure(At(from), false, false); x.ArcTo(At(to), new Size(r, r), 0, Math.Abs(to - from) > 180, to > from ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, true); }
        g.Freeze(); return g;
    }
    public static Pen Pen(Color c, double w, bool round = true) { var p = new Pen(c.B(), w); if (round) { p.StartLineCap = p.EndLineCap = PenLineCap.Round; p.LineJoin = PenLineJoin.Round; } p.Freeze(); return p; }
    public static FormattedText Text(string s, double size, Color c, FontWeight w, FontFamily f = null) =>
        new FormattedText(s, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(f ?? F.Family, FontStyles.Normal, w, FontStretches.Normal), size, c.B(), 1.25);
}

/// Barrinhas que se mexem enquanto a música toca.
sealed class PlaybackBars : FrameworkElement {
    readonly int count; readonly double height; bool playing; Color tint; System.Windows.Threading.DispatcherTimer timer;
    public PlaybackBars(bool playing, Color tint, int count = 4, double height = 12) {
        this.count = count; this.height = height; this.tint = tint; this.playing = playing; Width = count * 2.5 + (count - 1) * 2; Height = height;
        VerticalAlignment = VerticalAlignment.Center; IsVisibleChanged += (s, e) => Sync(); Unloaded += (s, e) => { timer?.Stop(); timer = null; }; Loaded += (s, e) => Sync();
    }
    public Color Color { set { if (tint != value) { tint = value; InvalidateVisual(); } } }
    public bool Playing { set { if (playing != value) { playing = value; Sync(); InvalidateVisual(); } } }
    void Sync() {
        bool run = playing && IsVisible && IsLoaded;
        if (run && timer == null) timer = Ui.Every(0.1, InvalidateVisual); else if (!run && timer != null) { timer.Stop(); timer = null; }
    }
    protected override void OnRender(DrawingContext dc) {
        double t = Environment.TickCount / 1000.0;
        for (int i = 0; i < count; i++) {
            double level = playing ? 0.35 + 0.65 * Math.Abs(Math.Sin(t * (3.1 + i * 0.9) + i * 1.7)) : 0.22, h = Math.Max(2.5, height * level);
            dc.DrawRoundedRectangle(tint.B(), null, new Rect(i * 4.5, (height - h) / 2, 2.5, h), 1.25, 1.25);
        }
    }
}

/// Ponto que pulsa devagar.
sealed class PulseDot : FrameworkElement {
    readonly Color color; readonly double size;
    public PulseDot(Color color, double size = 7) {
        this.color = color; this.size = size; Width = Height = size; VerticalAlignment = VerticalAlignment.Center;
        IsVisibleChanged += (s, e) => {
            if (!IsVisible || Motion.Still) { BeginAnimation(OpacityProperty, null); return; }
            var a = new System.Windows.Media.Animation.DoubleAnimation(0.35, 1, TimeSpan.FromSeconds(0.85)) { AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever, EasingFunction = new System.Windows.Media.Animation.SineEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut } };
            System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(a, 15);
            BeginAnimation(OpacityProperty, a);
        };
    }
    protected override void OnRender(DrawingContext dc) => dc.DrawEllipse(color.B(), null, new Point(size / 2, size / 2), size / 2, size / 2);
}

/// Texto que anda de lado quando não cabe.
sealed class Marquee : Border {
    readonly TextBlock text; readonly TranslateTransform move = new TranslateTransform(); double lastOver = -1;
    public Marquee(TextBlock t) {
        text = t; t.TextTrimming = TextTrimming.None; t.RenderTransform = move; ClipToBounds = true; t.HorizontalAlignment = HorizontalAlignment.Left;
        var c = new Canvas { Height = Math.Ceiling(t.FontSize * 1.4) }; c.Children.Add(t); Child = c;
        SizeChanged += (s, e) => Restart(); t.SizeChanged += (s, e) => Restart(); IsVisibleChanged += (s, e) => { lastOver = -1; Restart(); };
    }
    public string Text { set { if (text.Text != value) { text.Text = value ?? ""; lastOver = -1; Restart(); } } }
    void Restart() {
        double over = Math.Max(0, text.ActualWidth - ActualWidth);
        if (Math.Abs(over - lastOver) < 0.5) return;
        lastOver = over; move.BeginAnimation(TranslateTransform.XProperty, null);
        if (over <= 1 || !IsVisible || Motion.Still) return;
        double d = over / 28 + 0.4;
        var a = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever, AutoReverse = true };
        a.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(0, TimeSpan.FromSeconds(1.4)));
        a.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(-over, TimeSpan.FromSeconds(1.4 + d)));
        System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(a, 30);
        move.BeginAnimation(TranslateTransform.XProperty, a);
    }
}

/// Três pontinhos que se alternam.
sealed class Dots : FrameworkElement {
    readonly double side; readonly Color on; System.Windows.Threading.DispatcherTimer timer; int step;
    public Dots(double side, Color on, double every = 0.5) {
        this.side = side; this.on = on; Width = side * 3 + 6; Height = side; VerticalAlignment = VerticalAlignment.Center;
        IsVisibleChanged += (s, e) => { timer?.Stop(); timer = IsVisible ? Ui.Every(every, () => { step++; InvalidateVisual(); }) : null; };
        Unloaded += (s, e) => { timer?.Stop(); timer = null; };
    }
    protected override void OnRender(DrawingContext dc) {
        for (int i = 0; i < 3; i++) dc.DrawEllipse((i == step % 3 ? on : C.White(0.3)).B(), null, new Point(side / 2 + i * (side + 3), side / 2), side / 2, side / 2);
    }
}

static class Blocks {
    public static FrameworkElement Empty(string symbol, string text, string action = null, Action a = null) =>
        U.V(6, new Ico(symbol, 18, C.Text3), U.Caption(text).Wrap(3).Middle(), action == null ? null : new Pill(action, a).Center()).Center();

    /// Linha de "conectar": ícone, título, explicação e botão.
    public static FrameworkElement Connect(ImageSource icon, string symbol, string title, string sub, string action = null, Action a = null) =>
        U.H(9, icon != null ? U.Pic(icon, 30) : (UIElement)U.Card(new Ico(symbol, 13, C.Text2), 8, C.White(0.08).B()).Sized(30, 30),
            U.V(1, U.Title(title, 0.95), U.Caption(sub, null, 0.95)).MidY().Grow(), action == null ? null : new Pill(action, a)).MidY();

    public static Border Glow(Color color, double strength) => new Border {
        Margin = new Thickness(-Sp.CardPadding), IsHitTestVisible = false, CornerRadius = new CornerRadius(Sp.CardRadius - 0.5),
        Background = new RadialGradientBrush(new GradientStopCollection { new GradientStop(color.Fade(strength), 0), new GradientStop(color.Fade(0), 1) }) { MappingMode = BrushMappingMode.Absolute, Center = new Point(0, 0), GradientOrigin = new Point(0, 0), RadiusX = 150, RadiusY = 150 }
    };
}

/// Tela de um widget: escuta os serviços só enquanto o painel está aberto.
abstract class View : Grid {
    readonly List<Observable> watched = new List<Observable>();
    bool live, pending;
    protected View() { Loaded += (s, e) => SetLive(IsVisible); Unloaded += (s, e) => SetLive(false); IsVisibleChanged += (s, e) => SetLive(IsVisible && IsLoaded); }
    protected void Watch(params Observable[] o) => watched.AddRange(o);
    protected bool Live => live;
    void SetLive(bool on) {
        if (on == live) return;
        live = on;
        foreach (var w in watched) if (on) w.Changed += Poke; else w.Changed -= Poke;
        if (on) { Shown(); Safe(); } else Hidden();
    }
    void Poke() {
        if (pending) return;
        pending = true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render, (Action)(() => { pending = false; if (live) Safe(); }));
    }
    void Safe() { try { Refresh(); } catch (Exception e) { Log.Error(GetType().Name, e); } }
    protected virtual void Refresh() { }
    protected virtual void Shown() { }
    protected virtual void Hidden() { }
    protected void Fill(params UIElement[] c) { Children.Clear(); foreach (var x in c) if (x != null) Children.Add(x); }
}
