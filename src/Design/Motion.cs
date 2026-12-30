namespace WinOrbe;

/// Mola amortecida, com os mesmos parâmetros (resposta e amortecimento) usados no Mac.
sealed class Spring {
    public double Value, Velocity, Target;
    double stiffness = 100, damping = 20;
    readonly Action<double> apply;
    bool running;

    public Spring(double value, Action<double> apply) { Value = Target = value; this.apply = apply; }
    public void Snap(double v) { Value = Target = v; Velocity = 0; Stop(); apply(v); }
    public void To(double target, double response, double ratio) {
        if (response <= 0) { Snap(target); return; }
        var w = 2 * Math.PI / response;
        stiffness = w * w; damping = 2 * ratio * w;
        Target = target;
        if (Math.Abs(Value - target) < 0.0005 && Math.Abs(Velocity) < 0.001) { Snap(target); return; }
        if (!running) { running = true; Frames.Add(this); }
    }
    void Stop() { if (running) { running = false; Frames.Remove(this); } }
    internal void Step(double dt) {
        int n = Math.Max(1, (int)Math.Ceiling(dt / 0.004));
        double h = dt / n;
        for (int i = 0; i < n; i++) {
            Velocity += (stiffness * (Target - Value) - damping * Velocity) * h;
            Value += Velocity * h;
        }
        if (Math.Abs(Target - Value) < 0.0015 * Math.Max(1, Math.Abs(Target) * 0.05) && Math.Abs(Velocity) < 0.02 * Math.Max(1, Math.Abs(Target) * 0.05)) { Value = Target; Velocity = 0; Stop(); }
        apply(Value);
    }
}

/// Relógio de quadros. Só existe enquanto alguma mola está em movimento.
static class Frames {
    static readonly List<Spring> springs = new List<Spring>();
    static readonly List<Action<double>> tickers = new List<Action<double>>();
    static TimeSpan last;
    static bool on;
    public static void Add(Spring s) { springs.Add(s); Update(); }
    public static void Remove(Spring s) { springs.Remove(s); Update(); }
    public static void Add(Action<double> t) { if (!tickers.Contains(t)) tickers.Add(t); Update(); }
    public static void Remove(Action<double> t) { tickers.Remove(t); Update(); }
    static void Update() {
        bool need = springs.Count + tickers.Count > 0;
        if (need == on) return;
        on = need;
        if (need) { last = TimeSpan.Zero; CompositionTarget.Rendering += Tick; } else CompositionTarget.Rendering -= Tick;
    }
    static void Tick(object s, EventArgs e) {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (now == last) return;
        double dt = last == TimeSpan.Zero ? 1 / 60.0 : Math.Min(0.05, (now - last).TotalSeconds);
        last = now;
        foreach (var x in springs.ToArray()) x.Step(dt);
        foreach (var t in tickers.ToArray()) t(dt);
    }
}

/// Tempos e molas, já com a velocidade e a elasticidade escolhidas nas configurações.
static class Motion {
    static Settings S => App.Settings;
    public static bool Still => S.Still;
    static double K => 1 / Math.Max(0.25, S.MotionSpeed);
    static double B => Math.Max(0, S.MotionBounce) * S.MotionIntensity;
    public static double Scaled(double t) => t * K;
    public static (double, double) OpenWidth => (0.44 * K, Math.Min(1, 0.95 - B * 0.5));
    public static (double, double) OpenHeight => (0.50 * K, Math.Min(1, 0.95 - B * 0.5));
    public static (double, double) CloseWidth => (0.40 * K, 1);
    public static (double, double) CloseHeight => (0.34 * K, 1);
    public static (double, double) Hover => (0.18 * K, 0.72);
    public static (double, double) Activity => (0.25 * K * 1.35, Math.Max(0.6, 1 - B));
    public static (double, double) Widget => (0.22 * K * 1.4, 0.86);
    public static (double, double) Reorder => (0.30 * K, 0.8);

    public static System.Windows.Media.Animation.DoubleAnimation Tween(double to, double seconds, bool easeIn = false, double delay = 0) =>
        new System.Windows.Media.Animation.DoubleAnimation(to, TimeSpan.FromSeconds(Still ? 0.01 : Math.Max(0.01, seconds))) {
            BeginTime = TimeSpan.FromSeconds(Still ? 0 : delay),
            EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = easeIn ? System.Windows.Media.Animation.EasingMode.EaseIn : System.Windows.Media.Animation.EasingMode.EaseOut }
        };
    public static void Fade(this UIElement e, double to, double seconds, double delay = 0) => e.BeginAnimation(UIElement.OpacityProperty, Tween(to, seconds, to < 0.5, delay));
}
