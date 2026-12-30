using System.Runtime.CompilerServices;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using SessionManager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

namespace WinOrbe;

/// O que está tocando no PC, vindo dos controles de mídia do Windows. Vale para Spotify, YouTube, Apple Music e outros.
sealed class MusicService : Observable {
    public bool Supported { get; private set; } public bool HasTrack { get; private set; } public bool Playing { get; private set; }
    public string Title { get; private set; } = ""; public string Artist { get; private set; } = ""; public string Player { get; private set; } = "";
    public BitmapSource Artwork { get; private set; } public BitmapSource GlowArt { get; private set; } public Color Tint { get; private set; } = C.Rgb(0x2C2C2E);
    /// A cor da capa, clara o bastante para aparecer no preto.
    public Color Glow { get; private set; } = Colors.White;
    public bool? Shuffle { get; private set; } public bool? Repeat { get; private set; } public double? Volume { get; private set; } public double Duration { get; private set; }
    double position; DateTime at = DateTime.UtcNow; double rate = 1; string source, artKey; object manager, session; bool reading, again;
    static readonly string[] Browsers = { "chrome", "edge", "firefox", "308046b0af4a39cb", "brave", "opera", "vivaldi" };
    public double Position { get { double p = position + (Playing ? (DateTime.UtcNow - at).TotalSeconds * rate : 0); return Math.Max(0, Duration > 0 ? Math.Min(Duration, p) : p); } }

