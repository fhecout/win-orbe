namespace WinOrbe;

static class CentralView {
    public static FrameworkElement Make(CentralTab t) { FrameworkElement v = t switch { CentralTab.sound => new SoundPanel(), CentralTab.performance => new PerformancePanel(), _ => new NetworkPanel() }; v.Height = Tabs.Height; v.Margin = new Thickness(Sp.PanelInset, 0, Sp.PanelInset, 0); return v; }
    public static Border Card(UIElement c, double pad = 12) => new Border { CornerRadius = new CornerRadius(Sp.CardRadius), Background = App.Settings.EffectiveTheme == Theme.black ? C.Down(C.Rgb(0x202022), C.Rgb(0x161617)) : (Brush)C.White(0.08).B(), BorderBrush = C.White(0.06).B(), BorderThickness = new Thickness(0.75), Padding = new Thickness(pad), Child = c };
    /// Entrada em sequência.
    public static T Enter<T>(this T e, int n) where T : FrameworkElement { if (Motion.Still) return e; var t = new TranslateTransform(0, 12); e.RenderTransform = t; e.Opacity = 0; Ui.After(0.03 + n * 0.05, () => { e.Fade(1, 0.2); new Spring(12, v => t.Y = v).To(0, 0.36, 0.84); }); return e; }
    public static FrameworkElement Icon(Owner o, double s = 22) => o.Icon != null ? U.Pic(o.Icon, s) : (FrameworkElement)U.Card(new Ico(o.Symbol, s * 0.5, o.Color), s * 0.25, o.Color.Fade(0.18).B()).Sized(s, s);
    public static FrameworkElement Note(string text, OrbeMood mood = OrbeMood.idle) => U.V(10, new OrbeBadge(mood).Center(), U.Caption(text).Wrap().Middle()).Center();
    public static FrameworkElement Skeleton() { var c = U.V(9).Pad(14, 8); for (int i = 0; i < 6; i++) { var b = U.H(9, U.Card(null, 6, C.White(0.08).B()).Sized(22, 22), U.Card(null, 4, C.White(0.08).B()).Sized(120 + i * 37 % 60, 8).MidY(), U.Card(null, 4, C.White(0.05).B()).Sized(-1, 8).MidY().Grow()); b.Opacity = 1 - i * 0.14; c.Children.Add(b); } return c; }
}

/// Desenho que se mexe só enquanto está à vista.
abstract class Scene : FrameworkElement {
    double wait; bool on; protected double Fps = 30; bool active = true; public bool Active { set { active = value; Sync(); } }
    protected Scene() { IsHitTestVisible = false; IsVisibleChanged += (s, e) => Sync(); Loaded += (s, e) => Sync(); Unloaded += (s, e) => Sync(); }
    void Sync() { bool n = active && IsVisible && IsLoaded && !Motion.Still; if (n == on) return; on = n; if (n) Frames.Add(Tick); else { Frames.Remove(Tick); InvalidateVisual(); } }
    void Tick(double dt) { wait += dt; if (wait < 0.9 / Fps) return; Step(Math.Min(0.1, wait)); wait = 0; InvalidateVisual(); } protected abstract void Step(double dt);
}

