using System.Runtime.InteropServices;
using System.Windows.Media.Animation;

namespace WinOrbe;

enum OrbeMood { idle, happy, busy, dancing, sleepy, hot }
enum OrbeEyes { normal, happy, shut, heavy, wired }
enum OrbeAccessory { none, phones, glasses, hoodie, hardHat, magnifier }
enum OrbeSign { none, moon, work, heart, zzz }
enum OrbeLook { original, dj, dev, backend, devops, qa }
enum OrbeMode { none, dnd, work, personal, sleep }

static class Looks {
    public static readonly OrbeLook[] All = (OrbeLook[])Enum.GetValues(typeof(OrbeLook));
    public static string Title(this OrbeLook l) => l switch { OrbeLook.original => "Original", OrbeLook.dj => "DJ", OrbeLook.dev => "Dev", OrbeLook.backend => "Backend", OrbeLook.devops => "DevOps", _ => "QA" };
    public static string Title(this OrbeMode m) => m switch { OrbeMode.none => "Sem foco", OrbeMode.dnd => "Não perturbe", OrbeMode.work => "Trabalho", OrbeMode.personal => "Pessoal", _ => "Repouso" };
    public static Color Color(this OrbeLook l) => l switch { OrbeLook.original => C.Orbe, OrbeLook.dj => C.Rgb(0xBF5AF2), OrbeLook.dev => C.Rgb(0x30D158), OrbeLook.backend => C.Rgb(0x5B6478), OrbeLook.devops => C.Rgb(0x4C9DFF), _ => C.Rgb(0xFF7AA2) };
    public static OrbeAccessory Accessory(this OrbeLook l) => l switch { OrbeLook.original => OrbeAccessory.none, OrbeLook.dj => OrbeAccessory.phones, OrbeLook.dev => OrbeAccessory.glasses, OrbeLook.backend => OrbeAccessory.hoodie, OrbeLook.devops => OrbeAccessory.hardHat, _ => OrbeAccessory.magnifier };
    public static readonly (string, int)[] Palette = { ("Amarelo", 0xFFC429), ("Rosa", 0xFF5470), ("Azul", 0x4C9DFF), ("Verde", 0x30D158), ("Roxo", 0xBF5AF2), ("Branco", 0xF2F2F4) };
}

struct OrbeStyle {
    public Color Color; public OrbeEyes? Eyes; public OrbeAccessory Accessory; public OrbeSign Sign; public bool Coffee;
    public static OrbeStyle Make(OrbeLook look, int hex, OrbeMode mode, OrbeMood mood) {
        var s = new OrbeStyle { Color = hex == 0 ? look.Color() : C.Rgb(hex), Accessory = look.Accessory(), Eyes = look == OrbeLook.dj && mood == OrbeMood.idle ? OrbeEyes.happy : (OrbeEyes?)null };
        switch (mode) {
            case OrbeMode.dnd: s.Eyes = look == OrbeLook.dev ? OrbeEyes.heavy : OrbeEyes.shut; s.Sign = OrbeSign.moon; break;
            case OrbeMode.work: s.Sign = OrbeSign.work; if (look == OrbeLook.backend) s.Coffee = true; if (look == OrbeLook.dev) { s.Eyes = OrbeEyes.wired; s.Coffee = true; } break;
            case OrbeMode.personal: s.Eyes = OrbeEyes.happy; s.Sign = OrbeSign.heart; break;
            case OrbeMode.sleep: s.Color = C.Rgb(0x4C9DFF); s.Accessory = OrbeAccessory.none; s.Eyes = OrbeEyes.shut; s.Sign = OrbeSign.zzz; break;
        }
        return s;
    }
    public static OrbeStyle Plain(Color c) => new OrbeStyle { Color = c };
    public static OrbeStyle Current(OrbeMood mood) => Make(App.Settings.OrbeLook, App.Settings.OrbeColor, App.Orbe.Mode, mood);
}

