using System.Windows.Threading;
using System.Windows.Documents;

namespace WinOrbe;

/// Barra fina de arrastar (música e volume do player).
sealed class MiniSlider : FrameworkElement {
    double value; bool active; readonly Action<double> change, commit;
    public MiniSlider(Action<double> commit, Action<double> change = null) { this.commit = commit; this.change = change; Height = 12; Cursor = Cursors.Hand; VerticalAlignment = VerticalAlignment.Center; }
    public double Value { set { if (!active && Math.Abs(value - this.value) > 0.0005) { this.value = Math.Max(0, Math.Min(1, value)); InvalidateVisual(); } } }
    public bool Active => active;
    double At(MouseEventArgs e) => Math.Max(0, Math.Min(1, e.GetPosition(this).X / Math.Max(1, ActualWidth)));
    void Move(MouseEventArgs e) { value = At(e); InvalidateVisual(); if (change != null) change(value); else commit(value); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { active = true; CaptureMouse(); Move(e); e.Handled = true; }
    protected override void OnMouseMove(MouseEventArgs e) { if (active) Move(e); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!active) return; value = At(e); active = false; ReleaseMouseCapture(); commit(value); InvalidateVisual(); e.Handled = true; }
    protected override void OnLostMouseCapture(MouseEventArgs e) { active = false; InvalidateVisual(); }
    protected override void OnRender(DrawingContext dc) {
        double h = active ? 6 : 4, y = (ActualHeight - h) / 2; dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
        dc.DrawRoundedRectangle(C.White(0.2).B(), null, new Rect(0, y, ActualWidth, h), h / 2, h / 2);
        if (value > 0) dc.DrawRoundedRectangle(C.White(active ? 1 : 0.85).B(), null, new Rect(0, y, Math.Max(h, ActualWidth * value), h), h / 2, h / 2);
    }
}

sealed class MusicWidget : View {
    readonly WidgetSize size; readonly MusicService m = App.Music; string key; DispatcherTimer tick;
    Border art; TextBlock artist, now, end; Marquee title; PlaybackBars bars; Ico play; IconButton shuffle, repeat; MiniSlider seek, volume; Border back, glow; bool dragging;
    public MusicWidget(WidgetSize s) { size = s; Watch(m, App.Settings); }
    protected override void Shown() { m.Refresh(); tick = Ui.Every(1, Times); }
    protected override void Hidden() { tick?.Stop(); tick = null; }

