using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace WinOrbe;

sealed class InstalledApp { public string Name, Id, Exe; public string Target => @"shell:AppsFolder\" + Id; }

/// Aplicativos instalados, ícones e abertura. Funciona com programas comuns e da Microsoft Store.
static class Apps {
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr bitmap); }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string path, IntPtr ctx, [In] ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);
    [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int n, out BITMAP b);
    [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int Type, W, H, Stride; public ushort Planes, Bits; public IntPtr Data; }

    static readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
    public static List<InstalledApp> All { get; private set; } = new List<InstalledApp>();
    public static event Action Ready; public static bool Scanned { get; private set; }

    /// Ícone (ou miniatura) de um caminho ou de um aplicativo. O resultado fica guardado.
    public static ImageSource Icon(string target, int px = 64, bool thumb = false) {
        if (string.IsNullOrEmpty(target)) return null;
        var key = target + (thumb ? "|t" : "") + px;
        lock (icons) if (icons.TryGetValue(key, out var hit)) return hit;
        ImageSource img = null; IntPtr h = IntPtr.Zero;
        try {
            var iid = typeof(IShellItemImageFactory).GUID; SHCreateItemFromParsingName(target, IntPtr.Zero, ref iid, out var f);
            if (f.GetImage(new SIZE { W = px, H = px }, thumb ? 0 : 4, out h) == 0) img = FromBitmap(h);
            Marshal.ReleaseComObject(f);
        } catch { } finally { if (h != IntPtr.Zero) Native.DeleteObject(h); }
        if (img == null && File.Exists(target)) try { using (var i = System.Drawing.Icon.ExtractAssociatedIcon(target)) { img = Imaging.CreateBitmapSourceFromHIcon(i.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); img.Freeze(); } } catch { }
        lock (icons) { if (icons.Count > 300) icons.Clear(); icons[key] = img; }
        return img;
    }
    /// Mantém a transparência, que o caminho padrão do WPF perde.
    static ImageSource FromBitmap(IntPtr h) {
        GetObject(h, Marshal.SizeOf(typeof(BITMAP)), out var b); BitmapSource s;
        if (b.Bits == 32 && b.Data != IntPtr.Zero && b.H > 0) {
            var row = b.Stride; var bytes = new byte[row * b.H]; for (int y = 0; y < b.H; y++) Marshal.Copy(b.Data + (b.H - 1 - y) * row, bytes, y * row, row);
            bool alpha = false; for (int i = 3; i < bytes.Length; i += 4) if (bytes[i] != 0) { alpha = true; break; }
            s = BitmapSource.Create(b.W, b.H, 96, 96, alpha ? PixelFormats.Pbgra32 : PixelFormats.Bgr32, null, bytes, row);
        } else s = Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        s.Freeze(); return s;
    }

    /// Lista os aplicativos do menu Iniciar numa linha separada, para não atrasar a abertura.
    public static void Scan() {
        var t = new Thread(() => {
            var list = new List<InstalledApp>();
            try {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); dynamic items = shell.NameSpace("shell:AppsFolder").Items();
                foreach (dynamic i in items) {
                    string id = i.Path, name = i.Name, exe = null; try { exe = i.ExtendedProperty("System.Link.TargetParsingPath") as string; } catch { }
                    if (!string.IsNullOrEmpty(id) && !id.StartsWith("http")) list.Add(new InstalledApp { Name = name, Id = id, Exe = exe });
                }
            } catch (Exception e) { Log.Write("lista de aplicativos: " + e.Message); }
            Ui.Post(() => { All = list.OrderBy(a => a.Name).ToList(); Scanned = true; Ready?.Invoke(); });
        }) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
        t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    public static InstalledApp Find(params string[] names) {
        foreach (var n in names) { var a = All.Find(x => string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase)) ?? All.Find(x => x.Id.IndexOf(n + "!", StringComparison.OrdinalIgnoreCase) >= 0); if (a != null) return a; }
        return null;
    }
    public static InstalledApp ById(string id) => All.Find(a => string.Equals(a.Id, id, StringComparison.OrdinalIgnoreCase));
    public static ImageSource IconOf(InstalledApp a) => a == null ? null : Icon(a.Target);
    public static void Open(InstalledApp a) { if (a != null) Shell.Open("explorer.exe", a.Target); }

    // Processos
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder s, ref int n);
    public static string PathOf(int pid) {
        var h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return null;
        try { var s = new StringBuilder(1024); int n = 1024; return QueryFullProcessImageName(h, 0, s, ref n) ? s.ToString() : null; } catch { return null; } finally { CloseHandle(h); }
    }
    /// Janela principal de um programa que já está aberto.
    public static IntPtr WindowOf(string exe) {
        IntPtr found = IntPtr.Zero; Native.EnumProc p = (h, l) => {
            if (!Native.IsWindowVisible(h) || Native.GetWindow(h, 4) != IntPtr.Zero) return true; Native.GetWindowThreadProcessId(h, out int pid); var path = PathOf(pid);
            if (path == null || !Path.GetFileNameWithoutExtension(path).Equals(exe, StringComparison.OrdinalIgnoreCase)) return true; Native.GetWindowRect(h, out var r); if (r.W < 200) return true; found = h; return false;
        };
        Native.EnumWindows(p, IntPtr.Zero); GC.KeepAlive(p); return found;
    }
    /// Programas com janela aberta (nome do executável, minúsculo).
    public static HashSet<string> Running() {
        var pids = new HashSet<int>(); Native.EnumProc p = (h, l) => { if (Native.IsWindowVisible(h) && !Native.Cloaked(h) && Native.GetWindow(h, 4) == IntPtr.Zero) { Native.GetWindowThreadProcessId(h, out int pid); pids.Add(pid); } return true; };
        Native.EnumWindows(p, IntPtr.Zero); GC.KeepAlive(p); return new HashSet<string>(pids.Select(PathOf).Where(x => x != null).Select(x => Path.GetFileName(x).ToLowerInvariant()));
    }

    /// Cor média de uma imagem, para brilhos e barras.
    public static Color Average(BitmapSource s, bool vivid) {
        try {
            var small = new FormatConvertedBitmap(new TransformedBitmap(s, new ScaleTransform(24.0 / s.PixelWidth, 24.0 / s.PixelHeight)), PixelFormats.Bgra32, null, 0);
            int w = small.PixelWidth, h = small.PixelHeight; var px = new byte[w * h * 4]; small.CopyPixels(px, w * 4, 0); double r = 0, g = 0, b = 0, n = 0.0001;
            for (int i = 0; i < px.Length; i += 4) {
                double max = Math.Max(px[i], Math.Max(px[i + 1], px[i + 2])), min = Math.Min(px[i], Math.Min(px[i + 1], px[i + 2])), k = px[i + 3] / 255.0; if (vivid) k *= 0.02 + (max > 0 ? (max - min) / max : 0) * max / 255;
                b += px[i] * k; g += px[i + 1] * k; r += px[i + 2] * k; n += k;
            }
            return Color.FromRgb((byte)Math.Min(255, r / n), (byte)Math.Min(255, g / n), (byte)Math.Min(255, b / n));
        } catch { return C.Rgb(0x8E8E93); }
    }
}