sealed class Treadmill : Grid {
    readonly Belt belt; readonly OrbeFigure fig; public Treadmill() {
        Width = 74; Height = 56; fig = new OrbeFigure(42, OrbeStyle.Current(OrbeMood.idle)) { LookAt = new Point(1, 0.1) }; fig.HorizontalAlignment = HorizontalAlignment.Center; fig.VerticalAlignment = VerticalAlignment.Bottom; var turn = new RotateTransform(); var up = new TranslateTransform(0, -8); fig.RenderTransformOrigin = new Point(0.5, 1); fig.RenderTransform = new TransformGroup { Children = { turn, up } };
        belt = new Belt { Moved = (ph, load) => { double s = Math.Sin(ph * Math.PI); fig.Stride = s; turn.Angle = 2 + load * 9; up.Y = -8 - Math.Abs(s) * (1.5 + load * 3.5); } }; Children.Add(belt); Children.Add(fig);
    }
    public double Cpu { set { belt.Load = Math.Max(0, Math.Min(1, value)); var m = value >= 0.85 ? OrbeMood.hot : value >= 0.5 ? OrbeMood.busy : OrbeMood.idle; if (m != fig.Mood) { fig.Mood = m; fig.Style2 = OrbeStyle.Current(m); } } }
    sealed class Belt : Scene {
        public double Load; public Action<double, double> Moved; double phase, speed = 1.3; public Belt() => Fps = 60; protected override void Step(double dt) { speed += (1.3 + Load * 6.5 - speed) * Math.Min(1, dt * 3); phase += dt * speed; Moved(phase, Load); }
        protected override void OnRender(DrawingContext dc) { var r = new Rect(1, ActualHeight - 9, Math.Max(0, ActualWidth - 2), 8); dc.DrawRoundedRectangle(C.White(0.13).B(), null, r, 4, 4); dc.PushClip(new RectangleGeometry(r, 4, 4)); var pen = Shapes.Pen(C.White(0.4), 1.5); for (double x = -(phase * 11 % 11); x < ActualWidth + 11; x += 11) dc.DrawLine(pen, new Point(x + 3, r.Top + 1.5), new Point(x, r.Bottom - 1.5)); dc.Pop(); }
    }
}

/// A memória como blocos, na cor de quem usa.
sealed class MemoryBlocks : FrameworkElement {
    Color[] colors = new Color[0]; int count = 16; public MemoryBlocks() { Height = 34; }
    public void Set(double used, double totalGB, List<ProcessService.Group> groups) {
        int gb = (int)Math.Round(totalGB); count = gb >= 8 && gb <= 32 ? gb / 2 * 2 : 16; int filled = (int)Math.Round(Math.Max(0, Math.Min(1, used)) * count); var s = groups.OrderByDescending(g => g.Memory).ToList(); double total = s.Sum(g => g.Memory);
        colors = Enumerable.Range(0, filled).Select(i => { if (total <= 0) return C.Purple; double t = (i + 0.5) / filled * total; foreach (var g in s.Take(6)) { t -= g.Memory; if (t <= 0) return g.Owner.Color; } return C.White(0.34); }).ToArray(); InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc) { int cols = count / 2; double w = (ActualWidth - (cols - 1) * 3) / cols, h = (ActualHeight - 3) / 2; if (w <= 0) return; for (int r = 0; r < 2; r++) for (int c = 0; c < cols; c++) { int i = c * 2 + r; dc.DrawRoundedRectangle((i < colors.Length ? colors[i] : C.White(0.08)).B(), null, new Rect(c * (w + 3), r * (h + 3), w, h), 4, 4); } }
}