    protected override void Refresh() {
        string k = !App.Settings.MusicEnabled ? "off" : m.HasTrack ? "on" + m.Shuffle.HasValue + m.Repeat.HasValue + m.Volume.HasValue + App.Settings.Accent : "none" + m.Supported;
        if (k != key) {
            key = k; art = null;
            if (k == "off") Fill(Blocks.Connect(null, "music.note", "Música", "Desativada", "Ativar", () => App.Settings.MusicEnabled = true));
            else if (m.HasTrack) Build();
            else Fill(Blocks.Connect(m.LastPlayerIcon, "music.note", m.LastPlayerName ?? "Música", m.Supported ? "Nada tocando" : "Precisa do Windows 10 ou mais novo", m.Supported ? "Abrir" : null, m.OpenPlayer));
        }
        if (art == null) return;
        art.Background = m.Artwork != null ? new ImageBrush(m.Artwork) { Stretch = Stretch.UniformToFill } : (Brush)C.White(0.08).B(); art.Child = m.Artwork == null ? new Ico("music.note", art.Width * 0.34, C.White(0.5)) : null;
        title.Text = m.Title; artist.Text = m.Artist.Length == 0 ? m.Player : m.Artist; play.Name2 = m.Playing ? "pause.fill" : "play.fill";
        if (bars != null) bars.Playing = m.Playing;
        if (shuffle != null) shuffle.Tint = m.Shuffle == true ? App.Settings.AccentColor : C.White(0.55);
        if (repeat != null) repeat.Tint = m.Repeat == true ? App.Settings.AccentColor : C.White(0.55);
        if (volume != null) volume.Value = m.Volume ?? 0;
        back.Background = new LinearGradientBrush(m.Tint.Fade(0.95), m.Tint.Fade(0.25), new Point(0, 0), new Point(1, 1));
        glow.Background = m.GlowArt != null ? new ImageBrush(m.GlowArt) { Stretch = Stretch.UniformToFill } : null; Breathe(); Times();
    }
    bool breathing;
    void Breathe() {
        bool b = m.Playing && !Motion.Still && m.GlowArt != null; if (b == breathing) return; breathing = b;
        if (!b) { glow.BeginAnimation(OpacityProperty, null); glow.Opacity = 0.38; return; }
        var a = new System.Windows.Media.Animation.DoubleAnimation(0.5, 0.8, TimeSpan.FromSeconds(3.5)) { AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever, EasingFunction = new System.Windows.Media.Animation.SineEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut } };
        System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(a, 12); glow.BeginAnimation(OpacityProperty, a);
    }
    void Times() {
        if (seek == null) return; double p = m.Position, d = m.Duration;
        if (!dragging) { seek.Value = d > 0 ? p / d : 0; now.Text = Clock(p); }
        end.Text = d > 0 ? Clock(d) : "--:--";
    }
    static string Clock(double s) { if (double.IsNaN(s) || s < 0) s = 0; int t = (int)s; return t >= 3600 ? $"{t / 3600}:{t % 3600 / 60:00}:{t % 60:00}" : $"{t / 60}:{t % 60:00}"; }
    void Build() {
        bool small = size == WidgetSize.small; double side = small ? 34 : 54; breathing = false; seek = null; volume = null; bars = null;
        art = new Border { Width = side, Height = side, CornerRadius = new CornerRadius(side * 0.16), BorderBrush = C.White(0.12).B(), BorderThickness = new Thickness(0.5) }.MidY(); art.OnTap(m.OpenPlayer).Tip("Abrir " + m.Player);
        title = new Marquee(U.Title(m.Title, small ? 0.95 : 1.05)); artist = small ? U.Micro("", C.White(0.65), 1.05) : U.Caption("", C.White(0.72));
        var r = new CornerRadius(Sp.CardRadius); var neg = new Thickness(-Sp.CardPadding);
        back = new Border { CornerRadius = r, Margin = neg, IsHitTestVisible = false }; glow = new Border { CornerRadius = r, Margin = neg, Opacity = 0.38, IsHitTestVisible = false };
        var shade = new Border { CornerRadius = r, Margin = neg, IsHitTestVisible = false, Background = C.Down(C.Black(0), C.Black(0.35)) };
        UIElement body;
        if (small) body = U.V(4, U.H(8, art, U.V(0, title, artist).MidY().Grow()), U.Space(), Transport(true).Center());
        else {
            bars = new PlaybackBars(m.Playing, Colors.White, 4, 10);
            var text = U.V(2, title, artist, U.H(5, bars, U.Micro(m.Player, C.White(0.5))).Pad(0, 1, 0, 0)).MidY().Grow();
            Flex vol = null;
            if (size != WidgetSize.medium && m.Volume.HasValue) { volume = new MiniSlider(m.SetVolume) { Width = 66 }; vol = U.H(4, new Ico("speaker.wave.2.fill", 8, C.White(0.55)).Sized(12, -1), volume).Right().Tip("Volume do player"); }
            now = U.Digits("0:00", 9, C.White(0.6), FontWeights.Medium); now.MinWidth = 26; end = U.Digits("--:--", 9, C.White(0.6), FontWeights.Medium); end.MinWidth = 26; end.TextAlignment = TextAlignment.Right;
            seek = new MiniSlider(v => { dragging = false; if (m.Duration > 0) m.Seek(v * m.Duration); }, v => { dragging = true; now.Text = Clock(v * m.Duration); });
            body = U.V(5, U.H(10, art, text, U.V(5, Transport(size != WidgetSize.full).Right(), vol).MidY()), U.H(7, now, seek.Grow(), end)).MidY();
        }
        Fill(back, glow, shade, body);
    }
    Flex Transport(bool compact) {
        play = new Ico(m.Playing ? "pause.fill" : "play.fill", 13, Colors.Black); shuffle = repeat = null;
        var p = new Press(play, m.PlayPause, 0.86) { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = Brushes.White }.Tip("Tocar ou pausar");
        if (!compact && m.Shuffle.HasValue) shuffle = new IconButton("shuffle", 9.5, m.ToggleShuffle, "Aleatório", 22);
        if (!compact && m.Repeat.HasValue) repeat = new IconButton("repeat", 9.5, m.ToggleRepeat, "Repetir", 22);
        return U.H(compact ? 1 : 3, shuffle, new IconButton("backward.fill", 11.5, m.Previous, "Anterior", 26), p, new IconButton("forward.fill", 11.5, m.Next, "Próxima", 26), repeat);
    }
}