/// Como o Orbe está se sentindo e em que modo ele está.
sealed class OrbeState : Observable {
    public bool Cheering { get; private set; }
    public bool Asleep { get; private set; }
    /// Foco ligado no Windows; nulo quando o Windows não informa.
    public OrbeMode? SystemFocus { get; private set; }
    Delay calm;
    public OrbeMode Mode {
        get {
            if (Asleep) return OrbeMode.sleep;
            if (Enum.TryParse<OrbeMode>(App.Settings.OrbeModeRaw, out var m)) return m;
            return SystemFocus ?? OrbeMode.none;
        }
    }
    public void Cheer(double seconds = 6) {
        calm?.Cancel(); Cheering = true; Raise();
        calm = Ui.After(seconds, () => { Cheering = false; Raise(); });
    }
    /// Chamado a cada 2 segundos pelo relógio lento.
    public void Tick() {
        bool idle = Native.IdleSeconds() >= 120;
        var focus = ReadFocus();
        if (idle != Asleep || focus != SystemFocus) { Asleep = idle; SystemFocus = focus; Raise(); }
    }

    [DllImport("ntdll.dll")] static extern int NtQueryWnfStateData(ref ulong name, IntPtr type, IntPtr scope, out uint stamp, byte[] buf, ref uint size);
    static bool broken;
    /// "Não incomodar" (Windows 11) ou "Assistente de foco" (Windows 10).
    static OrbeMode? ReadFocus() {
        if (broken) return null;
        try {
            ulong id = 0x0D83063EA3BF1C75; var buf = new byte[4]; uint n = 4;
            if (NtQueryWnfStateData(ref id, IntPtr.Zero, IntPtr.Zero, out _, buf, ref n) != 0) return null;
            int v = BitConverter.ToInt32(buf, 0);
            return v == 1 || v == 2 ? OrbeMode.dnd : OrbeMode.none;
        } catch { broken = true; return null; }
    }
}

/// Desenho do Orbe, feito em vetores numa grade de 100 unidades de largura.
sealed class OrbeFigure : FrameworkElement {
    readonly double w;
    OrbeStyle style; OrbeMood mood; Point look; double blink = 1, stretch, stride;
    public OrbeFigure(double width, OrbeStyle style, OrbeMood mood = OrbeMood.idle) {
        w = width; this.style = style; this.mood = mood; Width = width; Height = width * 0.93; HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Center;
    }
    public OrbeStyle Style2 { set { style = value; InvalidateVisual(); } }
    public OrbeMood Mood { get => mood; set { if (mood != value) { mood = value; InvalidateVisual(); } } }
    public Point LookAt { get => look; set { if (look != value) { look = value; InvalidateVisual(); } } }
    public double Stretch { set { if (stretch != value) { stretch = value; InvalidateVisual(); } } }
    public double Stride { set { if (stride != value) { stride = value; InvalidateVisual(); } } }

