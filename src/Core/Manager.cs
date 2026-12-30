using System.Windows.Threading;
using Microsoft.Win32;

namespace WinOrbe;

enum State { collapsed, compact, hovering, expanding, expanded, pinned, editing, dragging, temporary, collapsing }

static class States {
    public static bool Expanded(this State s) => s == State.expanded || s == State.pinned || s == State.editing;
    public static bool Open(this State s) => s.Expanded() || s == State.expanding || s == State.collapsing;
    public static bool Closed(this State s) => s == State.collapsed || s == State.compact || s == State.hovering;
}

/// Aviso que aparece por alguns segundos.
sealed class Activity {
    public string Symbol, Title, Subtitle, ActionTitle, SecondaryTitle; public Color Tint = Colors.White;
    public Action Action, Secondary; public double Duration = 4; public ImageSource Icon; public Func<FrameworkElement> Art;
}
/// O que fica ao lado da ilha fechada enquanto algo acontece.
sealed class Live { public string Id; public int Priority; public Func<FrameworkElement> Leading, Trailing; public WidgetKind Kind; /* Ocupa a ponta esquerda e deixa a direita para o Orbe. */ public bool Edge; }

sealed class Activities : Observable {
    public List<Live> List { get; private set; } = new List<Live>();
    public Live Primary => List.FirstOrDefault();
    public void SetLive(Live a) {
        var old = List.FirstOrDefault(x => x.Id == a.Id);
        if (old != null && old.Priority == a.Priority) return;
        List = List.Where(x => x.Id != a.Id).Append(a).OrderByDescending(x => x.Priority).ToList(); Raise();
    }
    public void RemoveLive(string id) { if (List.Any(x => x.Id == id)) { List = List.Where(x => x.Id != id).ToList(); Raise(); } }
    public void Post(Activity a) => Ui.Post(() => App.Manager.Present(a));
}

enum CentralTab { sound, performance, network }
static class Tabs {
    public const double Width = 920, Height = 268;
    public static readonly CentralTab[] All = { CentralTab.sound, CentralTab.performance, CentralTab.network };
    public static string Title(this CentralTab t) => t switch { CentralTab.sound => "Som", CentralTab.performance => "Desempenho", _ => "Rede" };
    public static string Symbol(this CentralTab t) => t switch { CentralTab.sound => "speaker.wave.2.fill", CentralTab.performance => "cpu", _ => "network" };
}

/// O cérebro da ilha: em que estado ela está, de que tamanho ela fica e quando abre ou fecha.
sealed class Manager : Observable {
    public State State { get; private set; } = State.collapsed;
    public bool Pinned { get; private set; }
    public bool Peeking { get; private set; }
    public Activity Temporary { get; private set; }
    public Activity Toast { get; private set; }
    public CentralTab? Central { get; private set; }
    public bool CentralForward { get; private set; } = true;
    public double Pull { get; private set; }
    public int MenuHold; public bool Suspended, Locked;
    public const double PullThreshold = 30, CanvasW = 1400, CanvasH = 600, NotchW = 180, NotchH = 28;

    public List<Island> Islands { get; } = new List<Island>();
    public Island Active { get; private set; }
    public ExpandedView Panel { get; private set; }
    Delay open, close, phase, temp, toast; DispatcherTimer poll; IntPtr winHook; Native.WinEventProc hookProc;
    static Settings S => App.Settings;

    public bool IsOpen => State.Open();
    public Island Host => Active ?? Islands.FirstOrDefault();