sealed class CalendarWidget : View {
    readonly WidgetSize size; bool creating; DispatcherTimer tick;
    static readonly System.Globalization.CultureInfo Pt = App.Pt;
    public CalendarWidget(WidgetSize s) { size = s; Watch(App.Calendar, App.Settings); }
    protected override void Shown() { App.Calendar.Reload(); tick = Ui.Every(20, Refresh); }
    protected override void Hidden() { tick?.Stop(); creating = false; }
    static string Cap(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s.Substring(1);
    protected override void Refresh() {
        if (creating) return; var now = DateTime.Now;
        if (!App.Calendar.Connected) {
            var day = U.Card(U.V(-2, U.Text(now.ToString("ddd", Pt).Replace(".", "").ToUpper(), 8.5, C.Red, FontWeights.Bold).Middle(), U.Digits(now.Day.ToString(), 17).Middle()).Center(), 9, C.White(0.08).B()).Sized(34, 34);
            Action go = () => App.Settings.CalendarEnabled = true;
            if (size == WidgetSize.large || size == WidgetSize.wide || size == WidgetSize.full) Fill(U.H(10, day, U.V(1, U.Title(Cap(now.ToString("dddd, d 'de' MMMM", Pt)), 0.95), U.Caption("Calendário desligado", null, 0.95)).MidY().Grow(), new Pill("Ligar", go)).MidY());
            else Fill(U.H(10, day, U.V(6, U.Title("Calendário", 0.95), new Pill("Ligar", go).Left()).MidY()).MidY());
            return;
        }
        var head = U.H(5, U.Text(Cap(now.ToString("dddd", Pt)), F.Title, C.Red, FontWeights.SemiBold), size == WidgetSize.large ? null : U.Caption(now.ToString("d 'de' MMM", Pt)), U.Space(),
            size == WidgetSize.small ? null : new IconButton("plus", 10, Create, "Novo evento", 20), size == WidgetSize.small ? null : new IconButton("arrow.up.forward.app", 10, App.Calendar.OpenApp, "Abrir o calendário", 20));
        var col = U.V(5, head); var list = App.Calendar.Upcoming.Take(size == WidgetSize.small ? 2 : 3).ToList();
        if (list.Count == 0) col.Children.Add(U.Caption(App.Calendar.Error ?? "Sem compromissos hoje nem amanhã.").Wrap(3));
        // Sem nenhuma agenda no Windows, dá para começar por aqui mesmo.
        if (list.Count == 0 && App.Calendar.Loaded && !App.Calendar.HasAccount) col.Children.Add(new Pill("Novo compromisso", Create, null, "plus").Left());
        foreach (var e in list) col.Children.Add(Row(e));
        Fill(size == WidgetSize.large ? U.H(12, new MonthGrid(), col.Grow()) : (UIElement)col);
    }
    void Create() {
        creating = true; var box = new TextBox(); Children.Clear();
        void done(bool save) { creating = false; if (save && box.Text.Trim().Length > 0) App.Calendar.CreateEvent(box.Text.Trim()); Refresh(); }
        box.KeyDown += (s, e) => { if (e.Key == Key.Enter) done(true); };
        var f = U.Card(U.Field(box, "Ex.: Dentista amanhã 15h30", F.Body), 8, C.White(0.08).B(), 8).Sized(-1, 26);
        Fill(U.V(6, U.H(5, U.Title("Novo evento").Grow(), new IconButton("xmark", 10, () => done(false), "Cancelar", 20)), f, U.H(6, U.Micro("Sem horário, fica na próxima hora cheia", C.Text3).Grow(), new Pill("Criar", () => done(true), App.Settings.AccentFill))));
        App.Manager.Active?.TakeFocus(); Ui.Later(() => box.Focus());
    }
    UIElement Row(CalendarEvent e) {
        bool hide = App.Settings.PrivacyMode, compact = size == WidgetSize.small, tomorrow = e.Start.Date > DateTime.Today; var now = DateTime.Now; var parts = new List<string>();
        if (tomorrow) parts.Add((e.Start.Date - DateTime.Today).TotalDays < 2 ? "Amanhã" : (e.Start.Date - DateTime.Today).TotalDays < 7 ? Cap(e.Start.ToString("ddd", Pt).Replace(".", "")) : e.Start.ToString("dd/MM", Pt));
        if (e.AllDay) parts.Add("Dia inteiro");
        else {
            parts.Add(e.Start.ToString("HH:mm")); parts.Add(e.DurationText); var d = e.Start - now;
            if (d.TotalSeconds > 0 && d.TotalHours < 3 && !tomorrow) { int m = (int)d.TotalMinutes; parts.Add(m < 60 ? $"em {Math.Max(1, m)} min" : $"em {m / 60} h {m % 60} min"); } else if (d.TotalSeconds <= 0) parts.Add("agora");
        }
        if (!hide && !compact && !string.IsNullOrEmpty(e.Location) && e.Meeting == null) parts.Add(e.Location);
        Pill join = !compact && e.Meeting != null && (e.Start - now).TotalMinutes < 15 && e.End > now ? new Pill("Entrar", () => Shell.Open(e.Meeting), C.Green, "video.fill") : null;
        var b = U.Card(U.H(6, new Border { Width = 3, Height = 24, CornerRadius = new CornerRadius(1.5), Background = e.Color.B() }, U.V(0, U.Body(hide ? "Compromisso" : e.Title), U.Micro(string.Join(" · ", parts))).MidY().Grow(), join), 6, Brushes.Transparent, 4, 1).Pad(-4, 0);
        b.MouseEnter += (s, a) => b.Background = C.White(0.06).B(); b.MouseLeave += (s, a) => b.Background = Brushes.Transparent; if (e.Own) { var id = e.Uid; b.Tip("Criado no Orbe"); return b.OnTap(() => { App.Manager.Active?.TakeFocus(); U.Menu(U.Item("Excluir compromisso", () => App.Calendar.Delete(id))).Popup(b); }); } return b.OnTap(App.Calendar.OpenApp);
    }
    /// O mês inteiro, com o dia de hoje marcado.
    sealed class MonthGrid : FrameworkElement {
        public MonthGrid() { Width = 128; Height = 112; VerticalAlignment = VerticalAlignment.Top; }
        protected override void OnRender(DrawingContext dc) {
            var t = DateTime.Today; var first = new DateTime(t.Year, t.Month, 1); int fw = (int)Pt.DateTimeFormat.FirstDayOfWeek, off = ((int)first.DayOfWeek - fw + 7) % 7, days = DateTime.DaysInMonth(t.Year, t.Month); double cw = Width / 7;
            var d = Shapes.Text(t.Day.ToString(), 20, Colors.White, FontWeights.SemiBold, F.Display); dc.DrawText(d, new Point(0, -4)); dc.DrawText(Shapes.Text(Cap(t.ToString("MMMM", Pt)), F.Caption, C.Text2, FontWeights.Normal), new Point(d.Width + 5, 6));
            void cell(string s, double size, Color c, FontWeight w, int col, double y) { var f = Shapes.Text(s, size, c, w); dc.DrawText(f, new Point(cw * (col + 0.5) - f.Width / 2, y - f.Height / 2)); }
            for (int i = 0; i < 7; i++) cell(Pt.DateTimeFormat.GetDayName((DayOfWeek)((fw + i) % 7)).Substring(0, 1).ToUpper(), 7.5, C.Text3, FontWeights.SemiBold, i, 29);
            for (int k = 1; k <= days; k++) {
                int i = off + k - 1; double y = 41.5 + i / 7 * 12.6; bool today = k == t.Day; if (today) dc.DrawEllipse(C.Red.B(), null, new Point(cw * (i % 7 + 0.5), y), 7, 7);
                cell(k.ToString(), 8.5, today ? Colors.White : C.Text2, today ? FontWeights.Bold : FontWeights.Normal, i % 7, y);
            }
        }
    }
}

sealed class TimerWidget : View {
    readonly WidgetSize size; readonly TimerService t = App.Timer; DispatcherTimer tick; Ring ring; TextBlock time, label, goalText; Bar goal; string key;
    public TimerWidget(WidgetSize s) { size = s; Watch(t); }
    protected override void Shown() => tick = Ui.Every(0.5, Times);
    protected override void Hidden() => tick?.Stop();
    Color Tint => t.IsBreak ? C.Green : C.Orange;
    void Times() {
        if (ring == null) return; ring.Set(t.Mode == TimerMode.stopwatch ? (t.Active ? 1 : 0) : t.Progress, Tint); time.Text = t.Display;
        if (goal != null) { goal.Set(t.GoalProgress, C.Green); goalText.Text = $"Meta: {(int)(t.FocusedToday / 60)} de {t.GoalMinutes} min"; }
    }
    protected override void Refresh() {
        var k = $"{t.Mode}{t.Active}{t.Running}{t.IsBreak}"; if (k == key) { Times(); return; } key = k; goal = null;
        double side = size == WidgetSize.compact ? 58 : size == WidgetSize.small ? 62 : 78; ring = new Ring(side, 4, Tint); time = U.Digits(t.Display, side * 0.24).Middle(); var dial = U.Z(ring, time).Sized(side, side);
        if (size == WidgetSize.compact) {
            label = U.Micro(t.Active ? (t.Paused ? "Pausado" : t.Mode.Title()) : "Iniciar").Middle(); var g = U.V(6, dial.Center(), label).Center(); Background = Brushes.Transparent; Fill(new Press(g, t.TogglePause, 0.96) { VerticalAlignment = VerticalAlignment.Stretch }.Tip("Iniciar ou pausar"));
        } else if (size == WidgetSize.small) Fill(U.V(4, dial.Center(), Controls().Center()).Center());
        else Fill(U.H(10, dial.MidY(), Side().MidY().Grow()));
        Times();
    }
    Flex Controls() => U.H(4, new IconButton(t.Running ? "pause.fill" : "play.fill", 11, t.TogglePause, t.Running ? "Pausar" : "Iniciar", 26, Tint) { Active = true }, t.Active ? new IconButton("stop.fill", 10, t.Stop, "Finalizar", 26) { Active = true } : null);
    Flex Side() {
        Press mode = null; mode = new Press(U.H(3, U.Label(t.IsBreak ? "Pausa" : t.Mode.Title()), new Ico("chevron.down", 7, Colors.White)), () => U.Menu(((TimerMode[])Enum.GetValues(typeof(TimerMode))).Select(m => (object)U.Item(m.Title(), () => t.Mode = m, t.Mode == m)).ToArray()).Popup(mode), 0.95) { HorizontalAlignment = HorizontalAlignment.Left };
        var c = U.V(6, mode);
        if (t.Active || t.Mode != TimerMode.timer) {
            c.Children.Add(Controls());
            if (t.Mode == TimerMode.pomodoro) { goal = new Bar(3, C.Green); goalText = U.Micro("", C.Text3); c.Children.Add(U.V(2, goal, goalText)); }
        } else {
            var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(-2, 0, -2, 0) };
            foreach (var m in TimerService.Presets) { int n = m; var p = new Press(U.Digits(m.ToString(), 11, null, FontWeights.Medium).Middle(), () => t.Start(n), 0.92) { Height = 24, Margin = new Thickness(2), CornerRadius = new CornerRadius(7), Background = C.White(0.1).B() }.Tip(m + " minutos"); g.Children.Add(p); }
            c.Children.Add(g);
        }
        return c;
    }
}

