using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using System.Web.Script.Serialization;

namespace WinOrbe;

/// Objeto que avisa quando muda. As telas escutam só enquanto estão à vista.
class Observable {
    public event Action Changed;
    protected internal void Raise() => Changed?.Invoke();
}

static class Ui {
    static Dispatcher D => Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
    public static void Post(Action a) => D.BeginInvoke(DispatcherPriority.Normal, a);
    public static void Later(Action a) => D.BeginInvoke(DispatcherPriority.Background, a);

    /// Executa depois de um tempo. O retorno cancela.
    public static Delay After(double seconds, Action a) => new Delay(seconds, a);

    public static DispatcherTimer Every(double seconds, Action a, DispatcherPriority p = DispatcherPriority.Background) {
        var t = new DispatcherTimer(p) { Interval = TimeSpan.FromSeconds(seconds) };
        t.Tick += (s, e) => { try { a(); } catch (Exception ex) { Log.Error("timer", ex); } };
        t.Start();
        return t;
    }

    public static async void Run(Func<Task> work) {
        try { await work(); } catch (Exception ex) { Log.Error("tarefa", ex); }
    }
}

sealed class Delay {
    readonly DispatcherTimer timer;
    public Delay(double seconds, Action a) {
        timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(Math.Max(0.001, seconds)) };
        timer.Tick += (s, e) => { timer.Stop(); try { a(); } catch (Exception ex) { Log.Error("atraso", ex); } };
        timer.Start();
    }
    public void Cancel() => timer.Stop();
}

static class Paths {
    public static readonly string Support = Folder(Environment.GetEnvironmentVariable("WINORBE_DATA")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WinOrbe"));
    public static string Folder(string p) { Directory.CreateDirectory(p); return p; }
    public static string In(string name) => Path.Combine(Support, name);
    public static string Exe => Process.GetCurrentProcess().MainModule.FileName;
}

/// Diário de erros, só neste PC, para ajudar a descobrir problemas. No máximo 200 KB.
static class Log {
    static readonly HashSet<string> once = new HashSet<string>();
    /// Para o que se repete a cada poucos minutos.
    public static void Once(string s) { lock (once) if (!once.Add(s)) return; Write(s); }
    static readonly object gate = new object();
    public static void Error(string where, Exception e) => Write(where + ": " + e);
    public static void Write(string text) {
        try {
            lock (gate) {
                var f = Paths.In("erros.log");
                if (File.Exists(f) && new FileInfo(f).Length > 200_000) File.Delete(f);
                File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + text + Environment.NewLine);
            }
        } catch { }
    }
}

static class Json {
    static JavaScriptSerializer S => new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024, RecursionLimit = 100 };
    public static string Write(object o) => S.Serialize(o);
    public static T Read<T>(string s) => S.Deserialize<T>(s);
    public static object Parse(string s) { try { return S.DeserializeObject(s); } catch { return null; } }

    /// Caminha por chaves e índices: Json.Get(o, "a", 0, "b").
    public static object Get(object o, params object[] path) {
        foreach (var p in path) {
            if (p is string k) { if (!(o is Dictionary<string, object> d) || !d.TryGetValue(k, out o)) return null; }
            else if (p is int i) { if (!(o is object[] a) || i >= a.Length) return null; o = a[i]; }
        }
        return o;
    }
    public static string Text(object o, params object[] path) => Get(o, path) as string;
    public static double? Num(object o, params object[] path) {
        var v = Get(o, path);
        if (v == null || v is string || v is bool) return null;
        try { return Convert.ToDouble(v); } catch { return null; }
    }
    public static object[] List(object o, params object[] path) => Get(o, path) as object[] ?? new object[0];
}

static class Store {
    static readonly Dictionary<string, Delay> pending = new Dictionary<string, Delay>();
    public static T Load<T>(string name) where T : class {
        try {
            var f = Paths.In(name + ".json");
            return File.Exists(f) ? Json.Read<T>(File.ReadAllText(f)) : null;
        } catch (Exception e) { Log.Error("ler " + name, e); return null; }
    }
    public static void Save(object o, string name) {
        try {
            var f = Paths.In(name + ".json");
            var tmp = f + ".tmp";
            File.WriteAllText(tmp, Json.Write(o));
            if (File.Exists(f)) File.Replace(tmp, f, null); else File.Move(tmp, f);
        } catch (Exception e) { Log.Error("gravar " + name, e); }
    }
    /// Junta várias mudanças seguidas numa gravação só.
    public static void SaveSoon(Func<object> get, string name, double wait = 0.4) {
        if (pending.TryGetValue(name, out var d)) d.Cancel();
        writers[name] = get;
        pending[name] = Ui.After(wait, () => { pending.Remove(name); writers.Remove(name); Save(get(), name); });
    }
    static readonly Dictionary<string, Func<object>> writers = new Dictionary<string, Func<object>>();
    public static void Flush() { foreach (var w in writers.ToArray()) Save(w.Value(), w.Key); writers.Clear(); }
    public static void Discard() { foreach (var p in pending.Values) p.Cancel(); pending.Clear(); writers.Clear(); }
}

static class Shell {
    public static bool Open(string target, string args = null) {
        try { Process.Start(new ProcessStartInfo(target, args ?? "") { UseShellExecute = true })?.Dispose(); return true; }
        catch (Exception e) { Log.Error("abrir " + Path.GetFileName(target), e); return false; }
    }
    public static void Reveal(string path) => Open("explorer.exe", "/select,\"" + path + "\"");
    public static bool IsWebUrl(string s) => Uri.TryCreate(s, UriKind.Absolute, out var u) && (u.Scheme == "http" || u.Scheme == "https");
}
