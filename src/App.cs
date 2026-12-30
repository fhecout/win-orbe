using System.Threading;
using System.Windows.Interop;
using System.Windows.Markup;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace WinOrbe;

/// Ponto de partida: monta os serviços, a ilha e o ícone perto do relógio.
sealed class App : Application {
    public static readonly global::System.Globalization.CultureInfo Pt = global::System.Globalization.CultureInfo.GetCultureInfo("pt-BR");
    public static Settings Settings; public static LayoutStore Layout; public static Activities Activities; public static OrbeState Orbe; public static Manager Manager; public static MusicService Music; public static CalendarService Calendar; public static ChatService Chat; public static UsageService Usage; public static AgentService Agents; public static SystemService System; public static ProcessService Processes; public static NetworkService Network; public static MixerService Mixer; public static RhythmService Rhythm; public static AudioWatch Audio;
    public static FileService Files; public static ClipboardService Copied; public static ShortcutsService Shortcuts; public static CameraService Camera; public static HotkeyService Hotkeys; public static TimerService Timer; public static NotesService Notes; public static ScreenshotService Screenshot; public static WellbeingService Wellbeing; public static PullRequestService Pulls; public static UpdateService Updates; static DownloadService downloads;
    static Mutex single; static HwndSource hidden; static TrayIcon tray; const string Show = "WinOrbe.Mostrar"; static bool erased;

    [STAThread]
    static int Main(string[] args) {
        if (args.Length == 2 && args[0] == "--rede") { try { return NetMeter.Run(args[1]); } catch (Exception e) { Log.Error("medidor de rede", e); return 1; } }
        AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Write("erro geral: " + e.ExceptionObject); TaskScheduler.UnobservedTaskException += (s, e) => { Log.Error("tarefa", e.Exception); e.SetObserved(); };
        if (Installer.Wanted) return Installer.Run();
        single = new Mutex(true, "WinOrbe-" + Environment.UserName, out bool first); var text = args.FirstOrDefault(a => a.StartsWith("winorbe:", StringComparison.OrdinalIgnoreCase)) ?? "abrir";
        if (!first) { Tell(text); return 0; }
        // TLS 1.2 no Windows 7 e 8.1.
        try { global::System.Net.ServicePointManager.SecurityProtocol |= global::System.Net.SecurityProtocolType.Tls12; } catch { }
        global::System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = Pt; Native.SetCurrentProcessExplicitAppUserModelID("fhecout.WinOrbe"); var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app.DispatcherUnhandledException += (s, e) => { Log.Error("tela", e.Exception); e.Handled = true; }; app.Startup += (s, e) => Begin(args); return app.Run();
    }

    static void Begin(string[] args) {
        Styles(); Settings = new Settings(); Layout = new LayoutStore(); Activities = new Activities(); Orbe = new OrbeState(); Music = new MusicService(); Calendar = new CalendarService(); Chat = new ChatService(); Usage = new UsageService(); Agents = new AgentService(); System = new SystemService(); Processes = new ProcessService(); Network = new NetworkService(); Mixer = new MixerService(); Rhythm = new RhythmService(); Audio = new AudioWatch();
        Files = new FileService(); Copied = new ClipboardService(); Shortcuts = new ShortcutsService(); Camera = new CameraService(); Timer = new TimerService(); Notes = new NotesService(); Hotkeys = new HotkeyService(); Screenshot = new ScreenshotService(); Wellbeing = new WellbeingService(); Pulls = new PullRequestService(); Updates = new UpdateService(); downloads = new DownloadService(); Manager = new Manager();
        hidden = new HwndSource(new HwndSourceParameters("WinOrbe.Mensagens") { Width = 0, Height = 0, WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80 }); hidden.AddHook(Hook);
        Manager.Start(); tray = new TrayIcon(); Hotkeys.Start(hidden.Handle); Agents.Start(); Scheme();
        // O resto entra depois que a ilha já está na tela.
        Ui.After(0.4, () => { foreach (var a in new Action[] { Apps.Scan, Music.Start, Calendar.Start, Usage.Start, Wellbeing.Start, Pulls.Start, Updates.Start, downloads.Start, () => Installer.Register(false), () => Copied.Start(hidden.Handle) }) try { a(); } catch (Exception e) { Log.Error("início", e); } });
        Ui.Every(2, () => { Manager.Tick(); Orbe.Tick(); System.Tick(); Audio.Tick(); tray.Tick(); }); SystemEvents.PowerModeChanged += (s, e) => { if (e.Mode == PowerModes.Resume) Ui.Post(() => { Timer.Schedule(); Calendar.Reload(); }); };
        var link = args.FirstOrDefault(a => a.StartsWith("winorbe:", StringComparison.OrdinalIgnoreCase)); if (link != null) Command(link); if (!Settings.Raw("welcomed", false)) Ui.After(2.6, ShowWelcome); Ui.After(8, Trim);
    }