/// Linha do histórico do processador.
sealed class Sparkline : FrameworkElement {
    double[] values = new double[0]; readonly Color tint; public Sparkline(Color tint) { this.tint = tint; }
    public void Set(IEnumerable<double> v) { values = v.ToArray(); InvalidateVisual(); }
    protected override void OnRender(DrawingContext dc) {
        double w = ActualWidth, h = ActualHeight; if (values.Length < 2) { dc.DrawRoundedRectangle(C.White(0.08).B(), null, new Rect(0, h - 2, w, 2), 1, 1); return; }
        Point P(int i) => new Point(i * w / (values.Length - 1), h * (1 - Math.Max(0.02, Math.Min(1, values[i])))); var line = new StreamGeometry(); var area = new StreamGeometry();
        using (var c = line.Open()) { c.BeginFigure(P(0), false, false); for (int i = 1; i < values.Length; i++) c.LineTo(P(i), true, true); }
        using (var c = area.Open()) { c.BeginFigure(new Point(0, h), true, true); for (int i = 0; i < values.Length; i++) c.LineTo(P(i), false, true); c.LineTo(new Point(w, h), false, true); }
        dc.DrawGeometry(C.Down(tint.Fade(0.35), tint.Fade(0)), null, area); dc.DrawGeometry(null, Shapes.Pen(tint, 1.5), line);
    }
}