    public static readonly DependencyProperty LidProperty = DependencyProperty.Register("Lid", typeof(double), typeof(OrbeFigure), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((OrbeFigure)d).blink = (double)e.NewValue));
    public void Blink() {
        var a = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        a.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.Zero));
        a.KeyFrames.Add(new LinearDoubleKeyFrame(0.1, TimeSpan.FromSeconds(0.07)));
        a.KeyFrames.Add(new LinearDoubleKeyFrame(0.1, TimeSpan.FromSeconds(0.11)));
        a.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromSeconds(0.23)));
        BeginAnimation(LidProperty, a);
    }

    static Geometry Body(Rect r) {
        double t = r.Width * 0.15, b = Math.Min(r.Width * 0.44, r.Height * 0.62);
        var g = new StreamGeometry();
        using (var x = g.Open()) {
            x.BeginFigure(new Point(r.Left + t, r.Top), true, true);
            x.LineTo(new Point(r.Right - t, r.Top), false, false); x.ArcTo(new Point(r.Right, r.Top + t), new Size(t, t), 0, false, SweepDirection.Clockwise, false, false);
            x.LineTo(new Point(r.Right, r.Bottom - b), false, false); x.ArcTo(new Point(r.Right - b, r.Bottom), new Size(b, b), 0, false, SweepDirection.Clockwise, false, false);
            x.LineTo(new Point(r.Left + b, r.Bottom), false, false); x.ArcTo(new Point(r.Left, r.Bottom - b), new Size(b, b), 0, false, SweepDirection.Clockwise, false, false);
            x.LineTo(new Point(r.Left, r.Top + t), false, false); x.ArcTo(new Point(r.Left + t, r.Top), new Size(t, t), 0, false, SweepDirection.Clockwise, false, false);
        }
        g.Freeze(); return g;
    }

    protected override void OnRender(DrawingContext dc) {
        dc.PushTransform(new ScaleTransform(w / 100, w / 100));
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 100, 93));
        var fill = style.Color.B();
        double bw = 100 * (1 - 0.1 * stretch), bh = 82 + 34 * stretch;
        // Pés
        for (int i = 0; i < 2; i++) {
            double s = i == 0 ? stride : -stride;
            dc.DrawRoundedRectangle(fill, null, new Rect(25 + i * 32 + s * 6, bh - 4 - Math.Max(0, s) * 7, 18, 15), 7.5, 7.5);
        }
        dc.DrawGeometry(fill, null, Body(new Rect((100 - bw) / 2, 0, bw, bh)));
        Eye(dc, 50 - 3.5 - 36 + look.X * 5, 20 + look.Y * 4);
        Eye(dc, 50 + 3.5 + look.X * 5, 20 + look.Y * 4);
        Extras(dc);
        if (style.Sign == OrbeSign.none) {
            if (mood == OrbeMood.sleepy) dc.DrawText(Shapes.Text("z", 34, C.White(0.85), FontWeights.ExtraBold), new Point(103, -26));
            else if (mood == OrbeMood.hot) Icons.Draw(dc, "drop.fill", C.Rgb(0x6FD3FF).B(), new Point(108, 18), 26);
        }
        dc.Pop();
    }

    void Eye(DrawingContext dc, double x, double y) {
        const double s = 36; var forced = style.Eyes; bool blinking = blink < 0.999;
        double k = forced == OrbeEyes.shut ? 1 : blinking ? blink : forced == OrbeEyes.heavy ? 0.45 : forced != null ? 1 : mood == OrbeMood.busy ? 0.62 : mood == OrbeMood.sleepy ? 0.36 : 1;
        dc.PushTransform(new MatrixTransform(1, 0, 0, k, x, y + s / 2 * (1 - k)));
        var c = new Point(s / 2, s / 2);
        if (forced == OrbeEyes.shut) dc.DrawGeometry(null, Shapes.Pen(Colors.Black, s * 0.18), Shapes.Arc(new Point(s / 2, s * 0.3), s * 0.36, 30, 150));
        else if (forced == OrbeEyes.wired) { dc.DrawEllipse(Brushes.White, null, c, s / 2, s / 2); dc.DrawEllipse(Brushes.Black, null, c, s * 0.14, s * 0.14); }
        else if ((forced == OrbeEyes.happy || mood == OrbeMood.happy) && !blinking) dc.DrawGeometry(null, Shapes.Pen(Colors.Black, s * 0.2), Shapes.Arc(new Point(s / 2, s * 0.68), s * 0.36, 200, 340));
        else { dc.DrawEllipse(Brushes.White, null, c, s / 2, s / 2); dc.DrawEllipse(Brushes.Black, null, new Point(s / 2 + look.X * s * 0.2, s / 2 + look.Y * s * 0.2), s * 0.26, s * 0.26); }
        dc.Pop();
    }

    static Geometry Curve(string d) { var g = Geometry.Parse(d); g.Freeze(); return g; }
    static readonly Geometry Band = Curve("M2,34 C-4,-24 104,-24 98,34"), Hood = Curve("M0,15 Q0,0 15,0 L85,0 Q100,0 100,15 L100,46 C96,18 78,9 50,9 C22,9 4,18 0,46 Z"),
        Strings = Curve("M40,56 L40,68 M60,56 L60,68"), Helmet = Curve("M16,17 C16,-18 84,-18 84,17 Z"), Handle = Curve("M87,54 L106,73");

    void Extras(DrawingContext dc) {
        switch (style.Accessory) {
            case OrbeAccessory.phones:
                dc.DrawGeometry(null, Shapes.Pen(C.Rgb(0xD8D8DC), 6, false), Band);
                dc.DrawRoundedRectangle(Brushes.White, null, new Rect(-9, 24, 16, 30), 8, 8); dc.DrawRoundedRectangle(Brushes.White, null, new Rect(93, 24, 16, 30), 8, 8); break;
            case OrbeAccessory.glasses:
                var p = Shapes.Pen(C.Rgb(0x141414), 3.5, false);
                dc.DrawRoundedRectangle(null, p, new Rect(8, 22, 40, 32), 10, 10); dc.DrawRoundedRectangle(null, p, new Rect(52, 22, 40, 32), 10, 10); dc.DrawLine(p, new Point(48, 34), new Point(52, 34)); break;
            case OrbeAccessory.hoodie:
                dc.DrawGeometry(C.Rgb(0x2B3040).B(), null, Hood); dc.DrawGeometry(null, Shapes.Pen(C.Rgb(0xC9CED8), 2.5), Strings);
                dc.DrawRoundedRectangle(C.Rgb(0x111318).B(), null, new Rect(31, 66, 38, 14), 4, 4);
                var t = Shapes.Text(">_ api", 10, C.Rgb(0x30D158), FontWeights.Bold, F.Mono); dc.DrawText(t, new Point(50 - t.Width / 2, 73 - t.Height / 2)); break;
            case OrbeAccessory.hardHat:
                dc.DrawGeometry(C.Rgb(0xFF9F0A).B(), null, Helmet); dc.DrawRoundedRectangle(C.Rgb(0xE8860A).B(), null, new Rect(7, 13, 86, 7), 3.5, 3.5);
                dc.DrawRoundedRectangle(C.Rgb(0xFFB84D).B(), null, new Rect(44, -10, 12, 25), 4, 4); Icons.Draw(dc, "infinity", Brushes.White, new Point(50, 68), 28); break;
            case OrbeAccessory.magnifier:
                var dark = C.Rgb(0x20242E); dc.DrawEllipse(C.Rgb(0x9FD8FF, 0.22).B(), Shapes.Pen(dark, 5, false), new Point(71.5, 38), 22, 22);
                dc.DrawGeometry(null, Shapes.Pen(dark, 8), Handle); Icons.Draw(dc, "ladybug.fill", dark.B(), new Point(22, 66), 18); break;
        }
        if (style.Coffee) Icons.Draw(dc, "cup.and.saucer.fill", C.Rgb(0xF5F1E8).B(), new Point(88, 72), 34);
        switch (style.Sign) {
            case OrbeSign.moon: Badge(dc, "moon.fill", C.Rgb(0x5E5CE6)); break;
            case OrbeSign.work: Badge(dc, "briefcase.fill", C.Rgb(0x8A5A2B)); break;
            case OrbeSign.heart: Badge(dc, "heart.fill", C.Rgb(0xFF375F)); break;
            case OrbeSign.zzz: var z = Shapes.Text("zz", 30, C.Rgb(0x8FC0FF), FontWeights.ExtraBold); dc.DrawText(z, new Point(92 - z.Width / 2, -z.Height / 2)); break;
        }
    }
    static void Badge(DrawingContext dc, string icon, Color c) { dc.DrawEllipse(c.B(), null, new Point(94, 0), 14, 14); Icons.Draw(dc, icon, Brushes.White, new Point(94, 0), 15); }
}