    public void Start() {
        SyncScreens();
        S.Changed += () => Ui.Later(() => { SyncScreens(); Base(); Raise(); });
        App.Activities.Changed += Base; App.Usage.Changed += Base;
        App.Layout.Changed += Raise; App.Chat.Changed += Raise; App.Music.Changed += HeightCheck; App.Calendar.Changed += HeightCheck;
        SystemEvents.DisplaySettingsChanged += (s, e) => Ui.After(0.6, SyncScreens);
        SystemEvents.SessionSwitch += (s, e) => Ui.Post(() => {
            if (e.Reason == SessionSwitchReason.SessionLock) { Locked = true; Close(true); }
            if (e.Reason == SessionSwitchReason.SessionUnlock) { Locked = false; SyncScreens(); }
        });
        SystemEvents.PowerModeChanged += (s, e) => Ui.Post(() => { if (e.Mode == PowerModes.Suspend) Close(true); else if (e.Mode == PowerModes.Resume) Ui.After(1, SyncScreens); });
        hookProc = (h, ev, w, o, c, t, tm) => Ui.Post(() => { CheckForeground(); Ui.After(0.6, CheckForeground); });
        winHook = Native.SetWinEventHook(3, 3, IntPtr.Zero, hookProc, 0, 0, 0);
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent, new RoutedEventHandler((s, e) => MenuHold++));
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.ClosedEvent, new RoutedEventHandler((s, e) => MenuHold = Math.Max(0, MenuHold - 1)));
        // Monta o painel com calma, para a primeira abertura já sair lisa.
        Ui.After(1.2, () => { EnsurePanel(); SoundFx.Prepare(); });
    }
    void EnsurePanel() { if (Panel == null) { Panel = new ExpandedView(); Host?.Adopt(Panel); Raise(); } }

    // MARK: telas
    static string Key(System.Windows.Forms.Screen s) => s.DeviceName.Replace(@"\\.\", "");
    public static List<ScreenInfo> Connected() {
        var all = System.Windows.Forms.Screen.AllScreens.OrderByDescending(s => s.Primary).ThenBy(s => s.Bounds.X).ToList();
        return all.Select((s, i) => new ScreenInfo { Id = Key(s), Name = s.Primary ? "Monitor principal" : "Monitor " + (i + 1), Primary = s.Primary, X = s.Bounds.X, Y = s.Bounds.Y, W = s.Bounds.Width, H = s.Bounds.Height }).ToList();
    }
    public void SyncScreens() {
        var screens = Connected().Where(s => !S.ExcludedScreens.Contains(s.Id)).ToList();
        if (screens.Count == 0) screens = Connected().Take(1).ToList();
        if (S.ScreenMode == "follow" && screens.Count > 1) {
            Native.GetCursorPos(out var p);
            var here = IsOpen && Active != null ? screens.Find(s => s.Id == Active.Screen.Id) : screens.Find(s => s.Contains(p.X, p.Y));
            screens = new List<ScreenInfo> { here ?? (Active != null ? screens.Find(s => s.Id == Active.Screen.Id) : null) ?? screens[0] };
        }
        foreach (var i in Islands.Where(i => !screens.Any(s => s.Id == i.Screen.Id)).ToArray()) {
            if (S.ScreenMode == "follow" && Islands.Count == 1 && screens.Count == 1) { i.MoveTo(screens[0]); continue; }
            if (i == Active) { if (IsOpen) CloseNow(); Active = null; }
            Islands.Remove(i); i.Finish();
        }
        foreach (var s in screens) {
            var i = Islands.Find(x => x.Screen.Id == s.Id);
            if (i == null) { i = new Island(this, s); Islands.Add(i); i.Show(); } else i.MoveTo(s);
        }
        if (Active == null || !Islands.Contains(Active)) { Active = Islands.FirstOrDefault(i => i.Screen.Primary) ?? Islands.FirstOrDefault(); if (Panel != null) Active?.Adopt(Panel); }
        CheckForeground();
    }
    void Activate(Island i) { if (i == null || i == Active) return; Active = i; if (Panel != null) i.Adopt(Panel); }

    /// Tela cheia e janela maximizada, por monitor.
    public void CheckForeground() {
        var fg = Native.GetForegroundWindow();
        bool own = Islands.Any(i => i.Handle == fg);
        foreach (var i in Islands) {
            bool full = i.Fullscreen, max = i.Maximized;
            if (!own) {
                full = false; max = false;
                if (fg != IntPtr.Zero && fg != Native.GetShellWindow() && fg != Native.GetDesktopWindow()) {
                    var cls = Native.ClassName(fg); var r = Native.Bounds(fg); var s = i.Screen;
                    bool here = r.L < s.X + s.W && r.R > s.X && r.T < s.Y + s.H && r.B > s.Y;
                    bool shell = cls == "WorkerW" || cls == "Progman" || cls == "Shell_TrayWnd" || cls == "XamlExplorerHostIslandWindow" || cls == "Windows.UI.Core.CoreWindow";
                    if (here && !shell) { max = Native.IsZoomed(fg); full = !max && r.L <= s.X && r.T <= s.Y && r.R >= s.X + s.W && r.B >= s.Y + s.H; }
                    else if (!here) { full = i.Fullscreen; max = i.Maximized; }
                }
            }
            if (full != i.Fullscreen || max != i.Maximized) { i.Fullscreen = full; i.Maximized = max; i.Sync(); }
            i.Raise2();
        }
    }
    /// A cada 2 segundos: segue o cursor entre monitores e confere a tela cheia.
    public void Tick() {
        if (S.ScreenMode == "follow" && !IsOpen && System.Windows.Forms.Screen.AllScreens.Length > 1) {
            Native.GetCursorPos(out var p); if (Islands.Count == 1 && !Islands[0].Screen.Contains(p.X, p.Y)) SyncScreens();
        }
        CheckForeground();
    }

    // MARK: medidas
    public double Scale => Math.Max(0.85, Math.Min(1.25, S.ContentScale));
    double ScreenMax => (Host?.WidthDip ?? 1600) - 32;
    public double ClosedW => NotchW + S.ClosedExtraWidth;
    public double PageWidth(WidgetPage p) {
        double b = Math.Max(NotchW + 320, S.ExpandedWidth), unit = (b - 24 - S.Spacing * 11) / 12;
        return Math.Min(Math.Min(CanvasW - 40, ScreenMax), Math.Max(NotchW + 320, p.Cols * unit + (p.Cols - 1) * S.Spacing + 24));
    }
    public double ExpandedW => Central != null ? Math.Min(ScreenMax, Math.Max(NotchW + 320, Tabs.Width)) : PageWidth(App.Layout.Current);
    public double WidgetHeight(WidgetKind k) => k switch {
        WidgetKind.music => App.Music.HasTrack && S.MusicEnabled ? 98 : 56, WidgetKind.calendar => App.Calendar.Connected ? 132 : 56,
        WidgetKind.claude or WidgetKind.chatgpt or WidgetKind.whatsapp or WidgetKind.discord => 80, WidgetKind.shortcuts => 86, WidgetKind.prompter => 172, _ => 132
    };
    public double RowHeight(List<WidgetInstance> row) { double h = row.Count == 0 ? 132 : row.Max(w => WidgetHeight(w.Kind)); return (State == State.editing ? Math.Max(96, h) : h) * Scale; }
    public Size ExpandedSize {
        get {
            if (Central != null) return new Size(ExpandedW, NotchH + 6 + Tabs.Height + 12 + Pull);
            var rows = App.Layout.Rows(App.Layout.Current);
            double h = NotchH + 6 + (rows.Count == 0 ? 132 * Scale : rows.Sum(RowHeight) + (rows.Count - 1) * S.Spacing) + 12;
            if (State == State.editing) h += 50;
            if (App.Chat.Expanded) h = Math.Max(h, NotchH + 6 + 190 + 12);
            return new Size(ExpandedW, Math.Min(h + Pull, CanvasH - 40));
        }
    }
    public double OrbeSlot => S.OrbeInNotch && App.Usage.Visible.Count % 2 == 0 ? Sp.UsageRing : 0;
    public double SideWidth { get { var a = App.Activities.Primary; return App.Usage.SideWidth + (a != null && a.Edge ? Math.Max(OrbeSlot, 62) : OrbeSlot + (a != null ? Sp.CompactSide : 0)); } }
    public State BaseState => SideWidth > 0 && !S.DiscreetMode ? State.compact : State.collapsed;

    public Size BodySize(State s, bool thin = false) {
        double k = S.MotionIntensity, w = ClosedW;
        switch (s) {
            case State.collapsed: return thin ? new Size(120, 5) : new Size(w, NotchH);
            case State.compact: return thin ? new Size(120, 5) : new Size(w + SideWidth * 2, NotchH);
            case State.hovering: if (Peeking) return new Size(Math.Max(w + 170, 370), NotchH + 48); var b = BodySize(BaseState); return new Size(b.Width + 14 * k, b.Height + 5 * k);
            case State.dragging: return new Size(Math.Max(w + 220, 420), NotchH + 124);
            case State.temporary: return new Size(Math.Max(w + 190, 380), NotchH + 62);
            default: return ExpandedSize;
        }
    }
    public (double, double) Radii(State s) {
        double r = S.CornerRadius;
        return s switch { State.collapsed => (6, 10), State.compact => (6, 11), State.hovering => Peeking ? (10, 22) : (7, 13), State.temporary => (10, Math.Min(r, 20)), State.dragging => (12, r + 2), _ => (16, Math.Min(40, r + 12)) };
    }

    // MARK: transições
    void Set(State s) { if (s == State) return; State = s; Poll(); Changed2(); }
    void Changed2() { foreach (var i in Islands) i.Sync(); Raise(); }
    internal new void Raise() { foreach (var i in Islands) i.Sync(); Panel?.Sync(); base.Raise(); }
    void Base() { if (State == State.collapsed || State == State.compact) Set(BaseState); Raise(); }
    string heights = "";
    void HeightCheck() { var h = App.Music.HasTrack + "|" + App.Calendar.Connected; if (h != heights) { heights = h; Raise(); } }

    public void Open(bool pin = false, Island on = null) {
        if (Locked || Suspended) return;
        CancelTimers();
        if (on != null) Activate(on); else if (!IsOpen) ActivateUnderCursor();
        if (Host == null) return;
        EnsurePanel();
        if (pin) Pinned = true;
        if (State.Expanded()) { if (pin && State != State.editing) Set(State.pinned); return; }
        Temporary = null; Peeking = false;
        SoundFx.Play(SoundFx.Kind.open);
        Set(State.expanding);
        App.Hotkeys.Escape(true);
        phase = Ui.After(Motion.Scaled(0.07), () => { if (State == State.expanding) Set(Pinned ? State.pinned : State.expanded); });
    }
    void ActivateUnderCursor() { Native.GetCursorPos(out var p); Activate(Islands.Find(i => i.Screen.Contains(p.X, p.Y))); }
    public void Open(WidgetKind kind, bool pin = false) { Central = null; App.Layout.Select(kind); Open(pin); Raise(); }
    public void ShowCentral(CentralTab t) {
        CentralForward = (int)t >= (Central.HasValue ? (int)Central.Value : -1);
        Central = Central == t ? (CentralTab?)null : t;
        if (!IsOpen) Open(true); Raise();
    }
    public void Close(bool force = false) {
        if (!force && Pinned) return;
        CancelTimers();
        if (State == State.collapsed || State == State.compact) return;
        if (force) Pinned = false;
        App.Hotkeys.Escape(false);
        bool wasOpen = IsOpen; Temporary = null; Peeking = false; Pull = 0;
        if (!wasOpen) { Set(BaseState); return; }
        SoundFx.Play(SoundFx.Kind.close);
        Active?.GiveBackFocus();
        Set(State.collapsing);
        phase = Ui.After(Motion.Scaled(0.12), () => {
            if (State != State.collapsing) return;
            Set(BaseState);
            if (Central != null) Ui.After(0.5, () => { if (State.Closed()) { Central = null; Raise(); } });
        });
    }
    void CloseNow() { CancelTimers(); Pinned = false; Central = null; Temporary = null; Peeking = false; App.Hotkeys.Escape(false); State = BaseState; Poll(); }
    public void Toggle() { if (IsOpen && State != State.collapsing) Close(true); else Open(true); }
    public void TogglePin() {
        Pinned = !Pinned;
        if (State.Expanded() && State != State.editing) Set(Pinned ? State.pinned : State.expanded); else if (Pinned) Open(true);
        Raise();
    }
    public void SetEditing(bool on) {
        if (on) { Central = null; if (!State.Expanded()) Open(); Ui.After(State.Expanded() ? 0.001 : 0.2, () => { if (IsOpen) Set(State.editing); }); }
        else if (State == State.editing) Set(Pinned ? State.pinned : State.expanded);
    }
    public void SelectPage(int i) { Central = null; App.Layout.Select(i); Raise(); }

    public void DragPull(double t) {
        if (State != State.expanded && State != State.pinned) return;
        Pull = (1 - 1 / (Math.Max(0, t) * 0.55 / 84 + 1)) * 84; Raise();
    }
    public void EndPull() { bool go = Pull >= PullThreshold; if (Pull == 0) return; Pull = 0; Raise(); if (go) TogglePin(); }

    void CancelTimers() { open?.Cancel(); close?.Cancel(); phase?.Cancel(); temp?.Cancel(); open = close = phase = temp = null; }

    // MARK: avisos
    public void Present(Activity a) {
        if (S.PauseActivities || Locked) return;
        if (IsOpen || State == State.dragging) {
            Toast = a; Raise(); toast?.Cancel(); toast = Ui.After(a.Duration, () => { Toast = null; Raise(); }); return;
        }
        if (Islands.All(i => i.Hidden2)) return;
        CancelTimers(); ActivateUnderCursor(); Temporary = a; Peeking = false;
        if (State == State.temporary) Changed2(); else Set(State.temporary);
        HoldTemporary(a.Duration);
    }
    void HoldTemporary(double s) {
        temp?.Cancel();
        temp = Ui.After(s, () => { temp = null; if (State != State.temporary) return; Set(BaseState); Ui.After(0.4, () => { if (State != State.temporary) Temporary = null; }); });
    }
    public void DismissTemporary() { if (State != State.temporary) return; temp?.Cancel(); temp = null; Set(BaseState); }

    // MARK: mouse
    void Poll() {
        bool need = State != State.collapsed && State != State.compact;
        if (need && poll == null) poll = Ui.Every(1 / 30.0, Track, DispatcherPriority.Input);
        else if (!need && poll != null) { poll.Stop(); poll = null; }
    }
    static bool Down(int k) => (Native.GetAsyncKeyState(k) & 0x8000) != 0;
    bool wasDown;

    /// O cursor encostou na ilha fechada deste monitor.
    public void HoverClosed(Island i) {
        if (Locked || Suspended || (State != State.collapsed && State != State.compact)) return;
        if (i.Fullscreen && S.Fullscreen != FullscreenBehavior.normal) return;
        if (Down(1)) return;
        Activate(i);
        Peeking = S.HoverPreview && Peek.Has;
        Set(State.hovering);
        if (!S.OpenOnHover) return;
        open?.Cancel();
        open = Ui.After(Math.Max(0.02, Peeking ? Math.Max(S.OpenDelay, S.PreviewDwell) : S.OpenDelay), () => { if (State == State.hovering) Open(); });
    }

    void Track() {
        if (Active == null) return;
        var p = Active.Cursor(); bool down = Down(1) || Down(2), pressed = down && !wasDown; wasDown = down;
        bool In(double pad) { var s = BodySize(State); return Math.Abs(p.X) <= s.Width / 2 + pad && p.Y <= s.Height + pad && p.Y >= -2; }
        Active.Pointer(IsOpen && State != State.collapsing && In(70) ? p : (Point?)null);
        switch (State) {
            case State.hovering: if (!In(8)) { open?.Cancel(); open = null; Peeking = false; Set(BaseState); } break;
            case State.expanding: case State.expanded:
                if (In(Sp.CloseTolerance) || Active.PopupOpen) { close?.Cancel(); close = null; }
                else if (pressed) { if (MenuHold == 0) Close(); }
                else if (close == null && MenuHold == 0 && !Active.IsActive && !down)
                    close = Ui.After(Math.Max(0.05, S.CloseDelay), () => { close = null; if (MenuHold == 0 && (State == State.expanded || State == State.expanding)) { p = Active.Cursor(); if (!In(Sp.CloseTolerance)) Close(); } });
                break;
            case State.temporary: if (In(0)) { temp?.Cancel(); temp = null; } else if (temp == null) HoldTemporary(1.2); break;
        }
    }
    public void Tap(Island i) {
        if (!S.OpenOnClick || !(State.Closed() || State == State.temporary)) return;
        Activate(i);
        if (State != State.temporary && BaseState == State.compact) {
            var kind = App.Activities.Primary?.Kind ?? (App.Usage.SideWidth > 0 ? WidgetKind.usage : (WidgetKind?)null);
            if (kind.HasValue) { Open(kind.Value, S.PinOnClick); return; }
        }
        Open(S.PinOnClick);
    }
    DateTime wheelQuiet;
    public void Wheel(double dx, double dy, Point p) {
        if (!S.Gestures || DateTime.Now < wheelQuiet) return;
        void quiet() => wheelQuiet = DateTime.Now.AddSeconds(0.45);
        if (State.Closed()) { if (dy < 0) { quiet(); Open(); } return; }
        if (State != State.expanded && State != State.pinned) return;
        if (Math.Abs(dx) > Math.Abs(dy) && Central == null) { quiet(); App.Layout.Step(dx > 0 ? 1 : -1); }
        else if (p.Y < NotchH + 4 && dy > 0) { quiet(); Close(true); }
        else if (p.Y < NotchH + 4 && dy < 0) { quiet(); if (Central == null) App.Layout.Step(App.Layout.Index == App.Layout.Pages.Count - 1 ? -App.Layout.Index : 1); }
    }

    // MARK: arrastar arquivos
    Delay dragOut;
    public void DragOver(Island i) { dragOut?.Cancel(); if (State.Closed() || State == State.temporary) { CancelTimers(); Activate(i); Temporary = null; Peeking = false; Set(State.dragging); } }
    public void DragOut() { dragOut?.Cancel(); dragOut = Ui.After(0.2, () => { if (State == State.dragging) Set(BaseState); }); }
    public void Dropped(bool any) { dragOut?.Cancel(); if (any) Open(WidgetKind.fileTray); else if (State == State.dragging) Set(BaseState); }

    public void Shutdown() { if (winHook != IntPtr.Zero) Native.UnhookWinEvent(winHook); foreach (var i in Islands) i.Finish(); }
}

sealed class ScreenInfo {
    public string Id, Name; public bool Primary; public int X, Y, W, H;
    public bool Contains(int x, int y) => x >= X && x < X + W && y >= Y && y < Y + H;
}