sealed class PerformancePanel : View {
    readonly SystemService s = App.System; readonly ProcessService p = App.Processes; bool cpu = true; string open; readonly TextBlock cpuT = U.Digits("", 20, C.Blue), memT = U.Digits("", 20, C.Purple), heat = U.Micro(""), memory = U.Micro(""), pressure = U.Micro(""), head = U.Title("", 0.95); readonly Treadmill mill = new Treadmill(); readonly Sparkline line = new Sparkline(C.Blue); readonly MemoryBlocks blocks = new MemoryBlocks(); readonly Border a, b; readonly ContentControl list = new ContentControl { Focusable = false }; readonly Flex rows = U.V(0); ScrollViewer scroll;
    public PerformancePanel() {
        Watch(s, p); a = Pick(CentralView.Card(U.V(3, U.H(4, U.Title("Processador", 0.95).Grow(), cpuT), U.Space(), U.H(10, mill, U.V(5, ((FrameworkElement)line).Grow(), heat).Grow()).Sized(-1, 60))), true); b = Pick(CentralView.Card(U.V(3, U.H(4, U.Title("Memória", 0.95).Grow(), memT), U.Space(), blocks, memory.Pad(0, 3, 0, 0), pressure)), false);
        var left = U.V(10, a.Grow().Enter(0), b.Grow().Enter(1)).Sized(290, -1); var top = U.H(4, head.Grow(), new Pill("Gerenciador de Tarefas", () => Shell.Open("taskmgr.exe"))).Sized(-1, 22).Pad(12, 10, 12, 4); scroll = U.Scroll(rows); rows.Margin = new Thickness(6, 0, 6, 8); Children.Add(U.H(10, left, CentralView.Card(U.V(0, top, ((FrameworkElement)list).Grow()), 0).Grow().Enter(2)));
    }
    Border Pick(Border c, bool isCpu) { c.OnTap(() => { cpu = isCpu; open = null; Refresh(); }); c.Tip("Ver o que mais usa " + (isCpu ? "o processador" : "a memória")); return c; }
    protected override void Shown() { s.Begin(); p.Begin(); } protected override void Hidden() { s.End(); p.End(); }
    protected override void Refresh() {
        cpuT.Text = Math.Round(s.Cpu * 100) + "%"; memT.Text = Math.Round(s.Memory * 100) + "%"; mill.Cpu = s.Cpu; line.Set(s.CpuHistory); heat.Text = s.Cpu >= 0.85 ? "Trabalhando pesado" : s.Cpu >= 0.5 ? "Bem ocupado" : "Tranquilo"; blocks.Set(s.Memory, s.MemTotalGB, p.Groups); memory.Text = $"{s.MemUsedGB.ToString("0.0", App.Pt)} de {Math.Round(s.MemTotalGB)} GB em uso" + (s.SwapGB >= 0.1 ? $", {s.SwapGB.ToString("0.0", App.Pt)} GB no disco" : "");
        pressure.Text = s.Memory < 0.8 ? "Memória suficiente agora" : s.Memory < 0.92 ? "A memória está apertada" : "Falta memória: feche algum aplicativo"; pressure.Foreground = (s.Memory < 0.8 ? C.Green : s.Memory < 0.92 ? C.Yellow : C.Red).B(); void edge(Border x, bool on, Color c) { x.BorderBrush = (on ? c.Fade(0.75) : C.White(0.06)).B(); x.BorderThickness = new Thickness(1.5); } edge(a, cpu, C.Blue); edge(b, !cpu, C.Purple);
        head.Text = cpu ? "O que mais usa o processador" : "O que mais usa a memória"; if (p.Groups.Count == 0 || cpu && !p.HasCpu) { if (list.Content == null || list.Content == scroll) list.Content = CentralView.Skeleton(); return; } if (list.Content != scroll) list.Content = scroll;
        double val(double x, double y) => cpu ? x : y; string text(double x, double y) => cpu ? (x * 100).ToString(x < 0.1 ? "0.0" : "0", App.Pt) + "%" : ProcessService.Size(y); var g = p.Groups.OrderByDescending(x => val(x.Cpu, x.Memory)).Take(14).ToList(); double max = Math.Max(val(g[0].Cpu, g[0].Memory), 0.0001); rows.Children.Clear();
        foreach (var x in g) {
            bool on = open == x.Owner.Id; var chev = new Ico(on ? "chevron.down" : "chevron.right", 9, C.Text2); var v = U.Digits(text(x.Cpu, x.Memory), 11, null, FontWeights.Medium).Sized(62, -1); v.TextAlignment = TextAlignment.Right; var row = U.Card(U.H(9, CentralView.Icon(x.Owner), U.Body(x.Owner.Name).Sized(170, -1), new Bar(8, x.Owner.Color, val(x.Cpu, x.Memory) / max).Grow(), v, chev), 9, C.White(on ? 0.07 : 0.001).B(), 6).Sized(-1, 30);
            row.MouseEnter += (o, e) => row.Background = C.White(0.07).B(); row.MouseLeave += (o, e) => row.Background = C.White(on ? 0.07 : 0.001).B(); row.OnTap(() => { open = on ? null : x.Owner.Id; Refresh(); }); rows.Children.Add(row); if (!on) continue; var det = U.V(0).Pad(37, 0, 24, 4); var its = x.Items.OrderByDescending(i => val(i.Cpu, i.Memory)).Take(5).ToList();
            foreach (var i in its) { TextBlock r(string t, double w) { var q = U.Digits(t, 10, C.Text2, FontWeights.Normal).Sized(w, -1); q.TextAlignment = TextAlignment.Right; return q; } det.Children.Add(U.H(4, U.Text(i.Name, 10, C.Text2).Grow(), r((i.Cpu * 100).ToString("0.0", App.Pt) + "% de CPU", 84), r(ProcessService.Size(i.Memory), 62)).Sized(-1, 18)); } if (x.Items.Count > its.Count) det.Children.Add(U.Micro($"e mais {x.Items.Count - its.Count} processos").Sized(-1, 18)); rows.Children.Add(det);
        }
    }
}