sealed class SystemWidget : View {
    readonly WidgetSize size; readonly SystemService s = App.System; string key; readonly List<Action> updates = new List<Action>();
    public SystemWidget(WidgetSize z) { size = z; Watch(s, App.Settings); Background = Brushes.Transparent; this.OnTap(() => App.Manager.ShowCentral(CentralTab.performance)); this.Tip("Ver o que está usando o processador e a memória"); }
    protected override void Shown() => s.Begin();
    protected override void Hidden() => s.End();
    static string Pc(double v) => (int)Math.Round(v * 100) + "%";
    protected override void Refresh() {
        var k = App.Settings.Gauge + "" + s.Battery.Has + s.Battery.Plugged; if (k != key) { key = k; Build(); } foreach (var u in updates) u();
    }
    // Computador de mesa não tem bateria: no lugar dela entra o disco.
    (string, string, Func<double>, Func<Color>) First => s.Battery.Has ? ("Bateria", s.BatterySymbol, () => s.Battery.Level, () => s.BatteryTint) : ("Disco", "internaldrive", () => s.DiskTotalGB > 0 ? 1 - s.DiskFreeGB / s.DiskTotalGB : 0, (Func<Color>)(() => C.Green));
    void Build() {
        updates.Clear(); var f = First; Func<double> cpu = () => s.Cpu, mem = () => s.Memory; Func<Color> blue = () => C.Blue, purple = () => C.Purple;
        if (size == WidgetSize.compact) { Fill(Gauge(f.Item1, f.Item2, f.Item3, f.Item4, true).MidY()); return; }
        if (size == WidgetSize.small) { Fill(U.V(8, Row(f.Item1, f.Item2, f.Item3, f.Item4), Row("CPU", "cpu", cpu, blue), Row("Memória", "memorychip", mem, purple)).MidY()); return; }
        var down = U.Digits("", 9, C.Text2, FontWeights.Medium); var up = U.Digits("", 9, C.Text2, FontWeights.Medium); updates.Add(() => { down.Text = SystemService.Rate(s.NetDown); up.Text = SystemService.Rate(s.NetUp); });
        var left = U.V(6, U.H(6, Gauge(f.Item1, f.Item2, f.Item3, f.Item4).Grow(), Gauge("CPU", "cpu", cpu, blue).Grow(), Gauge("Memória", "memorychip", mem, purple).Grow()), U.H(8, U.H(3, new Ico("arrow.down", 8, C.Text2), down), U.H(3, new Ico("arrow.up", 8, C.Text2), up)));
        if (size == WidgetSize.medium) { Fill(left.MidY()); return; }
        var line = new Sparkline(C.Blue) { Height = 30 }; updates.Add(() => line.Set(s.CpuHistory));
        Fill(U.H(12, left.MidY().Grow(), U.V(4, line, Detail("internaldrive", () => $"{s.DiskFreeGB:0} GB livres de {s.DiskTotalGB:0}"), Detail("speaker.wave.2", () => s.AudioDevice == null ? "" : s.AudioDevice + (s.Volume.HasValue ? " · " + Pc(s.Volume.Value) : "")), Detail("clock", () => s.BatteryTime), Detail("bolt.fill", () => s.Battery.Saver ? "Economia de bateria" : "")).MidY().Grow()));
    }
    UIElement Detail(string symbol, Func<string> text) { var t = U.Micro(""); var r = U.H(5, new Ico(symbol, 9, C.Text2).Sized(12, 11), t.Grow()); updates.Add(() => { t.Text = text(); r.Show(!string.IsNullOrEmpty(t.Text)); }); return r; }
    Flex Gauge(string title, string symbol, Func<double> value, Func<Color> tint, bool big = false) {
        var style = App.Settings.Gauge; var ico = new Ico(symbol, style == GaugeStyle.ring ? big ? 15 : 12 : 14, tint()); var text = U.Digits("", style == GaugeStyle.text ? 17 : 11).Middle(); UIElement top = ico.Sized(-1, 22);
        if (style == GaugeStyle.ring) { double d = big ? 50 : 42; var r = new Ring(d, big ? 4 : 3.5, tint(), 0); updates.Add(() => r.Set(value(), tint())); ico.ClearValue(HeightProperty); top = U.Z(r, ico).Sized(d, d).Center(); }
        else if (style == GaugeStyle.bar) { var b = new Bar(4, tint()).Pad(4, 0); updates.Add(() => b.Set(value(), tint())); top = U.V(4, ico, b); }
        updates.Add(() => { text.Text = Pc(value()); ico.Color = tint(); if (title == "Bateria") ico.Name2 = s.BatterySymbol; });
        return U.V(3, top, text, U.Micro(title, C.Text3).Middle());
    }
    UIElement Row(string title, string symbol, Func<double> value, Func<Color> tint) {
        var t = U.Digits("", 10); Bar b = App.Settings.Gauge == GaugeStyle.text ? null : new Bar(3, tint()); updates.Add(() => { t.Text = Pc(value()); b?.Set(value(), tint()); });
        return U.V(3, U.H(4, new Ico(symbol, 10, tint()).Sized(16, -1), U.Micro(title).Grow(), t), b);
    }
}

