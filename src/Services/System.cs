using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;

namespace WinOrbe;

sealed class BatteryInfo { public bool Has, Plugged, Charging, Saver; public double Level; public int? Minutes; }

/// Processador, memória, disco, rede e bateria. Só mede enquanto alguém está olhando; a bateria é lida a cada 2 segundos.
sealed class SystemService : Observable {
    public BatteryInfo Battery { get; private set; } = new BatteryInfo(); public double Cpu, Memory, MemUsedGB, MemTotalGB, SwapGB, DiskFreeGB, DiskTotalGB, NetDown, NetUp; public string AudioDevice; public double? Volume; public List<double> CpuHistory = new List<double>();
    int viewers; System.Windows.Threading.DispatcherTimer timer; long idle0, busy0; (long, long, DateTime)? net; bool first = true, busy;
    public double Interval { get { var s = App.Settings; double i = Math.Max(1, s.RefreshInterval); return s.EcoMode || (s.LowPowerOnBattery && Battery.Has && !Battery.Plugged) ? Math.Max(i, 4) : i; } }
    public void Begin() { if (viewers++ > 0) return; idle0 = 0; Sample(); Ui.After(0.5, () => { if (viewers > 0) Sample(); }); timer = Ui.Every(Interval, Sample); }
    public void End() { if (--viewers > 0) return; viewers = 0; timer?.Stop(); timer = null; net = null; }

    void Sample() {
        if (busy) return; busy = true;
        Task.Run(() => {
            double? cpu = null; if (Native.GetSystemTimes(out long idle, out long kernel, out long user)) { long b = kernel + user; if (idle0 != 0 && b > busy0) cpu = Math.Max(0, Math.Min(1, 1 - (idle - idle0) / (double)(b - busy0))); idle0 = idle; busy0 = b; }
            var m = new Native.MEMORY { Size = (uint)Marshal.SizeOf(typeof(Native.MEMORY)) }; Native.GlobalMemoryStatusEx(ref m); double free = 0, total = 0; string dev = null; double? vol = null; long d = 0, u = 0;
            try { var disk = new System.IO.DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)); free = disk.AvailableFreeSpace / 1e9; total = disk.TotalSize / 1e9; } catch { }
            try { (d, u) = Net.Totals(); } catch { } try { dev = CoreAudio.DefaultDevice(0)?.Name; vol = CoreAudio.OutputVolume(); } catch { } var now = DateTime.UtcNow;
            Ui.Post(() => {
                busy = false; if (cpu.HasValue) { Cpu = cpu.Value; CpuHistory.Add(Cpu); if (CpuHistory.Count > 30) CpuHistory.RemoveAt(0); }
                MemTotalGB = m.Total / 1073741824.0; MemUsedGB = (m.Total - m.Avail) / 1073741824.0; Memory = m.Total > 0 ? (m.Total - m.Avail) / (double)m.Total : 0; SwapGB = Math.Max(0, (double)(m.TotalPage - m.AvailPage) - (m.Total - m.Avail)) / 1073741824.0; DiskFreeGB = free; DiskTotalGB = total; AudioDevice = dev; Volume = vol;
                if (net is (long, long, DateTime) o) { double t = (now - o.Item3).TotalSeconds; if (t > 0 && d >= o.Item1 && u >= o.Item2) { NetDown = (d - o.Item1) / t; NetUp = (u - o.Item2) / t; } } net = (d, u, now); Raise();
            });
        });
    }
    /// Relógio lento: bateria e seus avisos.
    public void Tick() {
        if (!Native.GetSystemPowerStatus(out var p)) return; var o = Battery; var b = new BatteryInfo { Has = p.Flag != 255 && (p.Flag & 128) == 0 && p.Percent <= 100, Plugged = p.Ac == 1, Charging = (p.Flag & 8) != 0 && p.Flag != 255, Saver = p.Saver == 1, Level = p.Percent <= 100 ? p.Percent / 100.0 : 1, Minutes = p.Life > 0 ? p.Life / 60 : (int?)null };
        bool same = b.Has == o.Has && b.Plugged == o.Plugged && b.Charging == o.Charging && b.Saver == o.Saver && b.Level == o.Level && b.Minutes == o.Minutes; Battery = b; bool f = first; first = false; if (!same) Raise(); if (f || !b.Has || !App.Settings.BatteryAlerts) return; int pc = (int)Math.Round(b.Level * 100);
        if (b.Plugged && !o.Plugged) App.Activities.Post(new Activity { Symbol = "bolt.fill", Tint = C.Green, Title = "Carregando", Subtitle = $"Bateria em {pc}%", Duration = 3 });
        else if (!b.Plugged && o.Plugged) App.Activities.Post(new Activity { Symbol = "battery.75percent", Title = "Na bateria", Subtitle = $"{pc}% restantes", Duration = 3 });
        else if (!b.Plugged && b.Level <= 0.2 && o.Level > 0.2) App.Activities.Post(new Activity { Symbol = "battery.25percent", Tint = C.Red, Title = "Bateria fraca", Subtitle = $"{pc}% restantes", Duration = 5 });
    }
    public string BatterySymbol => Battery.Plugged ? "battery.100percent.bolt" : Battery.Level < 0.13 ? "battery.0percent" : Battery.Level < 0.38 ? "battery.25percent" : Battery.Level < 0.63 ? "battery.50percent" : Battery.Level < 0.88 ? "battery.75percent" : "battery.100percent";
    public Color BatteryTint => Battery.Charging ? C.Green : Battery.Level <= 0.2 ? C.Red : Battery.Saver ? C.Yellow : Colors.White;
    public string BatteryTime => Battery.Has && Battery.Minutes is int m && !Battery.Plugged ? (m >= 60 ? $"{m / 60} h {m % 60} min" : m + " min") + " restantes" : null;
    public static string Rate(double b) => b >= 1e6 ? (b / 1e6).ToString("0.0", App.Pt) + " MB/s" : (b / 1e3).ToString("0", App.Pt) + " KB/s";
}