/// O aplicativo dono de um processo: nome, ícone e cor.
sealed class Owner {
    public string Id, Name, Symbol = "gearshape"; public ImageSource Icon; public Color Color = C.Rgb(0x8E8E93);
    static readonly Dictionary<string, Owner> known = new Dictionary<string, Owner>(StringComparer.OrdinalIgnoreCase);
    static readonly string Win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    static readonly Owner system = new Owner { Id = "windows", Name = "Windows", Symbol = "square.grid.2x2.fill", Color = C.Rgb(0x4C9DFF) };
    static readonly HashSet<string> friendly = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "explorer.exe", "taskmgr.exe", "notepad.exe", "mspaint.exe", "cmd.exe", "powershell.exe", "mstsc.exe", "calc.exe", "snippingtool.exe" };
    public static Owner Of(int pid, string name = null) {
        var path = pid > 4 ? Apps.PathOf(pid) : null; if (path == null) return name != null && pid > 4 && !name.Equals("Registry", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("csrss") ? Named(name) : system;
        lock (known) {
            if (known.TryGetValue(path, out var o)) return o; var file = Path.GetFileName(path);
            if (path.StartsWith(Win, StringComparison.OrdinalIgnoreCase) && !friendly.Contains(file)) return known[path] = system;
            string title = null; try { var v = FileVersionInfo.GetVersionInfo(path); title = string.IsNullOrWhiteSpace(v.FileDescription) ? v.ProductName : v.FileDescription; } catch { }
            if (string.IsNullOrWhiteSpace(title)) title = Path.GetFileNameWithoutExtension(path); if (file.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase)) title = "Explorador de Arquivos";
            var same = known.Values.FirstOrDefault(x => x.Name == title.Trim()); if (same != null) return known[path] = same;
            o = new Owner { Id = path.ToLowerInvariant(), Name = title.Trim(), Icon = Apps.Icon(path), Symbol = "app.dashed" }; if (o.Icon is BitmapSource b) o.Color = Lift(Apps.Average(b, true)); return known[path] = o;
        }
    }
    static Owner Named(string name) { lock (known) { if (known.TryGetValue("?" + name, out var o)) return o; if (name.StartsWith("svchost") || name == "System" || name == "Memory Compression" || name == "MemCompression") return known["?" + name] = system; return known["?" + name] = new Owner { Id = "?" + name, Name = Path.GetFileNameWithoutExtension(name) }; } }
    /// Cores muito escuras somem no fundo preto.
    static Color Lift(Color c) { double m = Math.Max(c.R, Math.Max(c.G, c.B)); if (m < 1) return C.Rgb(0x8E8E93); double k = Math.Max(1, 175 / m); return Color.FromRgb((byte)Math.Min(255, c.R * k), (byte)Math.Min(255, c.G * k), (byte)Math.Min(255, c.B * k)); }
}