sealed class AgentsWidget : View {
    readonly WidgetSize size; readonly AgentService a = App.Agents;
    public AgentsWidget(WidgetSize s) { size = s; Watch(a, App.Settings); }
    protected override void Refresh() {
        var dot = new Border { Width = 5, Height = 5, CornerRadius = new CornerRadius(2.5), Background = (a.Listening ? C.Green : C.Text3).B(), VerticalAlignment = VerticalAlignment.Center }.Tip(a.Listening ? "Escutando em 127.0.0.1:" + a.Port : "Desligado");
        var head = U.H(5, U.Title("Agentes"), dot, U.Space(), a.Sessions.Any(s => !s.Active) ? new IconButton("xmark", 9, a.ClearFinished, "Limpar concluídos", 18) : U.Gap(1, 18));
        UIElement body;
        if (!App.Settings.AgentsEnabled) body = Blocks.Empty("sparkles", "Integração desligada.", "Ligar", () => { App.Settings.AgentsEnabled = true; a.Start(); });
        else if (a.Sessions.Count == 0) body = Blocks.Empty("sparkles", "Nenhum agente enviou atividade ainda.", "Como conectar", () => App.ShowSettings("privacy"));
        else body = U.Scroll(U.V(4, a.Sessions.Select(Row).ToArray()));
        Fill(U.V(6, head, ((FrameworkElement)body).Grow()));
    }
    UIElement Row(AgentSession s) {
        var tint = s.Status.Tint(); UIElement mark = s.Icon == null && s.LogoName == null ? new Ico(s.Status.Symbol(), 11, tint).Sized(22, -1)
            : U.Z(s.Icon != null ? U.Pic(s.Icon, 22) : (UIElement)s.Mark(14), new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = tint.B(), BorderBrush = C.Black(0.9).B(), BorderThickness = new Thickness(1.2), Margin = new Thickness(0, 0, -2, -1) }.Right().Bottom()).Sized(22, 22);
        Bar bar = s.Progress.HasValue ? new Bar(2.5, tint, s.Progress.Value).Pad(0, 2, 0, 0) : null;
        var b = U.Card(U.H(7, mark, U.V(0, U.Label(s.Header), U.Micro(s.Title), bar).MidY().Grow(), size.Columns() < 6 ? null : U.Micro(s.Status.Title(), tint)), 8, C.White(0.05).B(), 6, 4);
        b.MouseEnter += (x, e) => b.Background = C.White(0.1).B(); b.MouseLeave += (x, e) => b.Background = C.White(0.05).B();
        b.ContextMenu = U.Menu(U.Item("Abrir", () => a.Open(s)), U.Item("Dispensar", () => a.Dismiss(s))); return b.OnTap(() => a.Open(s));
    }
}

/// Texto simples com **negrito**, *itálico* e `código`.
static class Rich {
    static readonly System.Text.RegularExpressions.Regex Marks = new System.Text.RegularExpressions.Regex(@"\*\*(.+?)\*\*|(?<!\w)[*_](.+?)[*_](?!\w)|`([^`]+)`");
    public static TextBlock Into(TextBlock t, string s) {
        t.Text = null; t.Inlines.Clear(); int at = 0;
        foreach (System.Text.RegularExpressions.Match m in Marks.Matches(s)) {
            if (m.Index > at) t.Inlines.Add(new Run(s.Substring(at, m.Index - at)));
            t.Inlines.Add(m.Groups[1].Success ? new Bold(new Run(m.Groups[1].Value)) : m.Groups[2].Success ? new Italic(new Run(m.Groups[2].Value)) : (Inline)new Run(m.Groups[3].Value) { FontFamily = F.Mono }); at = m.Index + m.Length;
        }
        if (at < s.Length) t.Inlines.Add(new Run(s.Substring(at))); return t;
    }
}