/// Barra larga de volume.
sealed class LevelSlider : FrameworkElement {
    double value; Color tint; bool active; readonly Action<double> change; readonly string name; public LevelSlider(double height, Color tint, string name, Action<double> change) { Height = height; this.tint = tint; this.change = change; this.name = name; Cursor = Cursors.Hand; VerticalAlignment = VerticalAlignment.Center; this.Tip(name); ToolTip = null; }
    public void Set(double v, Color c) { if (active) return; if (Math.Abs(v - value) < 0.0005 && c == tint) return; value = Math.Max(0, Math.Min(1, v)); tint = c; InvalidateVisual(); }
    void Move(MouseEventArgs e) { value = Math.Max(0, Math.Min(1, e.GetPosition(this).X / Math.Max(1, ActualWidth))); InvalidateVisual(); change(value); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { active = true; CaptureMouse(); Move(e); e.Handled = true; } protected override void OnMouseMove(MouseEventArgs e) { if (active) Move(e); } protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!active) return; active = false; ReleaseMouseCapture(); InvalidateVisual(); e.Handled = true; } protected override void OnLostMouseCapture(MouseEventArgs e) { active = false; }
    protected override void OnRender(DrawingContext dc) { double w = ActualWidth, h = ActualHeight, r = h / 2; dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), r, r)); dc.DrawRectangle(C.White(0.1).B(), null, new Rect(0, 0, w, h)); double x = w * value; if (value > 0) { dc.DrawRectangle(tint.B(), null, new Rect(0, 0, x, h)); if (h > 12) dc.DrawRoundedRectangle(C.White(active ? 0.95 : 0.6).B(), null, new Rect(Math.Max(3, x - 7), h * 0.28, 3, h * 0.44), 1.5, 1.5); } dc.Pop(); }
}

sealed class SoundWaves : Scene {
    public string Symbol = "speaker.fill"; public double Level; public bool Playing, Incoming; public Color Tint = C.Blue; double phase; public SoundWaves() { Width = 60; Height = 44; } protected override void Step(double dt) => phase += dt * 1.1;
    protected override void OnRender(DrawingContext dc) { var c = new Point(20, ActualHeight / 2); int lit = Level <= 0.005 ? 0 : 1 + (int)(Level * 2.99); for (int i = 0; i < 3; i++) { bool on = i < lit; double a = on ? 1 : 0.16; if (Playing && on) a = 0.4 + 0.6 * (0.5 + 0.5 * Math.Cos((Incoming ? phase + i / 3.0 : phase - i / 3.0) * 2 * Math.PI)); dc.DrawGeometry(null, Shapes.Pen((on ? Tint : Colors.White).Fade(a), 3), Shapes.Arc(c, 21 + i * 7, -34, 34)); } Icons.Draw(dc, Symbol, Brushes.White, new Point(18, ActualHeight / 2), 21); }
}

