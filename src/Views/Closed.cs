using System.Windows.Media.Imaging;

namespace WinOrbe;

/// Os dois lados da ilha fechada: Orbe, uso dos agentes e o que está acontecendo agora.
sealed class Compact : Grid {
    public static string Key => App.Usage.Key + "|" + App.Manager.OrbeSlot + "|" + App.Activities.Primary?.Id + "|" + App.Settings.UsagePercent + App.Settings.OrbeInNotch;
    public Compact() {
        var m = App.Manager; double h = Manager.NotchH, side = Sp.CompactSide; IsHitTestVisible = false; Height = h; VerticalAlignment = VerticalAlignment.Top;
        FrameworkElement orbe() => new StyledOrbe(Math.Min(20, h - 12)).Sized(Sp.UsageRing, h);
        var a = App.Activities.Primary;
        Border wrap(FrameworkElement e, bool left) => new Border { Width = side - 6, Height = h - 8, Margin = left ? new Thickness(6, 4, 0, 4) : new Thickness(0, 4, 6, 4), Child = e };
        if (a != null && a.Edge) {
            var ends = U.H(0, App.Usage.SideWidth > 0 ? new UsageSide(false, h) : null, m.OrbeSlot > 0 || App.Settings.OrbeInNotch ? orbe() : null).Right(); Children.Add(U.H(0, new Border { Width = 62, Height = h, Child = a.Leading() }, App.Usage.SideWidth > 0 ? new UsageSide(true, h) : null).Left()); Children.Add(ends); return;
        }
        var l = U.H(0, m.OrbeSlot > 0 ? U.Gap(m.OrbeSlot, 1) : null, App.Usage.SideWidth > 0 ? new UsageSide(true, h) : null, a != null ? wrap(a.Leading(), true) : null).Left();
        FrameworkElement usageR = App.Usage.SideWidth > 0 ? new UsageSide(false, h) : null;
        if (usageR != null && App.Settings.OrbeInNotch && m.OrbeSlot == 0) usageR = U.Z(usageR, orbe().Right());
        var r = U.H(0, a != null ? wrap(a.Trailing(), false) : null, usageR, m.OrbeSlot > 0 ? orbe() : null).Right();
        Children.Add(l); Children.Add(r);
    }
}

/// Aviso temporário: ícone, título, explicação e botões.
sealed class ActivityView : Grid {
    public ActivityView(Activity a) {
        Background = Brushes.Transparent; Margin = new Thickness(16, Manager.NotchH, 16, 0);
        FrameworkElement art = a.Art != null ? a.Art() : a.Icon != null
            ? U.Z(U.Pic(a.Icon, 36), new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = a.Tint.B(), BorderBrush = Brushes.Black, BorderThickness = new Thickness(1.5), Margin = new Thickness(0, 0, -4, -3), Child = new Ico(a.Symbol, 8.5, a.Tint == Colors.White ? Colors.Black : Colors.White) }.Right().Bottom()).Sized(36, 36)
            : U.Card(new Ico(a.Symbol, 17, a.Tint), 17, a.Tint.Fade(0.16).B()).Sized(34, 34);
        art.VerticalAlignment = VerticalAlignment.Center;
        var text = U.V(1, U.Title(a.Title), a.Subtitle == null ? null : U.Caption(a.Subtitle)).MidY().Grow();
        Pill b1 = a.SecondaryTitle == null ? null : new Pill(a.SecondaryTitle, () => { App.Manager.DismissTemporary(); a.Secondary?.Invoke(); });
        Pill b2 = a.ActionTitle == null ? null : new Pill(a.ActionTitle, () => { App.Manager.DismissTemporary(); a.Action?.Invoke(); }, a.Tint == Colors.White ? C.Blue : a.Tint, null, Light(a.Tint) ? Colors.Black : Colors.White);
        Children.Add(U.H(10, art, text, b1, b2).MidY());
    }
    static bool Light(Color c) => c != Colors.White && 0.299 * c.R + 0.587 * c.G + 0.114 * c.B > 165;
}

sealed class DropZone : Grid {
    public DropZone() {
        var box = new System.Windows.Shapes.Rectangle { RadiusX = 16, RadiusY = 16, Stroke = C.White(0.22).B(), StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 3.3 } };
        var ico = new Ico("tray.and.arrow.down.fill", 26, Colors.White); var k = new ScaleTransform(0.96, 0.96); ico.RenderTransform = k; ico.RenderTransformOrigin = new Point(0.5, 0.5);
        var g = U.Z(box, U.V(8, ico, U.Body("Solte para guardar na bandeja", C.Text2).Middle()).Center()); g.Margin = new Thickness(12, Manager.NotchH + 2, 12, 12); Children.Add(g);
        if (Motion.Still) return;
        var a = new System.Windows.Media.Animation.DoubleAnimation(0.96, 1.06, TimeSpan.FromSeconds(0.7)) { AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever };
        k.BeginAnimation(ScaleTransform.ScaleXProperty, a); k.BeginAnimation(ScaleTransform.ScaleYProperty, a);
    }
}