static class Net {
    /// Bytes recebidos e enviados por todas as placas de rede reais.
    public static (long, long) Totals() {
        long d = 0, u = 0;
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) {
            if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback || n.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
            if (n.GetIPProperties().GatewayAddresses.Count == 0) continue; var s = n.GetIPStatistics(); d += s.BytesReceived; u += s.BytesSent;
        }
        return (d, u);
    }
}

/// O que cada programa usa de processador e memória, juntando os processos de cada aplicativo.
sealed class ProcessService : Observable {
    public sealed class Item { public int Pid; public string Name; public double Cpu, Memory; }
    public sealed class Group { public Owner Owner; public double Cpu, Memory; public List<Item> Items = new List<Item>(); }
    public List<Group> Groups { get; private set; } = new List<Group>(); public bool HasCpu { get; private set; }
    Dictionary<int, (long cpu, long born)> last = new Dictionary<int, (long, long)>(); readonly Dictionary<int, (long born, Owner owner)> owners = new Dictionary<int, (long, Owner)>(); DateTime lastAt; int viewers; bool busy; System.Windows.Threading.DispatcherTimer timer;
    public void Begin() { if (viewers++ > 0) return; HasCpu = false; last.Clear(); Sample(); Ui.After(0.8, () => { if (viewers > 0) Sample(); }); timer = Ui.Every(App.Settings.EcoMode ? 5 : Math.Max(2, App.Settings.RefreshInterval), Sample); }
    public void End() { if (--viewers > 0) return; viewers = 0; timer?.Stop(); timer = null; }
    void Sample() {
        if (busy) return; busy = true;
        Task.Run(() => { try { var (g, has) = Read(); Ui.Post(() => { busy = false; Groups = g; HasCpu |= has; Raise(); }); } catch (Exception e) { Log.Error("processos", e); Ui.Post(() => busy = false); } });
    }
    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int cls, IntPtr buf, int size, out int need);
    /// Uma chamada só traz todos os processos, sem precisar de permissão.
    (List<Group>, bool) Read() {
        int size = 512 * 1024; IntPtr buf = Marshal.AllocHGlobal(size);
        try {
            int st; while ((st = NtQuerySystemInformation(5, buf, size, out int need)) == unchecked((int)0xC0000004)) { Marshal.FreeHGlobal(buf); buf = IntPtr.Zero; size = Math.Max(size * 2, need + 65536); buf = Marshal.AllocHGlobal(size); }
            if (st != 0) throw new Exception("NtQuerySystemInformation " + st.ToString("X")); bool x64 = IntPtr.Size == 8; var now = DateTime.UtcNow; double dt = (now - lastAt).TotalSeconds; bool has = last.Count > 0 && dt > 0.2; double cores = Environment.ProcessorCount;
            var next = new Dictionary<int, (long, long)>(); var groups = new Dictionary<string, Group>(); long off = 0;
            while (true) {
                var p = new IntPtr(buf.ToInt64() + off); int step = Marshal.ReadInt32(p), pid = (int)Marshal.ReadIntPtr(p, x64 ? 80 : 68); long born = Marshal.ReadInt64(p, 32), cpu = Marshal.ReadInt64(p, 40) + Marshal.ReadInt64(p, 48), mem = Marshal.ReadInt64(p, 8);
                if (mem <= 0) mem = Marshal.ReadIntPtr(p, x64 ? 144 : 104).ToInt64(); int len = Marshal.ReadInt16(p, 56); var np = Marshal.ReadIntPtr(p, x64 ? 64 : 60);
                if (pid != 0) {
                    var name = np == IntPtr.Zero ? "System" : Marshal.PtrToStringUni(np, len / 2); next[pid] = (cpu, born); double use = has && last.TryGetValue(pid, out var o) && o.born == born ? Math.Max(0, cpu - o.cpu) / 1e7 / dt / cores : 0;
                    if (!owners.TryGetValue(pid, out var w) || w.born != born) owners[pid] = w = (born, Owner.Of(pid, name)); if (!groups.TryGetValue(w.owner.Id, out var g)) groups[w.owner.Id] = g = new Group { Owner = w.owner };
                    g.Cpu += use; g.Memory += mem; g.Items.Add(new Item { Pid = pid, Name = name, Cpu = use, Memory = mem });
                }
                if (step == 0) break; off += step;
            }
            foreach (var gone in owners.Keys.Where(k => !next.ContainsKey(k)).ToArray()) owners.Remove(gone); last = next; lastAt = now; return (groups.Values.ToList(), has);
        } finally { if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf); }
    }
    public static string Size(double b) => b >= 1e9 ? (b / 1e9).ToString("0.0", App.Pt) + " GB" : (b / 1e6).ToString("0", App.Pt) + " MB";
}