sealed class SoundPanel : View {
    readonly MixerService m = App.Mixer; readonly Side outp, inp; readonly ContentControl list = new ContentControl { Focusable = false }; readonly Flex rows = U.V(0).Pad(6, 0, 6, 8); readonly Pill reset; string key; readonly List<Action> updates = new List<Action>();
    public SoundPanel() {
        Watch(m); outp = new Side(m, false); inp = new Side(m, true); reset = new Pill("Tudo em 100%", m.Reset); var top = U.H(4, U.Title("Volume por aplicativo", 0.95).Grow(), reset).Sized(-1, 22).Pad(12, 10, 12, 4); Children.Add(U.H(10, U.V(10, outp.View.Grow().Enter(0), inp.View.Grow().Enter(1)).Sized(330, -1), CentralView.Card(U.V(0, top, ((FrameworkElement)list).Grow()), 0).Grow().Enter(2)));
    }
    protected override void Shown() => m.Begin(); protected override void Hidden() => m.End();
    protected override void Refresh() {
        outp.Update(); inp.Update(); reset.Visibility = m.Changed100 ? Visibility.Visible : Visibility.Hidden; var k = m.Loaded + string.Join(",", m.List.Select(r => r.Id)); if (k != key) { key = k; updates.Clear(); rows.Children.Clear(); if (!m.Loaded) list.Content = CentralView.Skeleton(); else if (m.List.Count == 0) list.Content = CentralView.Note("Abra um aplicativo que toca som\ne ele aparece aqui."); else { foreach (var r in m.List) rows.Children.Add(Row(r.Id)); list.Content = U.Scroll(rows); } } foreach (var u in updates) u();
    }
    UIElement Row(string id) {
        MixerService.AppRow r() => m.List.Find(x => x.Id == id); var f = r(); var sl = new LevelSlider(16, f.Owner.Color, "Volume de " + f.Owner.Name, v => { var x = r(); if (x != null) m.SetVolume(x, v); }); var t = U.Digits("", 11, null, FontWeights.Medium).Sized(38, -1); t.TextAlignment = TextAlignment.Right; var bars = new PlaybackBars(false, C.Green, 3, 9); var mute = new IconButton("speaker.wave.2.fill", 11, () => { var x = r(); if (x != null) m.ToggleMute(x); }, "Silenciar " + f.Owner.Name, 24);
        updates.Add(() => { var x = r(); if (x == null) return; sl.Set(x.Muted ? 0 : x.Volume, x.Owner.Color); t.Text = x.Muted ? "Mudo" : Math.Round(x.Volume * 100) + "%"; t.Foreground = (x.Muted ? C.Text3 : C.Text).B(); bars.Playing = x.Playing; bars.Opacity = x.Playing ? 1 : 0; mute.Symbol = x.Muted ? "speaker.slash.fill" : "speaker.wave.2.fill"; mute.Tint = x.Muted ? C.Red : C.Text; }); return U.H(9, CentralView.Icon(f.Owner, 26), U.H(5, U.Body(f.Owner.Name).Grow(), bars).Sized(118, -1), sl.Grow(), t, mute).Pad(6, 0).Sized(-1, 38);
    }
    sealed class Side {
        public readonly Border View; readonly MixerService m; readonly bool input; readonly SoundWaves waves = new SoundWaves(); readonly TextBlock name = U.Title("", 0.95), sub = U.Micro(""), pct = U.Digits("", 20); readonly LevelSlider slider; readonly IconButton mute;
        public Side(MixerService m, bool input) {
            this.m = m; this.input = input; slider = new LevelSlider(28, C.Blue, input ? "Volume do microfone" : "Volume", v => m.SetVolume(v, input)); mute = new IconButton("mic.fill", 12, () => m.SetMuted(!S.Muted, input), input ? "Silenciar o microfone" : "Silenciar o som", 28); Press pick = null; pick = new Press(U.H(4, name, new Ico("chevron.down", 9, C.Text2)), () => { App.Manager.Active?.TakeFocus(); U.Menu(S.Devices.Select(d => (object)U.Item(d.Name, () => m.Select(d), d.Id == S.Current)).ToArray()).Popup(pick); }, 0.97) { HorizontalAlignment = HorizontalAlignment.Left }.Tip(input ? "Trocar o microfone" : "Trocar a saída de som");
            View = CentralView.Card(U.V(4, U.H(8, waves, U.V(1, pick, sub).MidY().Grow(), pct), U.Space(), U.H(8, slider.Grow(), mute)));
        }
        CoreAudio.Side S => input ? m.Input : m.Output;
        public void Update() {
            var s = S; var d = s.Device; double v = s.Muted ? 0 : s.Volume ?? 0; bool live = input ? m.Listening.Count > 0 : m.List.Any(r => r.Playing && !r.Muted); name.Text = d?.Name ?? (m.Loaded ? input ? "Nenhum microfone" : "Nenhuma saída de som" : "Procurando…"); name.MaxWidth = 150; sub.Text = input ? m.Listening.Count > 0 ? "Em uso por " + string.Join(", ", m.Listening.Select(o => o.Name)) : "Ninguém está ouvindo" : live ? "Tocando " + string.Join(", ", m.List.Where(r => r.Playing).Select(r => r.Owner.Name)) : "Nada tocando"; sub.Foreground = (input && live ? C.Orange : C.Text2).B();
            pct.Text = s.Volume == null ? "–" : s.Muted ? "Mudo" : Math.Round(v * 100) + "%"; var tint = s.Muted ? C.Text3 : input ? C.Orange : C.Blue; slider.Set(v, tint); slider.IsEnabled = s.Volume != null; mute.Symbol = input ? s.Muted ? "mic.slash.fill" : "mic.fill" : s.Muted ? "speaker.slash.fill" : "speaker.wave.2.fill"; mute.Tint = s.Muted ? C.Red : C.Text; mute.Active = s.Muted; waves.Symbol = input ? s.Muted ? "mic.slash.fill" : "mic.fill" : d != null && (d.Form == 3 || d.Form == 5) ? "headphones" : s.Muted ? "speaker.slash.fill" : "hifispeaker.fill"; waves.Level = v; waves.Playing = live; waves.Incoming = input; waves.Tint = tint; waves.Active = live && v > 0; waves.InvalidateVisual();
        }
    }
}