    [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Sequential)] struct COPYDATA { public IntPtr Id; public int Size; public IntPtr Data; }
    [global::System.Runtime.InteropServices.DllImport("user32.dll", CharSet = global::System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title); [global::System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, int msg, IntPtr w, ref COPYDATA d, int flags, int ms, out IntPtr r);
    static void Tell(string text) { var h = FindWindow(null, "WinOrbe.Mensagens"); if (h == IntPtr.Zero) return; var p = global::System.Runtime.InteropServices.Marshal.StringToHGlobalUni(text); var d = new COPYDATA { Id = new IntPtr(0x0B0E), Size = (text.Length + 1) * 2, Data = p }; SendMessageTimeout(h, Native.WM_COPYDATA, IntPtr.Zero, ref d, 2, 2000, out _); global::System.Runtime.InteropServices.Marshal.FreeHGlobal(p); }
    static IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) {
        if (msg == Native.WM_HOTKEY) { Hotkeys.Pressed((int)w); handled = true; } else if (msg == Native.WM_CLIPBOARDUPDATE) Copied.Updated();
        else if (msg == Native.WM_COPYDATA) { var d = global::System.Runtime.InteropServices.Marshal.PtrToStructure<COPYDATA>(l); if (d.Id == new IntPtr(0x0B0E) && d.Size > 2 && d.Size < 2000) { var t = global::System.Runtime.InteropServices.Marshal.PtrToStringUni(d.Data, d.Size / 2 - 1); Ui.Post(() => Command(t)); handled = true; return new IntPtr(1); } } return IntPtr.Zero;
    }
    /// Só aceita mudar o modo do Orbe ou abrir a ilha: um link de site não consegue fazer mais nada.
    static void Command(string t) {
        var m = global::System.Text.RegularExpressions.Regex.Match(t, "^winorbe://modo/(\\w+)/?$", global::System.Text.RegularExpressions.RegexOptions.IgnoreCase); if (m.Success) { var v = m.Groups[1].Value.ToLowerInvariant() switch { "naoperturbe" => "dnd", "trabalho" => "work", "pessoal" => "personal", "auto" => "auto", _ => null }; if (v != null) { Settings.OrbeModeRaw = v; Orbe.Raise(); } } else if (t == "abrir") Manager.Open(true);
    }
    static void Scheme() { if (Environment.GetEnvironmentVariable("WINORBE_DATA") != null) return; try { using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\winorbe")) { k.SetValue("", "URL:Win Orbe"); k.SetValue("URL Protocol", ""); using (var c = k.CreateSubKey(@"shell\open\command")) c.SetValue("", "\"" + Paths.Exe + "\" \"%1\""); } if (global::WinOrbe.Settings.LaunchAtLogin) global::WinOrbe.Settings.SetLaunchAtLogin(true); } catch (Exception e) { Log.Error("winorbe://", e); } }

    static SettingsWindow settings; public static void ShowSettings() => ShowSettings(null);
    public static void ShowSettings(string section) { Manager.Close(true); if (settings == null) { settings = new SettingsWindow(); settings.Closed += (s, e) => { settings = null; Ui.After(1, Trim); }; } if (section != null) settings.Go(section); settings.Show(); if (settings.WindowState == WindowState.Minimized) settings.WindowState = WindowState.Normal; settings.Activate(); }
    static WelcomeWindow welcome; public static void ShowWelcome() { Settings.SetRaw("welcomed", true); if (welcome == null) { welcome = new WelcomeWindow(); welcome.Closed += (s, e) => welcome = null; } welcome.Show(); welcome.Activate(); }
    /// Devolve ao Windows a memória que só foi usada para abrir.
    public static void Trim() { if (Manager.IsOpen) return; try { GC.Collect(2, GCCollectionMode.Optimized); Native.EmptyWorkingSet(Native.GetCurrentProcess()); } catch { } }
    public static void Quit() { try { Camera.Stop(); Audio.Restore(); Network.Shutdown(); Agents.Stop(); Rhythm.SetActive(false); if (!erased) Store.Flush(); tray.Dispose(); Hotkeys.Pause(true); Manager.Shutdown(); hidden.Dispose(); } catch (Exception e) { Log.Error("encerrar", e); } Current.Shutdown(); }
    /// Apaga só o que o Win Orbe criou e reabre do zero.
    public static void EraseAllData() {
        Store.Discard(); erased = true; global::WinOrbe.Settings.SetLaunchAtLogin(false); foreach (var f in new[] { "preferencias", "paineis", "notas", "compromissos", "bandeja", "copiados", "atalhos", "teclas", "whatsapp" }) try { File.Delete(Paths.In(f + ".json")); } catch { } foreach (var d in new[] { "copiados", "conversa", "vazio" }) try { if (Directory.Exists(Paths.In(d))) Directory.Delete(Paths.In(d), true); } catch { } try { File.Delete(Paths.In("erros.log")); } catch { } try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\winorbe", false); } catch { }
        Restart();
    }
    public static void Restart() { if (!erased) Store.Flush(); single.ReleaseMutex(); single.Dispose(); Shell.Open(Paths.Exe); Quit(); }

    /// Aparência das peças prontas do Windows: barra de rolagem, menus e dicas.
    static void Styles() {
        const string ns = "<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>"; var d = (ResourceDictionary)XamlReader.Parse(ns + @"
<Style x:Key='Thumb' TargetType='Thumb'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Thumb'><Border CornerRadius='3' Background='#55FFFFFF'/></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='None' TargetType='RepeatButton'><Setter Property='Focusable' Value='False'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='ScrollBar'><Setter Property='Width' Value='6'/><Setter Property='MinWidth' Value='6'/><Setter Property='Background' Value='Transparent'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Grid Background='Transparent'><Track x:Name='PART_Track' IsDirectionReversed='True'><Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Style='{StaticResource None}'/></Track.DecreaseRepeatButton><Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Style='{StaticResource None}'/></Track.IncreaseRepeatButton><Track.Thumb><Thumb Style='{StaticResource Thumb}'/></Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='ToolTip'><Setter Property='Foreground' Value='White'/><Setter Property='FontSize' Value='11.5'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToolTip'><Border Background='#F02C2C2E' BorderBrush='#30FFFFFF' BorderThickness='1' CornerRadius='6' Padding='8,4'><ContentPresenter MaxWidth='320'><ContentPresenter.Resources><Style TargetType='TextBlock'><Setter Property='TextWrapping' Value='Wrap'/></Style></ContentPresenter.Resources></ContentPresenter></Border></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='ContextMenu'><Setter Property='Foreground' Value='White'/><Setter Property='FontSize' Value='12.5'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ContextMenu'><Border Background='#FA28282A' BorderBrush='#38FFFFFF' BorderThickness='1' CornerRadius='9' Padding='4'><ScrollViewer VerticalScrollBarVisibility='Auto' MaxHeight='520'><ItemsPresenter KeyboardNavigation.DirectionalNavigation='Cycle'/></ScrollViewer></Border></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='MenuItem'><Setter Property='Foreground' Value='White'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='MenuItem'><Border x:Name='B' CornerRadius='5' Background='Transparent' Padding='6,5,12,5'><Grid><Grid.ColumnDefinitions><ColumnDefinition Width='20'/><ColumnDefinition/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions><ContentPresenter ContentSource='Icon' HorizontalAlignment='Left' VerticalAlignment='Center'/><TextBlock x:Name='C' Text='✓' Visibility='Hidden' VerticalAlignment='Center'/><ContentPresenter Grid.Column='1' ContentSource='Header' VerticalAlignment='Center'/><TextBlock x:Name='A' Grid.Column='2' Text='›' Margin='14,0,-4,0' Visibility='Collapsed'/>
<Popup x:Name='PART_Popup' Placement='Right' AllowsTransparency='True' IsOpen='{Binding IsSubmenuOpen, RelativeSource={RelativeSource TemplatedParent}}' Focusable='False'><Border Background='#FA28282A' BorderBrush='#38FFFFFF' BorderThickness='1' CornerRadius='9' Padding='4'><ItemsPresenter/></Border></Popup></Grid></Border>
<ControlTemplate.Triggers><Trigger Property='HasItems' Value='True'><Setter TargetName='A' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsChecked' Value='True'><Setter TargetName='C' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='B' Property='Background' Value='#2EFFFFFF'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='B' Property='Opacity' Value='0.4'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='{x:Static MenuItem.SeparatorStyleKey}' TargetType='Separator'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Separator'><Border Height='1' Margin='8,4' Background='#24FFFFFF'/></ControlTemplate></Setter.Value></Setter></Style>
</ResourceDictionary>"); Current.Resources.MergedDictionaries.Add(d);
        ToolTipService.InitialShowDelayProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(700));
    }
}

