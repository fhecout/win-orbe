using System.Runtime.InteropServices;
using System.Threading;

namespace WinOrbe;

/// Conversa com o som do Windows (Core Audio), sem instalar nada.
static class CoreAudio {
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyConfig { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection c); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice d); [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice d); }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection { [PreserveSig] int GetCount(out int n); [PreserveSig] int Item(int i, out IMMDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore s); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); [PreserveSig] int GetState(out int s); }
    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetAt(int i, out PKEY k); [PreserveSig] int GetValue(ref PKEY k, out PROPVARIANT v); }
    [StructLayout(LayoutKind.Sequential, Pack = 4)] internal struct PKEY { public Guid Id; public int Pid; }
    [StructLayout(LayoutKind.Sequential)] internal struct PROPVARIANT { public ushort Vt, A, B, C; public IntPtr P, Q; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT v);
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume {
        [PreserveSig] int A(IntPtr n); [PreserveSig] int B(IntPtr n); [PreserveSig] int GetChannelCount(out int n); [PreserveSig] int SetDb(float v, ref Guid g); [PreserveSig] int SetScalar(float v, ref Guid g); [PreserveSig] int GetDb(out float v); [PreserveSig] int GetScalar(out float v);
        [PreserveSig] int C(int c, float v, ref Guid g); [PreserveSig] int D(int c, float v, ref Guid g); [PreserveSig] int E(int c, out float v); [PreserveSig] int F(int c, out float v); [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid g); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
    }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2 { [PreserveSig] int A(IntPtr g, int f, out IntPtr o); [PreserveSig] int B(IntPtr g, int f, out IntPtr o); [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator e); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
    [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2 {
        [PreserveSig] int GetState(out int s); [PreserveSig] int GetDisplayName(out IntPtr n); [PreserveSig] int SetDisplayName(IntPtr n, IntPtr g); [PreserveSig] int GetIconPath(out IntPtr n); [PreserveSig] int SetIconPath(IntPtr n, IntPtr g); [PreserveSig] int GetGroupingParam(out Guid g); [PreserveSig] int SetGroupingParam(ref Guid g, IntPtr c);
        [PreserveSig] int Register(IntPtr n); [PreserveSig] int Unregister(IntPtr n); [PreserveSig] int GetSessionIdentifier(out IntPtr s); [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr s); [PreserveSig] int GetProcessId(out int pid); [PreserveSig] int IsSystemSounds();
    }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume { [PreserveSig] int SetMasterVolume(float v, ref Guid g); [PreserveSig] int GetMasterVolume(out float v); [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid g); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m); }
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig { [PreserveSig] int A(); [PreserveSig] int B(); [PreserveSig] int C(); [PreserveSig] int D(); [PreserveSig] int E(); [PreserveSig] int F(); [PreserveSig] int G(); [PreserveSig] int H(); [PreserveSig] int I(); [PreserveSig] int J(); [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role); }
    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient {
        [PreserveSig] int Initialize(int share, int flags, long dur, long period, IntPtr fmt, IntPtr g); [PreserveSig] int GetBufferSize(out uint n); [PreserveSig] int GetStreamLatency(out long l); [PreserveSig] int GetCurrentPadding(out uint n); [PreserveSig] int IsFormatSupported(int share, IntPtr f, out IntPtr c); [PreserveSig] int GetMixFormat(out IntPtr f);
        [PreserveSig] int GetDevicePeriod(out long a, out long b); [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset(); [PreserveSig] int SetEventHandle(IntPtr h); [PreserveSig] int GetService(ref Guid g, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }
    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient { [PreserveSig] int GetBuffer(out IntPtr d, out uint frames, out uint flags, out ulong a, out ulong b); [PreserveSig] int ReleaseBuffer(uint n); [PreserveSig] int GetNextPacketSize(out uint n); }

    public sealed class Device { public string Id, Name; public int Form; }
    public sealed class Session { public int Pid, State; public float Volume; public bool Muted, System; }
    public sealed class Side { public List<Device> Devices = new List<Device>(); public string Current; public double? Volume; public bool Muted; public Device Device => Devices.Find(d => d.Id == Current); }

    static IMMDeviceEnumerator Enum() => (IMMDeviceEnumerator)new MMDeviceEnumerator();
    static T Get<T>(IMMDevice d) where T : class { var g = typeof(T).GUID; return d != null && d.Activate(ref g, 23, IntPtr.Zero, out var o) == 0 ? o as T : null; }
    static IMMDevice Default(int flow) => Enum().GetDefaultAudioEndpoint(flow, flow == 0 ? 1 : 2, out var d) == 0 ? d : Enum().GetDefaultAudioEndpoint(flow, 0, out d) == 0 ? d : null;
    static PROPVARIANT Prop(IPropertyStore s, string g, int pid) { var k = new PKEY { Id = new Guid(g), Pid = pid }; return s.GetValue(ref k, out var v) == 0 ? v : default; }
    static Device Describe(IMMDevice d) {
        d.GetId(out var id); var r = new Device { Id = id, Name = "Aparelho de som" };
        if (d.OpenPropertyStore(0, out var s) == 0) {
            var v = Prop(s, "a45c254e-df1c-4efd-8020-67d146a850e0", 14); if (v.Vt == 31) r.Name = Marshal.PtrToStringUni(v.P); PropVariantClear(ref v);
            v = Prop(s, "1da5d803-d492-4edd-8c23-e0c0ffee7f0e", 0); if (v.Vt == 19) r.Form = (int)v.P; PropVariantClear(ref v);
        }
        return r;
    }
    public static Device DefaultDevice(int flow) { try { var d = Default(flow); return d == null ? null : Describe(d); } catch { return null; } }
    public static double? OutputVolume() { try { var v = Get<IAudioEndpointVolume>(Default(0)); return v != null && v.GetScalar(out var f) == 0 ? f : (double?)null; } catch { return null; } }
    public static Side ReadSide(int flow) {
        var s = new Side();
        if (Enum().EnumAudioEndpoints(flow, 1, out var c) == 0) { c.GetCount(out int n); for (int i = 0; i < n; i++) if (c.Item(i, out var d) == 0) s.Devices.Add(Describe(d)); }
        var cur = Default(flow); if (cur == null) return s; cur.GetId(out s.Current); var v = Get<IAudioEndpointVolume>(cur);
        if (v != null && v.GetScalar(out var f) == 0) { s.Volume = f; v.GetMute(out s.Muted); } return s;
    }
    public static void SetVolume(int flow, double v) { var g = Guid.Empty; Get<IAudioEndpointVolume>(Default(flow))?.SetScalar((float)Math.Max(0, Math.Min(1, v)), ref g); }
    public static void SetMuted(int flow, bool m) { var g = Guid.Empty; Get<IAudioEndpointVolume>(Default(flow))?.SetMute(m, ref g); }
    public static void Select(string id) { var p = (IPolicyConfig)new PolicyConfig(); for (int role = 0; role < 3; role++) p.SetDefaultEndpoint(id, role); }

    static IEnumerable<(IAudioSessionControl2, ISimpleAudioVolume)> Raw(int flow) {
        // Todos os aparelhos ligados, porque um programa pode tocar fora do padrão.
        if (Enum().EnumAudioEndpoints(flow, 1, out var c) != 0) yield break; c.GetCount(out int devs);
        for (int k = 0; k < devs; k++) {
            if (c.Item(k, out var d) != 0) continue; var m = Get<IAudioSessionManager2>(d); if (m == null || m.GetSessionEnumerator(out var e) != 0) continue; e.GetCount(out int n);
            for (int i = 0; i < n; i++) if (e.GetSession(i, out var o) == 0 && o is IAudioSessionControl2 s) yield return (s, o as ISimpleAudioVolume);
        }
    }
    public static List<Session> Sessions(int flow) {
        var list = new List<Session>();
        foreach (var (c, v) in Raw(flow)) { c.GetState(out int st); if (st == 2) continue; c.GetProcessId(out int pid); float vol = 1; bool mute = false; v?.GetMasterVolume(out vol); v?.GetMute(out mute); list.Add(new Session { Pid = pid, State = st, Volume = vol, Muted = mute, System = c.IsSystemSounds() == 0 }); }
        return list;
    }
    public static void ForSessions(Func<int, bool, bool> match, double? volume, bool? mute) {
        var g = Guid.Empty; foreach (var (c, v) in Raw(0)) { c.GetProcessId(out int pid); if (v == null || !match(pid, c.IsSystemSounds() == 0)) continue; if (volume.HasValue) v.SetMasterVolume((float)Math.Max(0, Math.Min(1, volume.Value)), ref g); if (mute.HasValue) v.SetMute(mute.Value, ref g); }
    }

    /// Muta os microfones que estes programas estão usando agora e diz quais eram.
    public static List<string> MuteMicsOf(HashSet<int> pids) {
        var r = new List<string>(); if (Enum().EnumAudioEndpoints(1, 1, out var c) != 0) return r; c.GetCount(out int devs);
        for (int k = 0; k < devs; k++) {
            if (c.Item(k, out var d) != 0) continue; var m = Get<IAudioSessionManager2>(d); if (m == null || m.GetSessionEnumerator(out var e) != 0) continue; e.GetCount(out int n); bool uses = false;
            for (int i = 0; i < n && !uses; i++) if (e.GetSession(i, out var o) == 0 && o is IAudioSessionControl2 s) { s.GetState(out int st); s.GetProcessId(out int pid); uses = st == 1 && pids.Contains(pid); }
            var v = uses ? Get<IAudioEndpointVolume>(d) : null; if (v == null || v.GetMute(out bool was) != 0 || was) continue; var g = Guid.Empty; if (v.SetMute(true, ref g) >= 0) { d.GetId(out var id); r.Add(id); }
        }
        return r;
    }
    public static void MuteMics(List<string> ids, bool m) { foreach (var id in ids) if (Enum().GetDevice(id, out var d) == 0) { var g = Guid.Empty; Get<IAudioEndpointVolume>(d)?.SetMute(m, ref g); } }

    /// Escuta o que sai pela caixa de som, só para sentir a batida. Nada é gravado.
    public static void Loopback(CancellationToken stop, Action<float[], int, double> hear) {
        var client = Get<IAudioClient>(Default(0)); if (client == null || client.GetMixFormat(out var f) != 0) return;
        try {
            int ch = Marshal.ReadInt16(f, 2), rate = Marshal.ReadInt32(f, 4), bits = Marshal.ReadInt16(f, 14); if (bits != 32 || client.Initialize(0, 0x20000, 2_000_000, 0, f, IntPtr.Zero) != 0) return;
            var g = typeof(IAudioCaptureClient).GUID; if (client.GetService(ref g, out var o) != 0) return; var cap = (IAudioCaptureClient)o; client.Start(); var buf = new float[0]; var mono = new float[0];
            try {
                while (!stop.IsCancellationRequested) {
                    Thread.Sleep(20);
                    while (cap.GetNextPacketSize(out uint n) == 0 && n > 0) {
                        if (cap.GetBuffer(out var data, out uint frames, out uint flags, out _, out _) != 0) break; int c = (int)frames; if (mono.Length < c) mono = new float[c];
                        if ((flags & 2) != 0) Array.Clear(mono, 0, c); else { if (buf.Length < c * ch) buf = new float[c * ch]; Marshal.Copy(data, buf, 0, c * ch); for (int i = 0; i < c; i++) mono[i] = buf[i * ch]; }
                        cap.ReleaseBuffer(frames); hear(mono, c, rate);
                    }
                }
            } finally { client.Stop(); }
        } finally { Marshal.FreeCoTaskMem(f); }
    }
}

/// Painel de som: aparelhos, volumes e cada aplicativo.
sealed class MixerService : Observable {
    public sealed class AppRow { public Owner Owner; public string Id => Owner.Id; public double Volume; public bool Muted, Playing; }
    public CoreAudio.Side Output = new CoreAudio.Side(), Input = new CoreAudio.Side(); public List<AppRow> List { get; private set; } = new List<AppRow>(); public List<Owner> Listening { get; private set; } = new List<Owner>();
    public bool Loaded { get; private set; } System.Windows.Threading.DispatcherTimer timer; bool busy; DateTime touched; int viewers; readonly Dictionary<string, Action> queue = new Dictionary<string, Action>(); bool working;
    public void Begin() { if (viewers++ > 0) return; Sample(); timer = Ui.Every(1, Sample); }
    public void End() { if (--viewers > 0) return; viewers = 0; timer?.Stop(); timer = null; }
    static readonly Owner SystemSounds = new Owner { Id = "sons-do-sistema", Name = "Sons do sistema", Symbol = "bell.fill", Color = C.Rgb(0x4C9DFF) };
    void Sample() {
        if (busy) return; busy = true;
        Task.Run(() => {
            try {
                var o = CoreAudio.ReadSide(0); var i = CoreAudio.ReadSide(1); var rows = new Dictionary<string, AppRow>(); int me = System.Diagnostics.Process.GetCurrentProcess().Id;
                foreach (var s in CoreAudio.Sessions(0)) { if (s.Pid == me) continue; var w = s.System || s.Pid == 0 ? SystemSounds : Owner.Of(s.Pid); if (!rows.TryGetValue(w.Id, out var r)) rows[w.Id] = r = new AppRow { Owner = w, Volume = s.Volume, Muted = s.Muted }; r.Playing |= s.State == 1; r.Volume = Math.Max(r.Volume, s.Volume); r.Muted &= s.Muted; }
                var mic = CoreAudio.Sessions(1).Where(s => s.State == 1 && s.Pid != 0).Select(s => Owner.Of(s.Pid)).Distinct().ToList();
                Ui.Post(() => { busy = false; Loaded = true; if ((DateTime.Now - touched).TotalSeconds < 0.7) return; Output = o; Input = i; Listening = mic; List = rows.Values.OrderByDescending(r => r.Playing).ThenBy(r => r.Owner == SystemSounds).ThenBy(r => r.Owner.Name).ToList(); Raise(); });
            } catch (Exception e) { Log.Error("som", e); Ui.Post(() => { busy = false; Loaded = true; Raise(); }); }
        });
    }
    /// Durante um arraste só o último valor de cada controle é enviado.
    void Send(string key, Action a) {
        touched = DateTime.Now; lock (queue) { queue[key] = a; if (working) return; working = true; }
        Task.Run(() => { while (true) { Action next; lock (queue) { if (queue.Count == 0) { working = false; return; } var k = queue.Keys.First(); next = queue[k]; queue.Remove(k); } try { next(); } catch (Exception e) { Log.Error("volume", e); } } });
    }
    public void SetVolume(double v, bool input) { var s = input ? Input : Output; s.Volume = v; bool un = s.Muted && v > 0; if (un) s.Muted = false; Send("v" + input, () => { CoreAudio.SetVolume(input ? 1 : 0, v); if (un) CoreAudio.SetMuted(input ? 1 : 0, false); }); Raise(); }
    public void SetMuted(bool m, bool input) { (input ? Input : Output).Muted = m; Send("m" + input, () => CoreAudio.SetMuted(input ? 1 : 0, m)); Raise(); }
    public void Select(CoreAudio.Device d) { Send("d" + d.Id, () => CoreAudio.Select(d.Id)); Ui.After(0.75, Sample); }
    static Func<int, bool, bool> Match(string id) => (pid, sys) => sys || pid == 0 ? id == SystemSounds.Id : Owner.Of(pid).Id == id;
    public void SetVolume(AppRow r, double v) { r.Volume = v; if (v > 0) r.Muted = false; Send("a" + r.Id, () => CoreAudio.ForSessions(Match(r.Id), v, v > 0 ? false : (bool?)null)); Raise(); }
    public void ToggleMute(AppRow r) { r.Muted = !r.Muted; bool m = r.Muted; Send("x" + r.Id, () => CoreAudio.ForSessions(Match(r.Id), null, m)); Raise(); }
    public bool Changed100 => List.Any(r => r.Muted || r.Volume < 0.995);
    public void Reset() { foreach (var r in List) { r.Volume = 1; r.Muted = false; } int me = System.Diagnostics.Process.GetCurrentProcess().Id; Send("reset", () => CoreAudio.ForSessions((p, s) => p != me, 1, false)); Raise(); }
}

/// Sente a batida da música para o Orbe dançar junto.
sealed class RhythmService : Observable {
    public event Action Beat; public double Bpm { get; private set; } public double Energy { get; private set; } = 0.5; public bool Hearing { get; private set; }
    CancellationTokenSource stop;
    public void SetActive(bool on) {
        if (on && App.Settings.DanceToMusic) { if (stop == null) Start(); } else if (stop != null) { stop.Cancel(); stop = null; Hearing = false; Raise(); }
    }
    void Start() {
        var s = stop = new CancellationTokenSource(); var a = new Analyzer(); double clock = 0, last = 0;
        new Thread(() => {
            try {
                CoreAudio.Loopback(s.Token, (x, n, rate) => {
                    bool hit = a.Process(x, n, rate); clock += n / rate; bool report = clock - last > 0.5; if (!hit && !report) return; if (report) last = clock; double e = a.Energy, b = a.Bpm; bool heard = a.Heard;
                    Ui.Post(() => { if (s.IsCancellationRequested) return; Hearing = heard; Energy = e; Bpm = b; if (hit) Beat?.Invoke(); });
                });
            } catch (Exception e) { Log.Error("ritmo", e); }
        }) { IsBackground = true, Name = "ritmo" }.Start();
    }
    sealed class Analyzer {
        public double Energy = 0.5, Bpm; public bool Heard; double low, lowAvg, level, lastLevel, flux, time, lastBeat = -1; readonly List<double> beats = new List<double>();
        public bool Process(float[] s, int n, double rate) {
            double alpha = Math.Min(1, 2 * Math.PI * 140 / rate), ls = 0, sum = 0; for (int i = 0; i < n; i++) { low += alpha * (s[i] - low); ls += low * low; sum += s[i] * s[i]; }
            double lr = Math.Sqrt(ls / n), rms = Math.Sqrt(sum / n), dt = n / rate; time += dt; if (rms > 0.0005) Heard = true; level += Math.Min(1, dt / 0.05) * (rms - level); double rise = Math.Max(0, level - lastLevel) / Math.Max(level, 0.002); lastLevel = level; flux += Math.Min(1, dt / 4) * (rise - flux);
            bool beat = false; if (lr > lowAvg * 1.45 + 0.004 && time - lastBeat > 0.27) { beat = true; lastBeat = time; beats.Add(time); } lowAvg += Math.Min(1, dt / 0.45) * (lr - lowAvg); beats.RemoveAll(b => time - b > 10);
            if (beats.Count >= 4 && time - beats[0] > 2) Bpm = (beats.Count - 1) / (time - beats[0]) * 60; else if (time - lastBeat > 6) Bpm = 0;
            double target = rms < 0.0005 ? Energy : 0.6 * Math.Min(1, Math.Max(0, (Bpm - 60) / 80)) + 0.4 * Math.Min(1, flux / 0.09); Energy += Math.Min(1, dt / 2.5) * (target - Energy); return beat;
        }
    }
}

/// O microfone na ilha fechada: verde aberto, vermelho mutado.
sealed class MicMark : View { public MicMark() => Watch(App.Audio); protected override void Refresh() { bool off = App.Audio.DiscordMuted == true; Children.Clear(); Children.Add(new Ico(off ? "mic.slash.fill" : "mic.fill", 11, off ? C.Red : C.Green).Right().Pad(0, 0, 2, 0)); } }

/// Discord em chamada, vídeo no navegador e fone conectado.
sealed class AudioWatch : Observable {
    public bool DiscordRunning { get; private set; } public bool DiscordMic { get; private set; } public string LastAction { get; private set; }
    static readonly string[] Browsers = { "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc", "zen" }; bool browser, busy; DateTime? quiet; string pausedFor, output; bool first = true; int beat, stamp;
    /// A cada 2 segundos, vindo do relógio lento.
    public void Tick() {
        if (busy || (App.Settings.EcoMode && ++beat % 2 == 0)) return; var s = App.Settings; busy = true;
        Task.Run(() => {
            bool run = false, mic = false, web = false; bool? muted = null, deaf = null; CoreAudio.Device dev = null;
            try {
                var ps = System.Diagnostics.Process.GetProcessesByName("Discord"); run = ps.Length > 0; var ids = new HashSet<int>(ps.Select(p => p.Id)); foreach (var p in ps) p.Dispose();
                if (run) (muted, deaf) = DiscordButtons.Read(); if (run) mic = CoreAudio.Sessions(1).Any(x => x.State == 1 && ids.Contains(x.Pid));
                if (s.PauseMusicOnVideo) web = CoreAudio.Sessions(0).Any(x => x.State == 1 && Browsers.Contains(Path.GetFileNameWithoutExtension(Apps.PathOf(x.Pid) ?? "").ToLowerInvariant()));
                if (s.HeadphoneAlerts) dev = CoreAudio.DefaultDevice(0);
            } catch { }
            Ui.Post(() => { busy = false; if (!sending && State(muted, deaf)) Raise(); Apply(run, mic, web); Headphones(dev); });
        });
    }
    void Headphones(CoreAudio.Device d) {
        if (d == null || d.Id == output) return; output = d.Id; if (first) { first = false; return; }
        if (d.Form == 3 || d.Form == 5) App.Activities.Post(new Activity { Symbol = "headphones", Title = d.Name, Subtitle = "Conectado. O som sai por aqui.", Duration = 5 });
    }
    void Apply(bool run, bool mic, bool web) {
        bool ch = run != DiscordRunning || mic != DiscordMic; DiscordRunning = run;
        if (mic != DiscordMic) {
            DiscordMic = mic;
            if (mic) { App.Activities.SetLive(new Live { Id = "discord", Priority = 15, Kind = WidgetKind.discord, Leading = () => { var i = Apps.IconOf(Apps.Find("Discord")); return (i != null ? U.Pic(i, 19) : (FrameworkElement)new Ico("headphones", 12, Colors.White)).Left().MidY(); }, Trailing = () => new MicMark() }); if (App.Settings.PauseMusicOnCalls) Pause("call"); }
            else { Restore(); App.Activities.RemoveLive("discord"); if (pausedFor == "call") Resume(); }
        }
        if (web) { quiet = null; if (!browser) { browser = true; if (App.Settings.PauseMusicOnVideo) Pause("video"); } }
        else if (browser) { quiet ??= DateTime.Now; if ((DateTime.Now - quiet.Value).TotalSeconds >= 5) { browser = false; quiet = null; if (pausedFor == "video") Resume(); } }
        if (ch) Raise();
    }
    void Pause(string why) { if (pausedFor == null && App.Music.PauseForInterruption()) pausedFor = why; }
    void Resume() { pausedFor = null; if (App.Settings.ResumeMusicAfter) App.Music.PlayAgain(); }

    /// O que se sabe do Discord agora. Nulo enquanto o Orbe ainda não encontrou os botões dele.
    public bool? DiscordMuted { get; private set; } public bool? DiscordDeaf { get; private set; } bool sending, pcMic, pcSound; List<string> micIds = new List<string>();
    /// Aperta o botão do Discord por trás, sem abrir a janela. Se não der e houver chamada, corta o som pelo Windows.
    public void Send(bool mute) {
        if (sending) return; sending = true; int me = ++stamp; LastAction = "Só um instante…"; Raise(); bool call = DiscordMic, undo = mute ? pcMic : pcSound;
        Task.Run(() => {
            string say; bool? m = null, d = null; bool pm = pcMic, ps = pcSound;
            try {
                if (!undo && DiscordButtons.Press(mute)) { System.Threading.Thread.Sleep(180); (m, d) = DiscordButtons.Read(); var now = mute ? m : d; say = mute ? now == null ? "Microfone alternado" : now.Value ? "Microfone mutado" : "Microfone ligado" : now == null ? "Áudio alternado" : now.Value ? "Áudio desligado" : "Áudio ligado"; }
                else if (undo || call) {
                    if (mute) { if (pm) CoreAudio.MuteMics(micIds, false); else micIds = CoreAudio.MuteMicsOf(DiscordIds()); pm = !pm && micIds.Count > 0; say = pm ? "Microfone do PC mutado" : undo ? "Microfone do PC ligado" : "Não consegui mutar"; }
                    else { ps = !ps; var ids = DiscordIds(); bool to = ps; CoreAudio.ForSessions((p, sys) => ids.Contains(p), null, to); say = ps ? "Som do Discord cortado" : "Som do Discord ligado"; }
                } else say = "Só durante uma chamada";
            } catch (Exception e) { Log.Error("mutar o Discord", e); say = "Não consegui mutar"; }
            Ui.Post(() => { sending = false; pcMic = pm; pcSound = ps; State(m, d); LastAction = say; Raise(); Ui.After(2.4, () => { if (stamp == me) { LastAction = null; Raise(); } }); });
        });
    }
    static HashSet<int> DiscordIds() { var ps = System.Diagnostics.Process.GetProcessesByName("Discord"); var ids = new HashSet<int>(ps.Select(p => p.Id)); foreach (var p in ps) p.Dispose(); return ids; }
    bool State(bool? m, bool? d) { m = pcMic ? true : m; d = pcSound ? true : d; bool ch = m != DiscordMuted || d != DiscordDeaf; DiscordMuted = m; DiscordDeaf = d; return ch; }
    /// Devolve o microfone e o som que o Orbe cortou pelo Windows.
    public void Restore() {
        bool a = pcMic, b = pcSound; pcMic = pcSound = false; if (!a && !b) return;
        try { if (a) CoreAudio.MuteMics(micIds, false); if (b) { var ids = DiscordIds(); CoreAudio.ForSessions((p, s) => ids.Contains(p), null, false); } } catch (Exception e) { Log.Error("devolver o som", e); }
    }
    public void OpenDiscord() => Apps.Open(Apps.Find("Discord"));
}
