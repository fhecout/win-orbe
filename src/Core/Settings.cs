using System.Runtime.CompilerServices;
using Microsoft.Win32;

namespace WinOrbe;

enum Theme { black, edge, glass, translucent }
enum FullscreenBehavior { hide, noHover, normal }
enum GaugeStyle { ring, bar, text }

/// Preferências. Só o que muda do padrão vai para o arquivo preferencias.json.
sealed class Settings : Observable {
    Dictionary<string, object> values = Store.Load<Dictionary<string, object>>("preferencias") ?? new Dictionary<string, object>();

    T Get<T>(T fallback, [CallerMemberName] string key = null) {
        if (!values.TryGetValue(key, out var v) || v == null) return fallback;
        try {
            if (v is T t) return t;
            if (typeof(T) == typeof(List<string>)) return (T)(object)((System.Collections.IEnumerable)v).Cast<object>().Select(x => x?.ToString()).ToList();
            if (typeof(T).IsEnum) return (T)Enum.Parse(typeof(T), v.ToString());
            return (T)Convert.ChangeType(v, typeof(T));
        } catch { return fallback; }
    }
    void Set<T>(T value, [CallerMemberName] string key = null) {
        values[key] = typeof(T).IsEnum ? value.ToString() : (object)value;
        Store.SaveSoon(() => values, "preferencias");
        Raise();
    }
    public void Touch() => Raise();
    public Dictionary<string, object> Export() => values;
    public void Import(Dictionary<string, object> v) { values = v; Store.Save(values, "preferencias"); Raise(); }
    public void ResetAll() { values = new Dictionary<string, object>(); Store.Save(values, "preferencias"); Raise(); }

    /// Valores pequenos que não são preferência (dia do copo de água etc.).
    public T Raw<T>(string key, T fallback) => Get(fallback, "_" + key);
    public void SetRaw<T>(string key, T value) { values["_" + key] = value; Store.SaveSoon(() => values, "preferencias"); }

    // Geral
    public bool ShowTrayIcon { get => Get(true); set => Set(value); }
    public string ScreenMode { get => Get("all"); set => Set(value); }
    public List<string> ExcludedScreens { get => Get(new List<string>()); set => Set(value); }
    public bool MirrorAlerts { get => Get(true); set => Set(value); }
    public FullscreenBehavior Fullscreen { get => Get(FullscreenBehavior.hide); set => Set(value); }
    public bool ThinWhenMaximized { get => Get(false); set => Set(value); }
    public bool DiscreetMode { get => Get(false); set => Set(value); }
    public bool PauseActivities { get => Get(false); set => Set(value); }
    public bool CheckForUpdates { get => Get(true); set => Set(value); }
    public bool AutoUpdate { get => Get(false); set => Set(value); }

    // Aparência
    public Theme Theme { get => Get(Theme.black); set => Set(value); }
    public string Accent { get => Get("blue"); set => Set(value); }
    public double Blur { get => Get(0.6); set => Set(value); }
    public double ClosedExtraWidth { get => Get(0.0); set => Set(value); }
    public double ExpandedWidth { get => Get(660.0); set => Set(value); }
    public double CornerRadius { get => Get(22.0); set => Set(value); }
    public double Spacing { get => Get(8.0); set => Set(value); }
    public double Shadow { get => Get(0.35); set => Set(value); }
    public double ContentScale { get => Get(1.0); set => Set(value); }
    public GaugeStyle Gauge { get => Get(GaugeStyle.ring); set => Set(value); }

    // Interações
    public bool OpenOnHover { get => Get(true); set => Set(value); }
    public bool OpenOnClick { get => Get(true); set => Set(value); }
    public double OpenDelay { get => Get(0.07); set => Set(value); }
    public double CloseDelay { get => Get(0.35); set => Set(value); }
    public double ActivationPadding { get => Get(4.0); set => Set(value); }
    public bool Gestures { get => Get(true); set => Set(value); }
    public bool PinOnClick { get => Get(false); set => Set(value); }
    public bool HoverPreview { get => Get(true); set => Set(value); }
    public double PreviewDwell { get => Get(0.38); set => Set(value); }
    public bool PointerGlow { get => Get(true); set => Set(value); }
    public bool Sounds { get => Get(true); set => Set(value); }
    public double SoundsVolume { get => Get(0.22); set => Set(value); }