/// Orbe de um lado, internet do outro, e os dados passando no meio.
sealed class NetworkFlow : Grid {
    readonly Lanes lanes = new Lanes(); readonly OrbeFigure fig; public NetworkFlow() { Height = 40; fig = new OrbeFigure(32, OrbeStyle.Current(OrbeMood.idle)) { LookAt = new Point(0.8, 0) }; var globe = new Ico("globe.americas.fill", 27, C.Blue); var up = new TranslateTransform(); fig.RenderTransform = up; var g = new ScaleTransform(1, 1); globe.RenderTransform = g; globe.RenderTransformOrigin = new Point(0.5, 0.5); lanes.Ball = (on, t) => { up.Y = on ? -3 * Math.Max(0, 1 - t * 6) : 0; g.ScaleX = g.ScaleY = on ? 1 + 0.12 * Math.Max(0, (t - 0.85) / 0.15) : 1; fig.LookAt = on ? new Point(0.4 + t * 0.6, -0.6 * Math.Sin(t * Math.PI)) : new Point(0.8, 0); }; Children.Add(U.H(6, fig.MidY(), ((FrameworkElement)lanes).Grow(), globe)); }
    static double Strength(double r) => r < 100 ? 0 : Math.Max(0.12, Math.Min(1, Math.Log10(r / 100) / 5)); public void Set(double down, double up, bool ping) { lanes.D = Strength(down); lanes.U2 = Strength(up); if (lanes.Ping && !ping) lanes.Ball(false, 0); lanes.Ping = ping; lanes.Active = lanes.D + lanes.U2 > 0 || ping; lanes.InvalidateVisual(); }
    sealed class Lanes : Scene {
        public double D, U2; public bool Ping; public Action<bool, double> Ball; double pd, pu, pb; public Lanes() => Fps = 45; protected override void Step(double dt) { pd += dt * (0.16 + D * 0.6); pu += dt * (0.16 + U2 * 0.6); pb += dt * 1.9; if (Ping) Ball(true, 0.5 - 0.5 * Math.Cos(pb * Math.PI)); }
        protected override void OnRender(DrawingContext dc) { Lane(dc, -9, C.Orange, Ping ? 0 : U2, pu, false); Lane(dc, 9, C.Green, Ping ? 0 : D, pd, true); if (Ping) for (int k = 5; k >= 0; k--) { double t = 0.5 - 0.5 * Math.Cos((pb - k * 0.035) * Math.PI), r = 5 - k * 0.55; dc.DrawEllipse(C.White(k == 0 ? 1 : 0.3 - k * 0.045).B(), null, new Point(6 + t * (ActualWidth - 12), ActualHeight / 2 - Math.Sin(t * Math.PI) * 13), r, r); } }
        void Lane(DrawingContext dc, double bend, Color c, double s, double ph, bool rev) { Point P(double t) => new Point(3 + t * (ActualWidth - 6), ActualHeight / 2 + bend * (0.35 + 0.65 * Math.Sin(t * Math.PI))); var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(P(0), false, false); for (int i = 1; i <= 24; i++) x.LineTo(P(i / 24.0), true, true); } dc.DrawGeometry(null, Shapes.Pen(C.White(0.13), 1.5), g); if (s <= 0) return; int n = 1 + (int)Math.Round(s * 8); for (int i = 0; i < n; i++) { double raw = (ph + i / (double)n) % 1, t = rev ? 1 - raw : raw, r = 2 + s * 1.4; dc.DrawEllipse(c.Fade(Math.Min(1, Math.Min(raw, 1 - raw) * 8)).B(), null, P(t), r, r); } }
    }
}