/// Prévia de uma linha antes de abrir: agente, reunião ou música.
sealed class Peek : Grid {
    static AgentSession Busy => App.Settings.AgentsEnabled ? App.Agents.Primary : null;
    public static bool Has => Busy != null || App.Calendar.Soon != null || (App.Settings.MusicEnabled && App.Music.HasTrack);
    public Peek() {
        IsHitTestVisible = false; Margin = new Thickness(14, Manager.NotchH, 14, 0);
        FrameworkElement line(string t, string s) => U.V(0, U.Title(t, 0.92), U.Micro(s, C.White(0.62), 1.08)).MidY().Grow();
        var a = Busy; var e = App.Calendar.Soon; Flex row;
        if (a != null) row = U.H(9, a.Icon != null ? U.Pic(a.Icon, 26) : (UIElement)a.Mark(14).Sized(26, 26), line(a.Header, a.Title.Length == 0 ? a.Status.Title() : a.Title), new PulseDot(a.Active ? a.Accent : a.Status.Tint()));
        else if (e != null) row = U.H(9, new Ico(e.Meeting != null ? "video.fill" : "calendar", 14, C.Green).Sized(26, 26), line(App.Settings.PrivacyMode ? "Compromisso" : e.Title, CalendarService.Countdown(e.Start)));
        else row = U.H(9, U.RoundPic(App.Music.Artwork, 28, 7), line(App.Music.Title, App.Music.Artist.Length == 0 ? App.Music.Player : App.Music.Artist), new PlaybackBars(App.Music.Playing, Colors.White, 4, 11));
        Children.Add(row.MidY());
    }
}

/// Capa do álbum e barrinhas dançando, na cor da capa.
sealed class MusicMark : View {
    readonly Border art; readonly PlaybackBars bars; readonly double side; BitmapSource shown; bool first = true;
    public MusicMark(double side, double gap = 7) {
        this.side = side; art = new Border { Width = side, Height = side, CornerRadius = new CornerRadius(side * 0.26), VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Point(0.5, 0.5), BorderThickness = new Thickness(0.5), BorderBrush = C.White(0.18).B() };
        bars = new PlaybackBars(false, Colors.White, 4, side * 0.6); Children.Add(U.H(gap, art, bars).Left().MidY()); Watch(App.Music);
    }
    protected override void Refresh() {
        var m = App.Music; bars.Playing = m.Playing; bars.Color = m.Glow; art.Opacity = bars.Opacity = m.Playing ? 1 : 0.55; if (!first && shown == m.Artwork) return; bool pop = !first && !Motion.Still; first = false; shown = m.Artwork;
        art.Background = shown == null ? C.Rgb(0x3A3A3C).B() : new ImageBrush(shown) { Stretch = Stretch.UniformToFill }; art.Child = shown == null ? new Ico("music.note", side * 0.5, Colors.White) : null;
        // Música nova: a capa chega com um pulinho.
        if (pop) { var k = new ScaleTransform(0.6, 0.6); art.RenderTransform = k; new Spring(0.6, v => k.ScaleX = k.ScaleY = v).To(1, 0.36, 0.6); }
    }
}
/// O canto esquerdo do painel aberto, do outro lado do Orbe.
sealed class MusicCorner : View {
    readonly TextBlock name = U.Text("", 10.5, C.Text2, FontWeights.Medium); readonly Marquee line; double room; bool allowed = true;
    public MusicCorner() {
        line = new Marquee(name) { VerticalAlignment = VerticalAlignment.Center }; HorizontalAlignment = HorizontalAlignment.Left; VerticalAlignment = VerticalAlignment.Center; Background = Brushes.Transparent; Cursor = Cursors.Hand;
        Children.Add(U.H(8, new MusicMark(24), line)); Watch(App.Music, App.Settings); this.OnTap(() => App.Music.PlayPause());
    }
    /// Quanto cabe antes das abas.
    public void Fit(double space, bool on) { room = space; allowed = on; Layout2(); }
    void Layout2() { bool on = allowed && App.Settings.MusicInNotch && App.Settings.MusicEnabled && App.Music.HasTrack && room >= 58; Visibility = on ? Visibility.Visible : Visibility.Hidden; double w = Math.Min(150, room - 68); line.Show(w >= 50); if (w >= 50) line.Width = Math.Min(w, Math.Ceiling(name.DesiredSize.Width) + 1); }
    protected override void Refresh() { var m = App.Music; line.Text = m.Title; name.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); ToolTip = m.Title + (m.Artist.Length > 0 ? "\n" + m.Artist : "") + "\nClique para " + (m.Playing ? "pausar" : "tocar"); Layout2(); }
}
/// Põe a música na ilha fechada enquanto toca. Pausada, ela sai depois de 20 segundos.
static class MusicIsland {
    static Delay leave;
    public static void Start() { App.Music.Changed += Update; App.Settings.Changed += Update; }
    static void Stay() { leave?.Cancel(); leave = null; }
    static void Update() {
        var m = App.Music; bool may = App.Settings.MusicInNotch && App.Settings.MusicEnabled && m.HasTrack;
        if (may && m.Playing) { Stay(); App.Activities.SetLive(new Live { Id = "music", Priority = 5, Kind = WidgetKind.music, Edge = true, Leading = () => new MusicMark(20) { Margin = new Thickness(9, 0, 0, 0) }, Trailing = () => new Grid() }); }
        else if (!may) { Stay(); App.Activities.RemoveLive("music"); }
        else if (leave == null) leave = Ui.After(20, () => { leave = null; if (!App.Music.Playing) App.Activities.RemoveLive("music"); });
    }
}