enum TestState { idle, running, done, failed }

/// Uso da internet: total, por aplicativo, ping e velocidade.
sealed class NetworkService : Observable {
    public sealed class Group { public Owner Owner; public double Down, Up, Total; public int Connections; }
    public double Down, Up; public List<Group> Groups { get; private set; } = new List<Group>(); public bool Measuring { get; private set; } public bool PerApp { get; private set; }
    public TestState Ping, Speed; public double PingAvg, PingJitter, PingLoss, SpeedDown, SpeedUp; public double?[] PingTimes = new double?[0]; public string PingError, SpeedError; public const double SpeedSeconds = 20;
    int viewers; System.Windows.Threading.DispatcherTimer timer; (long, long, DateTime)? last; NetHelper helper; Dictionary<int, (long, long)> bytes = new Dictionary<int, (long, long)>(); bool busy;
    public void Begin() { if (viewers++ > 0) return; Groups = new List<Group>(); last = null; Measuring = false; lock (this) bytes.Clear(); Sample(); timer = Ui.Every(2, Sample); Ui.After(0.7, () => { if (viewers > 0) Sample(); }); }
    public void End() { if (--viewers > 0) return; viewers = 0; timer?.Stop(); timer = null; }
    void Sample() {
        if (busy) return; busy = true; bool app = PerApp;
        Task.Run(() => {
            (long, long) t = (0, 0); try { t = Net.Totals(); } catch { } var now = DateTime.UtcNow; var sum = new Dictionary<string, Group>();
            Group of(int pid) { var o = Owner.Of(pid); if (!sum.TryGetValue(o.Id, out var g)) sum[o.Id] = g = new Group { Owner = o }; return g; }
            try { foreach (var kv in TcpTable.Counts()) of(kv.Key).Connections += kv.Value; } catch (Exception e) { Log.Error("conexões", e); }
            Dictionary<int, (long, long)> take; lock (this) { take = bytes; bytes = new Dictionary<int, (long, long)>(); }
            Ui.Post(() => {
                busy = false; double dt = last is (long, long, DateTime) l ? (now - l.Item3).TotalSeconds : 0; if (dt > 0.05) { Down = Math.Max(0, t.Item1 - last.Value.Item1) / dt; Up = Math.Max(0, t.Item2 - last.Value.Item2) / dt; }
                foreach (var b in take) { var g = of(b.Key); g.Total += b.Value.Item1 + b.Value.Item2; if (dt > 0.05) { g.Down += b.Value.Item1 / dt; g.Up += b.Value.Item2 / dt; } }
                foreach (var o in Groups) { if (sum.TryGetValue(o.Owner.Id, out var g)) g.Total += o.Total; else if (o.Total > 0) sum[o.Owner.Id] = new Group { Owner = o.Owner, Total = o.Total }; }
                last = (t.Item1, t.Item2, now); Groups = (app ? sum.Values.Where(g => g.Total > 0) : sum.Values.Where(g => g.Connections > 0)).ToList(); Measuring = true; Raise();
            });
        });
    }
    /// O Windows só conta os bytes de cada programa para quem tem permissão de administrador. Um ajudante pequeno faz isso e só isso.
    public void AllowPerApp() {
        if (helper != null) return; helper = new NetHelper((pid, d, u) => { lock (this) { bytes.TryGetValue(pid, out var b); bytes[pid] = (b.Item1 + d, b.Item2 + u); } }, on => Ui.Post(() => { PerApp = on; Groups = new List<Group>(); if (!on) helper = null; Raise(); }));
        helper.Start();
    }
    public void RunPing() {
        if (Ping == TestState.running) return; Ping = TestState.running; Raise();
        Task.Run(async () => {
            var times = new double?[10]; var warm = new System.Diagnostics.Stopwatch();
            for (int i = 0; i < 10; i++) { using (var p = new Ping()) try { warm.Restart(); var r = await p.SendPingAsync("1.1.1.1", 1200); double ms = warm.Elapsed.TotalMilliseconds; if (r.Status == IPStatus.Success) times[i] = r.RoundtripTime > 0 ? r.RoundtripTime : Math.Min(1, ms); } catch { } await Task.Delay(120); }
            var ok = times.Where(t => t.HasValue).Select(t => t.Value).ToList();
            Ui.Post(() => { if (ok.Count == 0) { Ping = TestState.failed; PingError = "Sem resposta da internet."; } else { PingAvg = ok.Average(); PingJitter = Math.Sqrt(ok.Average(t => (t - PingAvg) * (t - PingAvg))); PingLoss = (10 - ok.Count) * 10; PingTimes = times; Ping = TestState.done; } Raise(); });
        });
    }
    public void RunSpeed() {
        if (Speed == TestState.running) return; Speed = TestState.running; Raise();
        Task.Run(async () => {
            double d = 0, u = 0;
            try {
                ServicePointManager.DefaultConnectionLimit = Math.Max(16, ServicePointManager.DefaultConnectionLimit); d = await Measure(9.5, false); u = await Measure(8.5, true);
            } catch (Exception e) { Log.Write("velocidade: " + e.Message); }
            Ui.Post(() => { if (d <= 0) { Speed = TestState.failed; SpeedError = "Não deu para medir. Confira a conexão."; } else { SpeedDown = d; SpeedUp = u; Speed = TestState.done; App.Orbe.Cheer(2.5); } Raise(); });
        });
    }
    /// Quatro transferências ao mesmo tempo. O primeiro segundo e meio, de aceleração, não conta.
    static async Task<double> Measure(double seconds, bool up) {
        long total = 0, skipped = 0; var stop = new CancellationTokenSource(TimeSpan.FromSeconds(seconds)); var clock = System.Diagnostics.Stopwatch.StartNew(); double from = 0;
        async Task Work() {
            var buf = new byte[65536]; new Random().NextBytes(buf); int fails = 0;
            while (!stop.IsCancellationRequested && fails < 3) try {
                var r = (HttpWebRequest)WebRequest.Create(up ? "https://speed.cloudflare.com/__up" : "https://speed.cloudflare.com/__down?bytes=50000000"); r.UserAgent = "Mozilla/5.0"; r.Timeout = 8000; r.ReadWriteTimeout = 8000; r.AllowWriteStreamBuffering = false;
                using (stop.Token.Register(r.Abort)) {
                    if (up) { r.Method = "POST"; r.ContentLength = 25_000_000; using (var s = await r.GetRequestStreamAsync()) for (long left = r.ContentLength; left > 0 && !stop.IsCancellationRequested;) { int n = (int)Math.Min(left, buf.Length); await s.WriteAsync(buf, 0, n); left -= n; Interlocked.Add(ref total, n); } using (await r.GetResponseAsync()) { } }
                    else using (var res = await r.GetResponseAsync()) using (var s = res.GetResponseStream()) { int n; while (!stop.IsCancellationRequested && (n = await s.ReadAsync(buf, 0, buf.Length)) > 0) Interlocked.Add(ref total, n); }
                }
            } catch { if (!stop.IsCancellationRequested) { fails++; await Task.Delay(200); } }
        }
        var tasks = Enumerable.Range(0, 4).Select(_ => Task.Run(Work)).ToArray(); await Task.Delay(1500); skipped = Interlocked.Read(ref total); from = clock.Elapsed.TotalSeconds; await Task.WhenAll(tasks); double t = Math.Min(seconds, clock.Elapsed.TotalSeconds) - from; return t > 0.5 ? (total - skipped) * 8 / t / 1e6 : 0;
    }
    public void Shutdown() => helper?.Stop();
}