/// Orbe com o visual escolhido nas configurações, que se atualiza sozinho.
class StyledOrbe : View {
    public readonly OrbeFigure Figure; protected OrbeMood mood;
    readonly bool blinks; Delay next; static readonly Random rnd = new Random();
    public StyledOrbe(double width, bool blinks = true) {
        Figure = new OrbeFigure(width, OrbeStyle.Current(OrbeMood.idle)); this.blinks = blinks; Children.Add(Figure); Watch(App.Settings, App.Orbe);
    }
    protected override void Refresh() { Figure.Mood = mood; Figure.Style2 = OrbeStyle.Current(mood); }
    public OrbeMood Mood { get => mood; set { mood = value; Refresh(); } }
    protected override void Shown() => Schedule();
    protected override void Hidden() { next?.Cancel(); }
    void Schedule() {
        next?.Cancel();
        if (!blinks || Motion.Still) return;
        // Fechado, ele pisca menos para quase não gastar.
        double wait = App.Manager?.IsOpen == true ? 2.2 + rnd.NextDouble() * 2.6 : 5 + rnd.NextDouble() * 7;
        next = Ui.After(wait, () => { if (App.Orbe.Mode != OrbeMode.sleep) Figure.Blink(); Schedule(); });
    }
}

/// Orbe que aparece nos avisos, às vezes com um copo.
sealed class OrbeBadge : Grid {
    public OrbeBadge(OrbeMood mood = OrbeMood.happy, string cup = null) {
        Width = 38; Height = 36; VerticalAlignment = VerticalAlignment.Center;
        var fig = new OrbeFigure(30, OrbeStyle.Plain(C.Orbe), mood).Bottom(); var move = new TranslateTransform(); fig.RenderTransform = move; Children.Add(fig);
        RotateTransform tilt = null;
        if (cup != null) {
            var c = new Cup(15, cup == "coffee"); tilt = new RotateTransform(0); c.RenderTransform = new TransformGroup { Children = { tilt, new TranslateTransform(6, 1) } }; c.RenderTransformOrigin = new Point(0.5, 1);
            c.HorizontalAlignment = HorizontalAlignment.Right; c.VerticalAlignment = VerticalAlignment.Bottom; Children.Add(c);
        }
        Loaded += (s, e) => {
            if (Motion.Still) return;
            var hop = new Spring(0, v => { move.Y = -4 * v; if (tilt != null) tilt.Angle = -14 * v; });
            for (int i = 0; i < 2; i++) { Ui.After(0.01 + i * 0.7, () => hop.To(1, 0.2, 0.55)); Ui.After(0.29 + i * 0.7, () => hop.To(0, 0.3, 0.45)); }
            Ui.After(1.45, fig.Blink);
        };
    }
}