    // Animações
    public double MotionSpeed { get => Get(1.0); set => Set(value); }
    public double MotionBounce { get => Get(0.22); set => Set(value); }
    public double MotionIntensity { get => Get(1.0); set => Set(value); }
    public bool ReduceMotion { get => Get(false); set => Set(value); }
    public bool SideAnimations { get => Get(true); set => Set(value); }
    public bool WidgetTransitions { get => Get(true); set => Set(value); }

    // Widgets
    public bool MusicInNotch { get => Get(true); set => Set(value); }
    public bool MusicEnabled { get => Get(true); set => Set(value); }
    public List<string> CalendarLinks { get => Get(new List<string>()); set => Set(value); }
    public bool CalendarEnabled { get => Get(true); set => Set(value); }
    public bool PrivacyMode { get => Get(false); set => Set(value); }
    public bool MeetingAlerts { get => Get(true); set => Set(value); }
    public bool ClipboardEnabled { get => Get(false); set => Set(value); }
    public bool ClipboardPaused { get => Get(false); set => Set(value); }
    public int ClipboardMax { get => Get(50); set => Set(value); }
    public int ClipboardExpiryDays { get => Get(7); set => Set(value); }
    public List<string> ClipboardExcluded { get => Get(new List<string> { "1password", "bitwarden", "lastpass", "keepass", "keepassxc", "dashlane", "protonpass" }); set => Set(value); }
    public bool AgentsEnabled { get => Get(true); set => Set(value); }
    public int AgentsPort { get => Get(47821); set => Set(value); }
    public List<string> UsageAccounts { get => Get(new List<string>()); set => Set(value); }
    public List<string> UsageAgents { get => Get(new List<string>()); set => Set(value); }
    public bool UsagePercent { get => Get(true); set => Set(value); }
    public bool PauseMusicOnCalls { get => Get(false); set => Set(value); }
    public bool PauseMusicOnVideo { get => Get(false); set => Set(value); }
    public bool ResumeMusicAfter { get => Get(true); set => Set(value); }
    public bool DockMagnification { get => Get(true); set => Set(value); }
    public bool BatteryAlerts { get => Get(true); set => Set(value); }
    public bool DownloadAlerts { get => Get(false); set => Set(value); }
    public bool WaterReminders { get => Get(false); set => Set(value); }
    public int WaterInterval { get => Get(60); set => Set(value); }
    public bool BreakReminders { get => Get(false); set => Set(value); }
    public int BreakInterval { get => Get(50); set => Set(value); }
    public string ChatMode { get => Get("ask"); set => Set(value); }
    public bool OrbeMoods { get => Get(true); set => Set(value); }
    public OrbeLook OrbeLook { get => Get(OrbeLook.original); set => Set(value); }
    public int OrbeColor { get => Get(0); set => Set(value); }
    public string OrbeModeRaw { get => Get("auto"); set => Set(value); }
    public bool OrbeInNotch { get => Get(true); set => Set(value); }
    public bool DanceToMusic { get => Get(false); set => Set(value); }
    public bool HeadphoneAlerts { get => Get(true); set => Set(value); }
    public List<string> WatchedRepos { get => Get(new List<string>()); set => Set(value); }
    public bool TimerSound { get => Get(true); set => Set(value); }
    public List<string> TrayIndicators { get => Get(new List<string>()); set => Set(value); }

    // Desempenho
    public bool EcoMode { get => Get(false); set => Set(value); }
    public double RefreshInterval { get => Get(2.0); set => Set(value); }
    public bool LowPowerOnBattery { get => Get(true); set => Set(value); }

    public Color AccentColor => C.AccentNamed(Accent);
    /// Branco não serve de fundo para texto branco.
    public Color AccentFill => Accent == "white" ? C.Rgb(0x636366) : AccentColor;
    public Theme EffectiveTheme => Theme;
    public bool Still => ReduceMotion || !SystemParameters.ClientAreaAnimation;

    // Iniciar com o Windows
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool LaunchAtLogin {
        get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k?.GetValue("WinOrbe") != null; }
    }
    public static bool SetLaunchAtLogin(bool on) {
        try {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) {
                if (on) k.SetValue("WinOrbe", "\"" + Paths.Exe + "\" --inicio"); else k.DeleteValue("WinOrbe", false);
            }
            return true;
        } catch (Exception e) { Log.Error("iniciar com o Windows", e); return false; }
    }
}