/// Quantas conexões abertas cada programa tem.
static class TcpTable {
    [DllImport("iphlpapi.dll")] static extern int GetExtendedTcpTable(IntPtr t, ref int size, bool order, int af, int cls, int r);
    public static Dictionary<int, int> Counts() {
        var r = new Dictionary<int, int>(); Read(2, 24, 20, 0, 12, r); Read(23, 56, 52, 48, 24, r); return r;
    }
    static void Read(int af, int row, int pidAt, int stateAt, int remoteAt, Dictionary<int, int> r) {
        int size = 0; GetExtendedTcpTable(IntPtr.Zero, ref size, false, af, 5, 0); if (size <= 0) return; size += 4096; var p = Marshal.AllocHGlobal(size);
        try {
            if (GetExtendedTcpTable(p, ref size, false, af, 5, 0) != 0) return; int n = Marshal.ReadInt32(p);
            for (int i = 0; i < n; i++) {
                int at = 4 + i * row, pid = Marshal.ReadInt32(p, at + pidAt); if (Marshal.ReadInt32(p, at + stateAt) != 5 || pid == 0) continue; // 5 = conexão ativa
                bool local = af == 2 ? Marshal.ReadByte(p, at + remoteAt) == 127 : Enumerable.Range(0, 15).All(k => Marshal.ReadByte(p, at + remoteAt + k) == 0); if (local) continue;
                r.TryGetValue(pid, out int c); r[pid] = c + 1;
            }
        } finally { Marshal.FreeHGlobal(p); }
    }
}
