using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

namespace WinOrbe;

/// Lado normal: abre o ajudante com permissão e recebe "processo recebido enviado" por um canal só deste usuário.
sealed class NetHelper {
    readonly Action<int, long, long> got; readonly Action<bool> state; NamedPipeServerStream pipe;
    public NetHelper(Action<int, long, long> got, Action<bool> state) { this.got = got; this.state = state; }
    public void Start() {
        var name = "winorbe-rede-" + Guid.NewGuid().ToString("N");
        Task.Run(async () => {
            try {
                var sec = new PipeSecurity(); sec.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow)); sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
                pipe = new NamedPipeServerStream(name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 65536, 0, sec);
                var p = Process.Start(new ProcessStartInfo(Paths.Exe, "--rede " + name) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden });
                using (var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30))) await pipe.WaitForConnectionAsync(limit.Token); state(true);
                using (var r = new System.IO.StreamReader(pipe)) { string line; while ((line = await r.ReadLineAsync()) != null) { var f = line.Split(' '); if (f.Length == 3 && int.TryParse(f[0], out int pid) && long.TryParse(f[1], out long d) && long.TryParse(f[2], out long u)) got(pid, d, u); } }
            } catch (Exception e) { Log.Write("medir por aplicativo: " + e.Message); }
            Stop(); state(false);
        });
    }
    /// Fechar o canal encerra o ajudante.
    public void Stop() { try { pipe?.Dispose(); } catch { } pipe = null; }
}

/// Lado com permissão: conta os bytes que o Windows informa por processo. Não vê o conteúdo nem os endereços.
static class NetMeter {
    const string Session = "WinOrbe-Rede"; static readonly Guid Provider = new Guid("7DD42A49-5329-4832-8DFD-43D979153A88");
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "StartTraceW")] static extern int StartTrace(out ulong h, string name, IntPtr props);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "ControlTraceW")] static extern int ControlTrace(ulong h, string name, IntPtr props, int code);
    [DllImport("advapi32.dll")] static extern int EnableTraceEx2(ulong h, ref Guid provider, uint code, byte level, ulong any, ulong all, uint timeout, IntPtr p);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "OpenTraceW")] static extern ulong OpenTrace(IntPtr logfile);
    [DllImport("advapi32.dll")] static extern int ProcessTrace(ulong[] h, int n, IntPtr a, IntPtr b);
    delegate void OnRecord(IntPtr record); static OnRecord keep; static readonly Dictionary<int, long[]> sums = new Dictionary<int, long[]>();

    static IntPtr Props() {
        int size = 120 + 256; var p = Marshal.AllocHGlobal(size); for (int i = 0; i < size; i++) Marshal.WriteByte(p, i, 0);
        Marshal.WriteInt32(p, 0, size); Marshal.WriteInt32(p, 40, 1); Marshal.WriteInt32(p, 44, 0x20000); Marshal.WriteInt32(p, 48, 64); Marshal.WriteInt32(p, 52, 4); Marshal.WriteInt32(p, 56, 32); Marshal.WriteInt32(p, 64, 0x100); Marshal.WriteInt32(p, 68, 1); Marshal.WriteInt32(p, 116, 120); return p;
    }
    public static int Run(string pipeName) {
        if (IntPtr.Size != 8) return 2; // só em Windows de 64 bits
        using (var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.Out)) {
            pipe.Connect(8000); ControlTrace(0, Session, Props(), 1);
            int e = StartTrace(out ulong h, Session, Props()); if (e != 0) { Log.Write("StartTrace " + e); return 3; }
            try {
                var id = Provider; e = EnableTraceEx2(h, ref id, 1, 4, 0x30, 0, 0, IntPtr.Zero); if (e != 0) { Log.Write("EnableTraceEx2 " + e); return 4; }
                var f = Marshal.AllocHGlobal(448); for (int i = 0; i < 448; i++) Marshal.WriteByte(f, i, 0); Marshal.WriteIntPtr(f, 8, Marshal.StringToHGlobalUni(Session)); Marshal.WriteInt32(f, 28, 0x100 | 0x10000000); keep = Record; Marshal.WriteIntPtr(f, 424, Marshal.GetFunctionPointerForDelegate(keep));
                ulong t = OpenTrace(f); if (t == ulong.MaxValue) { Log.Write("OpenTrace " + Marshal.GetLastWin32Error()); return 5; }
                new Thread(() => ProcessTrace(new[] { t }, 1, IntPtr.Zero, IntPtr.Zero)) { IsBackground = true }.Start();
                using (var w = new System.IO.StreamWriter(pipe) { AutoFlush = false }) while (true) {
                    Thread.Sleep(1000); KeyValuePair<int, long[]>[] all; lock (sums) { all = sums.ToArray(); sums.Clear(); }
                    foreach (var s in all) w.WriteLine(s.Key + " " + s.Value[0] + " " + s.Value[1]); w.WriteLine("0 0 0"); w.Flush(); // falha quando o Win Orbe fecha, e aí o ajudante sai
                }
            } catch (System.IO.IOException) { return 0; } finally { ControlTrace(0, Session, Props(), 1); }
        }
    }
    static void Record(IntPtr r) {
        int id = (ushort)Marshal.ReadInt16(r, 40), len = (ushort)Marshal.ReadInt16(r, 86); if (len < 8) return; bool sent = id == 10 || id == 26 || id == 42 || id == 58, received = id == 11 || id == 27 || id == 43 || id == 59; if (!sent && !received) return;
        var d = Marshal.ReadIntPtr(r, 96); int pid = Marshal.ReadInt32(d), size = Marshal.ReadInt32(d, 4); if (size <= 0) return; lock (sums) { if (!sums.TryGetValue(pid, out var s)) sums[pid] = s = new long[2]; s[sent ? 1 : 0] += size; }
    }
}