sealed class Cup : FrameworkElement {
    readonly double s; readonly bool coffee;
    public Cup(double size, bool coffee) { s = size; this.coffee = coffee; Width = size * 0.82; Height = size; }
    protected override void OnRender(DrawingContext dc) {
        double w = s * 0.82; var g = new StreamGeometry();
        using (var x = g.Open()) { x.BeginFigure(new Point(0, 0), true, true); x.PolyLineTo(new[] { new Point(w, 0), new Point(w * 0.84, s), new Point(w * 0.16, s) }, true, true); }
        dc.DrawGeometry(C.White(0.18).B(), null, g);
        dc.PushClip(new RectangleGeometry(new Rect(0, s * 0.38, w, s * 0.62))); dc.DrawGeometry((coffee ? C.Rgb(0x8A5A3B) : C.Rgb(0x4FC3F7)).B(), null, g); dc.Pop();
        dc.DrawGeometry(null, Shapes.Pen(Colors.White, Math.Max(1, s * 0.09)), g);
    }
}

/// O Orbe do canto do painel: segue o cursor, pula, pisca e dança.
sealed class OrbeCorner : Grid {
    readonly StyledOrbe orbe = new StyledOrbe(25);
    readonly RotateTransform tilt = new RotateTransform(), spin = new RotateTransform(); readonly ScaleTransform squash = new ScaleTransform(1, 1); readonly TranslateTransform move = new TranslateTransform();
    readonly Spring hop, bounce, turn, gazeX, gazeY; double side = 1; bool open, sampling, hopping; int steps; System.Windows.Threading.DispatcherTimer dance; double squashK, hopK;

    public OrbeCorner() {
        Width = 34; Height = 30; Background = Brushes.Transparent; Cursor = Cursors.Hand; VerticalAlignment = VerticalAlignment.Center;
        orbe.RenderTransformOrigin = new Point(0.5, 1); orbe.VerticalAlignment = VerticalAlignment.Center;
        orbe.RenderTransform = new TransformGroup { Children = { squash, tilt, move } }; Children.Add(orbe);
        RenderTransformOrigin = new Point(0.5, 0.5); RenderTransform = spin;
        hop = new Spring(0, Place); bounce = new Spring(0, Place); turn = new Spring(0, v => spin.Angle = v);
        gazeX = new Spring(0, v => orbe.Figure.LookAt = new Point(v, orbe.Figure.LookAt.Y)); gazeY = new Spring(0, v => orbe.Figure.LookAt = new Point(orbe.Figure.LookAt.X, v));
        MouseLeftButtonUp += (s, e) => { e.Handled = true; Jump(); App.ShowWelcome(); };
        App.Orbe.Changed += Sync; App.Music.Changed += Sync; App.Agents.Changed += Sync; App.System.Changed += Sync; App.Settings.Changed += Sync;
        App.Rhythm.Beat += () => { if (Dancing && App.Rhythm.Bpm > 40) Step(60 / App.Rhythm.Bpm); };
        ToolTipOpening += (s, e) => ToolTip = Tip; ToolTip = "Oi, eu sou o Orbe";
    }
    void Place(double _) { move.Y = -5 * hop.Value - hopK * bounce.Value; squash.ScaleY = 1 + squashK * bounce.Value; squash.ScaleX = 1 - squashK * 0.6 * bounce.Value; }