sealed class NetworkPanel : View {
    readonly NetworkService n = App.Network; readonly NetworkFlow flow = new NetworkFlow(); readonly TextBlock down = U.Digits("", 13, C.Green), up = U.Digits("", 13, C.Orange); readonly Border ping, speed; readonly ContentControl list = new ContentControl { Focusable = false }; readonly Flex rows = U.V(0).Pad(6, 0, 6, 8), cols; readonly Pill allow; ScrollViewer scroll; string testKey;
    public NetworkPanel() {
        Watch(n); var now = CentralView.Card(U.V(6, U.Title("Uso agora", 0.95), flow, U.H(8, U.V(0, U.Micro("Recebendo"), down).Grow(), U.V(0, U.Micro("Enviando"), up).Grow()))); ping = CentralView.Card(null, 10); speed = CentralView.Card(null, 10); allow = new Pill("Medir por aplicativo", n.AllowPerApp, App.Settings.AccentFill); allow.Tip("O Windows pede sua permissão uma vez. O Win Orbe só conta os bytes de cada programa.");
        TextBlock col(string s) { var t = U.Micro(s, C.Text3).Sized(74, -1); t.TextAlignment = TextAlignment.Right; return t; } cols = U.H(4, U.Space(), col("Recebe"), col("Envia"), col("Total")).Pad(12, 0, 12, 2); scroll = U.Scroll(rows); var top = U.H(4, U.Title("Quem está usando a internet", 0.95).Grow(), allow).Sized(-1, 22).Pad(12, 10, 12, 4);
        Children.Add(U.H(10, U.V(8, now.Grow().Enter(0), ping.Sized(-1, 62).Enter(1), speed.Sized(-1, 62).Enter(2)).Sized(300, -1), CentralView.Card(U.V(0, top, cols, ((FrameworkElement)list).Grow()), 0).Grow().Enter(3)));
    }
    protected override void Shown() => n.Begin(); protected override void Hidden() => n.End();
    static string Bytes(double b) => b < 1000 ? "0 KB" : b >= 1e9 ? (b / 1e9).ToString("0.0", App.Pt) + " GB" : b >= 1e6 ? (b / 1e6).ToString("0.0", App.Pt) + " MB" : (b / 1e3).ToString("0") + " KB";
    protected override void Refresh() {
        flow.Set(n.Down, n.Up, n.Ping == TestState.running); down.Text = SystemService.Rate(n.Down); up.Text = SystemService.Rate(n.Up); var k = n.Ping + "" + n.Speed + n.PingAvg + n.SpeedDown + n.SpeedUp; if (k != testKey) { testKey = k; ping.Child = Ping(); speed.Child = Speed(); } allow.Show(!n.PerApp && IntPtr.Size == 8); cols.Show(n.PerApp);
        if (!n.Measuring) { list.Content = CentralView.Skeleton(); return; } var g = n.PerApp ? n.Groups.OrderByDescending(x => x.Down + x.Up).ThenByDescending(x => x.Total).Take(30).ToList() : n.Groups.OrderByDescending(x => x.Connections).Take(30).ToList(); if (g.Count == 0) { list.Content = CentralView.Note(n.PerApp ? "Contando… Use a internet e os aplicativos aparecem aqui." : "Nenhum aplicativo conectado agora."); return; } if (list.Content != scroll) list.Content = scroll; rows.Children.Clear();
        foreach (var x in g) { TextBlock v(string s, Color c, double w = 74) { var t = U.Digits(s, 11, c, FontWeights.Medium).Sized(w, -1); t.TextAlignment = TextAlignment.Right; return t; } var r = U.H(4, CentralView.Icon(x.Owner), U.Body(x.Owner.Name).Pad(5, 0, 0, 0).Grow()); if (n.PerApp) { r.Children.Add(v(x.Down < 100 ? "–" : SystemService.Rate(x.Down), x.Down < 100 ? C.Text3 : C.Green)); r.Children.Add(v(x.Up < 100 ? "–" : SystemService.Rate(x.Up), x.Up < 100 ? C.Text3 : C.Orange)); r.Children.Add(v(Bytes(x.Total), C.Text)); } else r.Children.Add(v(x.Connections == 1 ? "1 conexão" : x.Connections + " conexões", C.Text2, 90)); rows.Children.Add(r.Pad(6, 0).Sized(-1, 30)); }
    }
    UIElement Test(string symbol, string title, string sub, Color subTint, UIElement right) => U.H(9, new Ico(symbol, 16, C.Text2).Sized(24, -1), U.V(1, U.Title(title, 0.95), U.Micro(sub, subTint)).MidY().Grow(), right).MidY();
    UIElement Ping() {
        if (n.Ping == TestState.running) return Test("speedometer", "Ping", "Enviando 10 sinais…", C.Text2, new Dots(5, C.Blue, 0.3)); if (n.Ping == TestState.failed) return Test("speedometer", "Ping", n.PingError, C.Red, new Pill("De novo", n.RunPing)); if (n.Ping == TestState.idle) return Test("speedometer", "Ping", "Tempo de resposta da internet", C.Text2, new Pill("Medir", n.RunPing));
        var c = n.PingAvg < 50 && n.PingLoss == 0 && n.PingJitter <= 20 ? C.Green : n.PingAvg < 120 && n.PingLoss < 5 ? C.Yellow : C.Red; var t = n.PingLoss > 0 ? $"{n.PingLoss:0}% dos sinais se perderam" : c == C.Green ? "Ótimo para jogo e chamada" : n.PingAvg >= 120 ? "Lento para chamada e jogo" : n.PingJitter > 20 ? "Resposta instável" : "Bom para chamada"; return Test("speedometer", "Ping " + Math.Round(n.PingAvg) + " ms", t, c, U.H(8, new PingBars(n.PingTimes), new IconButton("arrow.clockwise", 10, n.RunPing, "Medir de novo", 22)));
    }
    UIElement Speed() => n.Speed switch { TestState.running => Test("wifi", "Velocidade", "Medindo…", C.Text2, new Countdown(NetworkService.SpeedSeconds)), TestState.failed => Test("wifi", "Velocidade", n.SpeedError, C.Red, new Pill("De novo", n.RunSpeed)), TestState.done => Test("wifi", $"↓ {n.SpeedDown.ToString("0", App.Pt)}  ↑ {n.SpeedUp.ToString("0", App.Pt)} Mbps", n.SpeedDown >= 100 ? "Rápida para tudo" : n.SpeedDown >= 25 ? "Boa para vídeo e chamada" : "Dá para o básico", n.SpeedDown >= 25 ? C.Green : C.Yellow, new IconButton("arrow.clockwise", 10, n.RunSpeed, "Medir de novo", 22)), _ => Test("wifi", "Velocidade", "Leva uns 20 segundos e gasta dados", C.Text2, new Pill("Medir", n.RunSpeed)) };
    sealed class PingBars : FrameworkElement { readonly double?[] t; public PingBars(double?[] t) { this.t = t; Width = t.Length * 7 - 3; Height = 24; VerticalAlignment = VerticalAlignment.Center; } protected override void OnRender(DrawingContext dc) { double top = Math.Max(30, t.Max() ?? 1); for (int i = 0; i < t.Length; i++) { double h = t[i] is double v ? Math.Max(5, 24 * v / top) : 5; dc.DrawRoundedRectangle((t[i] == null || t[i] >= 120 ? C.Red : t[i] < 50 ? C.Green : C.Yellow).B(), null, new Rect(i * 7, 24 - h, 4, h), 2, 2); } } }
    sealed class Countdown : Scene { readonly double sec; double t; public Countdown(double s) { sec = s; Width = Height = 24; VerticalAlignment = VerticalAlignment.Center; Fps = 20; } protected override void Step(double dt) => t += dt; protected override void OnRender(DrawingContext dc) { var c = new Point(12, 12); dc.DrawEllipse(null, Shapes.Pen(C.White(0.14), 3), c, 10.5, 10.5); dc.DrawGeometry(null, Shapes.Pen(C.Blue, 3), Shapes.Arc(c, 10.5, -90, -90 + 359.9 * Math.Min(1, Math.Max(0.02, t / sec)))); } }
}