sealed class NotesWidget : View {
    readonly WidgetSize size; readonly NotesService n = App.Notes; readonly TextBox edit = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, query = new TextBox();
    readonly Flex list = U.V(2); readonly Grid editor = new Grid(); string key, shown; bool reading; int pulse;
    public NotesWidget(WidgetSize s) {
        size = s; Watch(n); pulse = n.FocusPulse; var field = U.Field(edit, "Escreva aqui", F.Body); edit.TextChanged += (a, e) => { if (shown != null) n.Update(shown, edit.Text); };
        query.TextChanged += (a, e) => List(); this.field = field;
        var search = U.Card(U.H(4, new Ico("magnifyingglass", 9, C.Text3), U.Field(query, "Buscar").Grow()), 11, C.White(0.08).B(), 7).Sized(-1, 22);
        Fill(size == WidgetSize.medium ? editor : (UIElement)U.H(10, U.V(4, search, U.Scroll(list).Grow()).Sized(size == WidgetSize.full ? 190 : 110, -1), editor.Grow()));
    }
    readonly Grid field;
    protected override void Refresh() {
        if (n.SelectedId != shown) reading = false; List(); var s = n.Selected; var k = s?.Id + reading + s?.Pinned;
        if (k != key || (reading && s != null)) { key = k; Editor(s); } else if (title != null && s != null) title.Text = s.Heading;
        if (s != null && edit.Text != s.Text) { shown = null; edit.Text = s.Text; } shown = s?.Id;
        if (n.FocusPulse != pulse) { pulse = n.FocusPulse; Focus2(); }
    }
    TextBlock title;
    void Focus2() { App.Manager.Active?.TakeFocus(); Ui.Later(() => { edit.Focus(); edit.CaretIndex = edit.Text.Length; }); }
    void List() {
        list.Children.Clear();
        foreach (var note in n.Sorted.Where(x => query.Text.Length == 0 || x.Text.IndexOf(query.Text, StringComparison.CurrentCultureIgnoreCase) >= 0)) list.Children.Add(NoteRow.Make(note, 22, 0.12));
    }
    void Editor(Note s) {
        if (field.Parent is Border old) old.Child = null; editor.Children.Clear(); title = U.Title(s?.Heading ?? "Notas"); var head = U.H(2, title.Grow());
        if (s != null) {
            head.Children.Add(new IconButton("checklist", 10, () => { if (reading) { reading = false; Refresh(); } edit.Text += (edit.Text.Length == 0 || edit.Text.EndsWith("\n") ? "" : "\n") + "- [ ] "; Focus2(); }, "Adicionar item de checklist", 20));
            head.Children.Add(new IconButton(reading ? "pencil" : "eye", 10, () => { reading = !reading; Refresh(); }, reading ? "Editar" : "Ver formatado e marcar itens", 20));
            head.Children.Add(new IconButton(s.Pinned ? "pin.fill" : "pin", 10, () => n.TogglePin(s.Id), "Fixar", 20, s.Pinned ? C.Yellow : Colors.White));
            head.Children.Add(new IconButton("doc.on.doc", 10, () => Copy.Text(s.Text), "Copiar", 20)); head.Children.Add(new IconButton("trash", 10, () => n.Delete(s.Id), "Excluir nota", 20));
        }
        head.Children.Add(new IconButton("square.and.pencil", 11, () => { reading = false; n.Create(); Focus2(); }, "Nova nota", 20));
        UIElement body = s == null ? Blocks.Empty("note.text", "Escreva uma anotação rápida.", "Nova nota", () => { n.Create(); Focus2(); }) : U.Card(reading ? U.Scroll(Formatted(s)) : (UIElement)field, 8, C.White(0.06).B(), 6, 5);
        editor.Children.Add(U.V(4, head, ((FrameworkElement)body).Grow()));
    }
    UIElement Formatted(Note s) {
        var v = U.V(3); var lines = s.Text.Replace("\r", "").Split('\n');
        for (int i = 0; i < lines.Length; i++) {
            int at = i; var line = lines[i]; bool done = line.StartsWith("- [x] ");
            if (done || line.StartsWith("- [ ] ")) {
                var t = Rich.Into(U.Body("", done ? C.Text2 : C.Text).Wrap(), line.Substring(6)); if (done) t.TextDecorations = TextDecorations.Strikethrough;
                var r = U.H(5, new Ico(done ? "checkmark.circle.fill" : "circle", 11, done ? C.Green : C.Text2).Top(), t.Grow()); r.Background = Brushes.Transparent; v.Children.Add(r.OnTap(() => n.ToggleCheck(s.Id, at)));
            } else if (line.StartsWith("# ")) v.Children.Add(Rich.Into(U.Title("").Wrap(), line.Substring(2))); else v.Children.Add(Rich.Into(U.Body("").Wrap(), line));
        }
        return v;
    }
}

static class NoteRow {
    public static FrameworkElement Make(Note note, double height, double light) {
        var n = App.Notes; bool sel = note.Id == n.SelectedId; var b = new Press(U.H(4, note.Pinned ? new Ico("pin.fill", 7, C.Yellow) : null, U.Caption(note.Heading, sel ? Colors.White : C.Text2).Grow()), () => n.Select(note.Id), 0.97) { Height = height, CornerRadius = new CornerRadius(6), Padding = new Thickness(6, 0, 6, 0), Background = C.White(sel ? light : 0.001).B() };
        b.ContextMenu = U.Menu(U.Item(note.Pinned ? "Desafixar" : "Fixar no topo", () => n.TogglePin(note.Id)), U.Item("Excluir", () => n.Delete(note.Id))); return b;
    }
}