    OrbeMood Mood {
        get {
            if (hopping || App.Orbe.Cheering) return OrbeMood.happy;
            if (App.Settings.DanceToMusic && App.Music.Playing) return OrbeMood.dancing;
            var s = App.Agents.Sessions.OrderByDescending(x => x.Updated).FirstOrDefault();
            if (s != null) { if (s.Status == AgentStatus.done && (DateTime.Now - s.Updated).TotalSeconds < 90) return OrbeMood.happy; if (s.Active) return OrbeMood.busy; }
            if (App.Settings.OrbeMoods) {
                if (App.System.Cpu >= 0.85) return OrbeMood.hot;
                var b = App.System.Battery; if (b.Has && !b.Plugged && b.Level <= 0.2) return OrbeMood.sleepy;
            }
            return App.Music.Playing ? OrbeMood.dancing : OrbeMood.idle;
        }
    }
    string Tip => orbe.Mood switch {
        OrbeMood.hot => $"Ufa, o PC está pesado: processador em {App.System.Cpu * 100:0}%",
        OrbeMood.sleepy => $"Que sono. A bateria está em {App.System.Battery.Level * 100:0}%", _ => "Oi, eu sou o Orbe"
    };
    bool Dancing => open && orbe.Mood == OrbeMood.dancing && !Motion.Still;
    double Energy => App.Rhythm.Hearing ? App.Rhythm.Energy : 0.45;
    (double tilt, double hop, double squash) Style2 => Energy < 0.3 ? (4, 0, 0) : Energy < 0.6 ? (8, 3, 0.05) : (13, 6, 0.12);

    bool cheered;
    void Sync() {
        var m = Mood; if (m != orbe.Mood) orbe.Mood = m;
        if (App.Orbe.Cheering && !cheered && open) Jump(); cheered = App.Orbe.Cheering;
        bool d = Dancing;
        if (d && dance == null) { App.Rhythm.SetActive(true); dance = Ui.Every(0.5, () => { if (!(App.Rhythm.Hearing && App.Rhythm.Bpm > 40)) Step(0.5); }); }
        else if (!d && dance != null) { dance.Stop(); dance = null; App.Rhythm.SetActive(false); tilt.BeginAnimation(RotateTransform.AngleProperty, Motion.Tween(0, 0.2)); }
    }
    void Step(double interval) {
        var s = Style2; steps++; side = -side; hopK = s.hop; squashK = s.squash;
        var a = new DoubleAnimation(s.tilt * side, TimeSpan.FromSeconds(Math.Min(0.9, Math.Max(0.18, interval * 0.85)))) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
        Timeline.SetDesiredFrameRate(a, 30); tilt.BeginAnimation(RotateTransform.AngleProperty, a);
        if (s.hop > 0) { bounce.To(1, 0.14, 0.55); Ui.After(0.11, () => bounce.To(0, 0.26, 0.5)); }
        if (Energy >= 0.6 && steps % 16 == 0) turn.To(turn.Target + 360, 0.5, 0.7);
    }
    void Jump() {
        if (Motion.Still) return;
        hopping = true; hop.To(1, 0.2, 0.6); Sync();
        Ui.After(0.32, () => { hop.To(0, 0.3, 0.45); hopping = false; Sync(); });
    }
    public void SetOpen(bool on) {
        open = on;
        if (on != sampling && (App.Settings.OrbeMoods || sampling)) { sampling = on; if (on) App.System.Begin(); else App.System.End(); }
        if (on) Ui.After(0.35, () => { if (open) Jump(); });
        Sync();
    }
    public void Gaze(Point? cursor, Point me) {
        double x = 0, y = 0;
        if (cursor is Point p && !Motion.Still) { double dx = p.X - me.X, dy = p.Y - me.Y, d = Math.Max(1, Math.Sqrt(dx * dx + dy * dy)), k = Math.Min(1, d / 60); x = dx / d * k; y = dy / d * k; }
        if (Math.Abs(x - gazeX.Target) > 0.04 || Math.Abs(y - gazeY.Target) > 0.04) { gazeX.To(x, 0.22, 1); gazeY.To(y, 0.22, 1); }
    }
    public double Pull { set => orbe.Figure.Stretch = Math.Min(1, Math.Max(0, value / 90)); }
}