static class Copy {
    public static bool Text(string s) => Set(new DataObject(DataFormats.UnicodeText, s ?? ""));
    /// A área de transferência pode estar ocupada por outro programa; tenta algumas vezes.
    public static bool Set(DataObject d) {
        for (int i = 0; i < 5; i++) try { Clipboard.SetDataObject(d, true); return true; } catch { Thread.Sleep(30); }
        return false;
    }
}

/// Sons curtos feitos na hora, sem arquivos.
static class SoundFx {
    public enum Kind { open, close, done }
    static readonly Dictionary<Kind, System.IO.MemoryStream> made = new Dictionary<Kind, System.IO.MemoryStream>(); static System.Media.SoundPlayer player; static double volume = -1;
    public static void Prepare() { }
    public static void Play(Kind k) {
        if (!App.Settings.Sounds || App.Settings.SoundsVolume <= 0.001) return;
        try {
            if (volume != App.Settings.SoundsVolume) { volume = App.Settings.SoundsVolume; made.Clear(); }
            if (!made.TryGetValue(k, out var s)) made[k] = s = k switch { Kind.open => Wav((430, 640, 0.085)), Kind.close => Wav((560, 380, 0.075)), _ => Wav((659, 659, 0.09), (880, 880, 0.2)) };
            s.Position = 0; player = new System.Media.SoundPlayer(s); player.Play();
        } catch (Exception e) { Log.Error("som", e); }
    }
    static System.IO.MemoryStream Wav(params (double a, double b, double t)[] notes) {
        const int rate = 44100; var data = new List<short>(); double ph = 0;
        foreach (var n in notes) { int c = (int)(rate * n.t); for (int i = 0; i < c; i++) { double x = i / (double)c; ph += 2 * Math.PI * (n.a + (n.b - n.a) * x) / rate; double env = Math.Min(1, i / (rate * 0.005)) * Math.Pow(1 - x, 1.6); data.Add((short)(Math.Sin(ph) * env * volume * 0.8 * short.MaxValue)); } }
        for (int i = 0; i < rate / 25; i++) data.Add(0);
        var m = new System.IO.MemoryStream(); var w = new System.IO.BinaryWriter(m); int size = data.Count * 2;
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + size); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(size); foreach (var v in data) w.Write(v); w.Flush(); return m;
    }
}