/// Pauta da reunião, com letra grande e rolagem automática.
sealed class PrompterWidget : View {
    readonly NotesService n = App.Notes; readonly TextBox edit = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; readonly Flex list = U.V(3); readonly Grid stage = new Grid(); readonly Grid field;
    bool editing, rolling; string key, shown; double at; ScrollViewer view; readonly Action<double> roll;
    double Size { get => App.Settings.Raw("prompterFontSize", 17.0); set => App.Settings.SetRaw("prompterFontSize", value); }
    double Speed { get => App.Settings.Raw("prompterSpeed", 22.0); set => App.Settings.SetRaw("prompterSpeed", value); }
    public PrompterWidget(WidgetSize s) {
        Watch(n); roll = Roll; field = U.Field(edit, "Escreva o que você precisa falar", 15); edit.TextChanged += (a, e) => { if (shown != null) n.Update(shown, edit.Text); };
        Fill(U.H(10, U.V(4, U.H(2, U.Title("Pautas", 0.95).Grow(), new IconButton("plus", 10, New, "Nova pauta", 20)), U.Scroll(list).Grow()).Sized(148, -1), new Border { Width = 1, Background = C.Separator.B() }, stage.Grow()));
    }
    protected override void Hidden() => Stop();
    protected override void Refresh() {
        list.Children.Clear(); foreach (var x in n.Sorted) list.Children.Add(NoteRow.Make(x, 24, 0.13)); var s = n.Selected; if (s?.Id != shown) Stop(false);
        var k = s?.Id + editing + rolling + Size + (editing ? "" : s?.Text); if (k != key) { key = k; Stage(s); }
        if (s != null && edit.Text != s.Text) { shown = null; edit.Text = s.Text; } shown = s?.Id;
    }
    void Stage(Note s) {
        double keep = view?.VerticalOffset ?? 0; bool same = s?.Id == shown; if (field.Parent is Border old) old.Child = null; stage.Children.Clear(); view = null;
        if (s == null) { stage.Children.Add(Blocks.Empty("text.bubble", "Escreva aqui o que você precisa falar na reunião.", "Nova pauta", New)); return; }
        var bar = U.H(2, U.Micro(editing ? "Editando" : "Para ler na reunião", C.Text3, 1.05).Grow());
        if (!editing) {
            if (rolling) { bar.Children.Add(new IconButton("tortoise.fill", 9, () => Speed = Math.Max(8, Speed - 6), "Rolar mais devagar", 22)); bar.Children.Add(new IconButton("hare.fill", 9, () => Speed = Math.Min(70, Speed + 6), "Rolar mais rápido", 22)); }
            bar.Children.Add(new IconButton(rolling ? "pause.fill" : "play.fill", 10, () => { if (rolling) Stop(); else Start(); }, rolling ? "Pausar a rolagem" : "Rolar o texto sozinho", 22, rolling ? C.Green : Colors.White) { Active = rolling });
        }
        bar.Children.Add(new IconButton("textformat.size.smaller", 10, () => { Size = Math.Max(13, Size - 2); Refresh(); }, "Letra menor", 22)); bar.Children.Add(new IconButton("textformat.size.larger", 10, () => { Size = Math.Min(28, Size + 2); Refresh(); }, "Letra maior", 22));
        bar.Children.Add(new IconButton(editing ? "checkmark" : "pencil", 10, () => Edit(!editing), editing ? "Concluir edição" : "Editar", 22, editing ? C.Green : Colors.White) { Active = editing });
        FrameworkElement body;
        if (editing) { edit.FontSize = Math.Min(Size, 16); body = U.Card(field, 9, C.White(0.07).B(), 6, 6); }
        else {
            var t = U.Text(s.Text.Length == 0 ? "Pauta vazia. Clique no lápis para escrever." : s.Text, Size, s.Text.Length == 0 ? C.Text3 : C.Text, FontWeights.SemiBold).Wrap(); t.LineHeight = Size * 1.55; t.Margin = new Thickness(0, 10, 0, 14); t.VerticalAlignment = VerticalAlignment.Top;
            view = U.Scroll(t); view.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden; view.MouseDoubleClick += (a, e) => Edit(true); body = view; if (same) { var v = view; v.Loaded += (a, e) => v.ScrollToVerticalOffset(keep); }
            view.OpacityMask = new LinearGradientBrush(new GradientStopCollection { new GradientStop(C.Black(0), 0), new GradientStop(Colors.Black, 0.1), new GradientStop(Colors.Black, 0.86), new GradientStop(C.Black(0), 1) }, 90);
        }
        stage.Children.Add(U.V(4, bar, body.Grow()));
    }
    void Start() { if (view == null || view.ScrollableHeight < 2) return; at = view.VerticalOffset >= view.ScrollableHeight - 2 ? 0 : view.VerticalOffset; view.ScrollToVerticalOffset(at); rolling = true; Refresh(); Frames.Add(roll); }
    void Stop(bool refresh = true) { if (!rolling) return; rolling = false; Frames.Remove(roll); if (refresh && Live) Refresh(); }
    void Roll(double dt) {
        if (view == null) return; if (Math.Abs(view.VerticalOffset - at) > 24 && view.IsLoaded && view.ScrollableHeight > 0) at = view.VerticalOffset;
        at += Speed * dt; if (view.ScrollableHeight > 0 && at >= view.ScrollableHeight) { view.ScrollToVerticalOffset(view.ScrollableHeight); Stop(); } else view.ScrollToVerticalOffset(at);
    }
    void New() { n.Create(); Edit(true); }
    void Edit(bool on) { Stop(false); editing = on; Refresh(); if (on) { App.Manager.Active?.TakeFocus(); Ui.Later(() => { edit.Focus(); edit.CaretIndex = edit.Text.Length; }); } }
}