/// Ícone perto do relógio.
sealed class TrayIcon : IDisposable {
    readonly Forms.NotifyIcon icon; public TrayIcon() {
        icon = new Forms.NotifyIcon { Text = "Win Orbe", Visible = App.Settings.ShowTrayIcon }; using (var s = typeof(App).Assembly.GetManifestResourceStream("orbe.ico")) icon.Icon = new global::System.Drawing.Icon(s, Forms.SystemInformation.SmallIconSize); App.Settings.Changed += () => icon.Visible = App.Settings.ShowTrayIcon;
        icon.MouseUp += (s, e) => { if (e.Button == Forms.MouseButtons.Left) App.Manager.Toggle(); else if (e.Button == Forms.MouseButtons.Right) { var m = Menu(); var i = App.Manager.Active; if (i == null) return; i.TakeFocus(); m.PlacementTarget = i; m.Placement = global::System.Windows.Controls.Primitives.PlacementMode.MousePoint; m.IsOpen = true; } };
    }
    static ContextMenu Menu() {
        var m = App.Manager; var s = App.Settings; return U.Menu(U.Item(m.IsOpen ? "Recolher a ilha" : "Abrir a ilha", m.Toggle), U.Item("Fixar painel", m.TogglePin, m.Pinned), U.Item("Tirar print da tela", App.Screenshot.Start), "-", U.Sub("Widgets", App.Layout.Pages.SelectMany(p => p.Widgets).Select(w => w.Kind).Distinct().Select(k => U.Item(k.Title(), () => m.Open(k, true), false, true, k.Symbol()))),
            U.Item("Som", () => Central(CentralTab.sound)), U.Item("Desempenho", () => Central(CentralTab.performance)), U.Item("Rede", () => Central(CentralTab.network)), U.Item("Personalizar widgets…", () => App.ShowSettings("layout")), "-", U.Item("Modo discreto", () => s.DiscreetMode = !s.DiscreetMode, s.DiscreetMode), U.Item("Pausar atividades", () => s.PauseActivities = !s.PauseActivities, s.PauseActivities), "-",
            U.Item("Configurações…", () => App.ShowSettings()), U.Item("Conhecer o Orbe", App.ShowWelcome), U.Item("Versão " + UpdateService.Current, () => { }, false, false), App.Updates.State == UpdateService.Kind.available ? U.Item($"Atualizar para a {App.Updates.Latest}", App.Updates.Install) : null, "-", U.Item("Encerrar Win Orbe", App.Quit));
    }
    static void Central(CentralTab t) { var m = App.Manager; if (m.IsOpen && m.Central == t) return; m.ShowCentral(t); }
    public void Tick() {
        if (!icon.Visible) return; var l = App.Settings.TrayIndicators; var p = new List<string> { "Win Orbe" }; if (l.Contains("timer") && App.Timer.Active) p.Add("Tempo: " + App.Timer.Display); if (l.Contains("battery") && App.System.Battery.Has) p.Add("Bateria: " + Math.Round(App.System.Battery.Level * 100) + "%"); if (l.Contains("music") && App.Music.HasTrack) p.Add(App.Music.Title); var t = string.Join("\n", p); if (t.Length > 63) t = t.Substring(0, 62) + "…"; if (icon.Text != t) icon.Text = t;
    }
    public void Dispose() { icon.Visible = false; icon.Dispose(); }
}