    public void Start() {
        MusicIsland.Start();
        App.Settings.Changed += () => { if (App.Settings.MusicEnabled != Supported) Toggle(); };
        if (App.Settings.MusicEnabled) Toggle();
    }
    bool starting;
    void Toggle() {
        if (!App.Settings.MusicEnabled) { if (HasTrack) { HasTrack = Playing = false; Raise(); } return; }
        if (Supported || starting || Environment.OSVersion.Version.Major < 10) { if (Supported) Refresh(); return; } starting = true;
        Ui.Run(async () => { try { await Connect(); Supported = true; Raise(); Refresh(); } catch (Exception e) { Log.Write("controles de mídia: " + e.Message); } finally { starting = false; } });
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    async Task Connect() {
        var m = await SessionManager.RequestAsync(); manager = m; m.SessionsChanged += (a, b) => Ui.Post(Refresh); m.CurrentSessionChanged += (a, b) => Ui.Post(Refresh);
    }
    public void Refresh() { if (manager == null || !App.Settings.MusicEnabled) return; if (reading) { again = true; return; } reading = true; Ui.Run(async () => { try { await Read(); } catch (Exception e) { Log.Write("ler música: " + e.Message); } finally { reading = false; if (again) { again = false; Refresh(); } } }); }
    static bool IsBrowser(string id) => Browsers.Any(b => id.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0);
    static bool IsPlaying(Session s) => s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

    [MethodImpl(MethodImplOptions.NoInlining)]
    async Task Read() {
        var m = (SessionManager)manager; var all = m.GetSessions().ToList(); var cur = m.GetCurrentSession();
        // Primeiro quem está tocando, e um tocador de música antes do navegador.
        var s = all.OrderByDescending(x => (IsPlaying(x) ? 4 : 0) + (IsBrowser(x.SourceAppUserModelId) ? 0 : 2) + (cur != null && x.SourceAppUserModelId == cur.SourceAppUserModelId ? 1 : 0)).FirstOrDefault();
        if (s == null) { Drop(); if (HasTrack) { HasTrack = Playing = false; source = null; artKey = null; Raise(); } return; }
        if (!(session is Session old) || old.SourceAppUserModelId != s.SourceAppUserModelId) { Drop(); session = s; s.MediaPropertiesChanged += OnMedia; s.PlaybackInfoChanged += OnPlayback; s.TimelinePropertiesChanged += OnTimeline; }
        var p = await s.TryGetMediaPropertiesAsync(); var info = s.GetPlaybackInfo(); if (p == null || info == null) return;
        source = s.SourceAppUserModelId; Player = NameOf(source); LastPlayerName = Player; Title = p.Title ?? ""; Artist = string.IsNullOrEmpty(p.Artist) ? p.AlbumArtist ?? "" : p.Artist; Playing = IsPlaying(s); rate = info.PlaybackRate ?? 1; if (rate <= 0) rate = 1;
        Shuffle = info.Controls.IsShuffleEnabled ? info.IsShuffleActive ?? false : (bool?)null; Repeat = info.Controls.IsRepeatEnabled ? info.AutoRepeatMode.HasValue && info.AutoRepeatMode != Windows.Media.MediaPlaybackAutoRepeatMode.None : (bool?)null; Times(s); HasTrack = Title.Length > 0;
        var key = source + Title + Artist + p.AlbumTitle;
        if (key != artKey || Artwork == null) {
            BitmapSource art = null; try { if (p.Thumbnail != null) using (var t = await p.Thumbnail.OpenReadAsync()) using (var st = System.IO.WindowsRuntimeStreamExtensions.AsStreamForRead(t)) { var ms = new System.IO.MemoryStream(); await st.CopyToAsync(ms); ms.Position = 0; art = Decode(ms, 160); } } catch { }
            if (key != artKey || art != null) { artKey = key; Artwork = art; GlowArt = art == null ? null : Blur(art); Tint = art == null ? C.Rgb(0x2C2C2E) : Dark(Apps.Average(art, false)); Glow = art == null ? Colors.White : Bright(Apps.Average(art, false)); }
        }
        Raise(); ReadVolume();
    }
    static Color Bright(Color c) { double top = Math.Max(1, Math.Max((int)c.R, Math.Max((int)c.G, (int)c.B))), k = 255 / top; byte f(byte v) => (byte)Math.Min(255, v * k * 0.75 + 255 * 0.25); return Color.FromRgb(f(c.R), f(c.G), f(c.B)); }
    void OnMedia(Session s, object e) => Ui.Post(() => { Refresh(); Ui.After(0.7, Refresh); }); void OnPlayback(Session s, object e) => Ui.Post(Refresh); void OnTimeline(Session s, object e) => Ui.Post(() => { try { Times(s); Raise(); } catch { } });
    void Times(Session s) {
        var t = s.GetTimelineProperties(); if (t == null) return; Duration = (t.EndTime - t.StartTime).TotalSeconds; position = (t.Position - t.StartTime).TotalSeconds; at = t.LastUpdatedTime.Year > 2000 ? t.LastUpdatedTime.UtcDateTime : DateTime.UtcNow; if (at > DateTime.UtcNow) at = DateTime.UtcNow;
    }
    void Drop() { if (session is Session o) try { o.MediaPropertiesChanged -= OnMedia; o.PlaybackInfoChanged -= OnPlayback; o.TimelinePropertiesChanged -= OnTimeline; } catch { } session = null; }

    static BitmapSource Decode(System.IO.Stream s, int px) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelHeight = px; b.StreamSource = s; b.EndInit(); b.Freeze(); return b; }
    /// Capa bem pequena e borrada, que vira o brilho do cartão.
    static BitmapSource Blur(BitmapSource s) {
        const int n = 28; var f = new FormatConvertedBitmap(new TransformedBitmap(s, new ScaleTransform((double)n / s.PixelWidth, (double)n / s.PixelHeight)), PixelFormats.Bgr32, null, 0); int w = f.PixelWidth, h = f.PixelHeight; var a = new byte[w * h * 4]; f.CopyPixels(a, w * 4, 0);
        for (int pass = 0; pass < 3; pass++) { var o = new byte[a.Length]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) for (int c = 0; c < 3; c++) { int sum = 0, k = 0; for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) { int X = x + dx, Y = y + dy; if (X < 0 || Y < 0 || X >= w || Y >= h) continue; sum += a[(Y * w + X) * 4 + c]; k++; } o[(y * w + x) * 4 + c] = (byte)(sum / k); } a = o; }
        var r = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, a, w * 4); r.Freeze(); return r;
    }
    static Color Dark(Color c) { var d = System.Drawing.Color.FromArgb(c.R, c.G, c.B); double max = Math.Max(c.R, Math.Max(c.G, c.B)) / 255.0, min = Math.Min(c.R, Math.Min(c.G, c.B)) / 255.0, s = max > 0 ? Math.Min(1, (max - min) / max * 1.25) : 0, v = Math.Max(0.2, Math.Min(0.42, max * 0.55)); return Hsv(d.GetHue(), s, v); }
    static Color Hsv(double h, double s, double v) { double f(double n) { double k = (n + h / 60) % 6; return v - v * s * Math.Max(0, Math.Min(k, Math.Min(4 - k, 1))); } return Color.FromRgb((byte)(f(5) * 255), (byte)(f(3) * 255), (byte)(f(1) * 255)); }

    // Tocador
    static string Exe(string id) => id == null ? "" : id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? Path.GetFileNameWithoutExtension(id) : id.Contains("!") ? id.Substring(id.IndexOf('!') + 1) : id;
    static string NameOf(string id) {
        var a = Apps.ById(id); if (a != null) return a.Name; var e = Exe(id); if (id.IndexOf("spotify", StringComparison.OrdinalIgnoreCase) >= 0) return "Spotify"; if (id == "308046B0AF4A39CB") return "Firefox"; if (e.Equals("msedge", StringComparison.OrdinalIgnoreCase)) return "Edge";
        return e.Length == 0 ? "Música" : char.ToUpper(e[0]) + e.Substring(1);
    }
    public string LastPlayerName { get => App.Settings.Raw<string>("player", null); private set { if (LastPlayerName != value) { App.Settings.SetRaw("player", value); App.Settings.SetRaw("playerId", source); } } }
    InstalledApp LastApp => Apps.ById(source ?? App.Settings.Raw<string>("playerId", null)) ?? Apps.Find("Spotify", "Apple Music", "YouTube Music", "Deezer", "Reprodutor Multimídia", "Media Player");
    public ImageSource LastPlayerIcon => Apps.IconOf(LastApp);
    public void OpenPlayer() {
        if (source != null) { var w = Apps.WindowOf(Exe(source).ToLowerInvariant().Contains("spotify") ? "Spotify" : Exe(source)); if (w != IntPtr.Zero) { if (Native.IsIconic(w)) Native.ShowWindow(w, 9); Native.SetForegroundWindow(w); return; } }
        if (LastApp != null) Apps.Open(LastApp); else Shell.Open("https://open.spotify.com");
    }

    // Controles
    void Do(Func<Session, Task> f) { if (session is Session s) Ui.Run(async () => { try { await f(s); } catch (Exception e) { Log.Write("controle de mídia: " + e.Message); } Ui.After(0.35, Refresh); }); }
    public void PlayPause() { if (!HasTrack) return; position = Position; at = DateTime.UtcNow; Playing = !Playing; Raise(); Toggle2(); }
    [MethodImpl(MethodImplOptions.NoInlining)] void Toggle2() => Do(async s => await s.TryTogglePlayPauseAsync());
    [MethodImpl(MethodImplOptions.NoInlining)] public void Next() => Do(async s => await s.TrySkipNextAsync());
    [MethodImpl(MethodImplOptions.NoInlining)] public void Previous() => Do(async s => await s.TrySkipPreviousAsync());
    [MethodImpl(MethodImplOptions.NoInlining)] public void ToggleShuffle() { bool on = Shuffle != true; Do(async s => await s.TryChangeShuffleActiveAsync(on)); }
    [MethodImpl(MethodImplOptions.NoInlining)] public void ToggleRepeat() { bool on = Repeat != true; Do(async s => await s.TryChangeAutoRepeatModeAsync(on ? Windows.Media.MediaPlaybackAutoRepeatMode.List : Windows.Media.MediaPlaybackAutoRepeatMode.None)); }
    [MethodImpl(MethodImplOptions.NoInlining)] public void Seek(double sec) { position = sec; at = DateTime.UtcNow; Raise(); Do(async s => await s.TryChangePlaybackPositionAsync(TimeSpan.FromSeconds(sec).Ticks)); }
    public bool PauseForInterruption() { if (!Playing || source == null || IsBrowser(source)) return false; PlayPause(); return true; }
    public void PlayAgain() { if (HasTrack && !Playing) PlayPause(); }

    // Volume do próprio tocador
    bool Mine(int pid) { var p = Apps.PathOf(pid); if (p == null || source == null) return false; var n = Path.GetFileNameWithoutExtension(p); return n.Length > 2 && (source.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0 || Player.Replace(" ", "").IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0); }
    void ReadVolume() => Task.Run(() => { double? v = null; try { foreach (var s in CoreAudio.Sessions(0)) if (Mine(s.Pid)) v = Math.Max(v ?? 0, s.Muted ? 0 : s.Volume); } catch { } Ui.Post(() => { if (v != Volume) { Volume = v; Raise(); } }); });
    double wanted; bool sending;
    public void SetVolume(double v) { Volume = wanted = v; if (sending) return; sending = true; Task.Run(() => { double sent; do { sent = wanted; try { CoreAudio.ForSessions((p, s) => !s && Mine(p), sent, false); } catch { } } while (sent != wanted); sending = false; }); }
}
