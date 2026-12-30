using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows.Automation;

namespace WinOrbe;

/// Aperta os botões de microfone e áudio do próprio Discord pela acessibilidade do Windows, sem trazer a janela para a frente.
static class DiscordButtons {
    const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    static readonly Regex Mic = new Regex(@"^((un)?mute|turn (on|off) microphone|mudo|(des)?mutar|(des)?silenciar|(ativar|desativar|ligar|desligar|reativar) (o )?(mudo|microfone)|silenciar microfone)$", I);
    static readonly Regex Sound = new Regex(@"^((un)?deafen|(des)?ensurdecer|(ativar|desativar|ligar|desligar|reativar) (o )?([áa]udio|som)|silenciar (o )?([áa]udio|som)|(ativar|desativar) (modo )?surdo)$", I);
    static readonly object gate = new object(); static AutomationElement mic, sound;

    /// Verdadeiro se o botão foi apertado.
    public static bool Press(bool mute) { lock (gate) { try { return DoPress(mute); } catch (Exception e) { Log.Once("botões do Discord: " + e.GetType().Name); mic = sound = null; return false; } } }
    /// Estado dos botões já encontrados. Nulo é "não sei".
    public static (bool?, bool?) Read() { lock (gate) { try { return DoRead(); } catch { mic = sound = null; return (null, null); } } }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static (bool?, bool?) DoRead() => (State(mic), State(sound));
    static bool? State(AutomationElement e) => e != null && e.TryGetCurrentPattern(TogglePattern.Pattern, out var p) ? ((TogglePattern)p).Current.ToggleState == ToggleState.On : (bool?)null;
    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool DoPress(bool mute) {
        // O botão guardado deixa de valer quando o Discord recarrega a tela.
        try { if (Hit(mute ? mic : sound)) return true; } catch { }
        // Na primeira vez o Discord ainda está montando a lista de botões.
        for (int i = 0; i < 6; i++) { if (i > 0) System.Threading.Thread.Sleep(350); if (Find() && Hit(mute ? mic : sound)) return true; }
        return false;
    }
    static bool Hit(AutomationElement e) {
        if (e == null) return false;
        if (e.TryGetCurrentPattern(TogglePattern.Pattern, out var t)) { ((TogglePattern)t).Toggle(); return true; }
        if (e.TryGetCurrentPattern(InvokePattern.Pattern, out var v)) { ((InvokePattern)v).Invoke(); return true; } return false;
    }
    static bool Find() {
        mic = sound = null; var ask = new CacheRequest(); ask.Add(AutomationElement.NameProperty); ask.Add(AutomationElement.BoundingRectangleProperty); ask.Add(AutomationElement.IsTogglePatternAvailableProperty);
        var kind = new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.CheckBox));
        foreach (var w in Windows()) {
            List<AutomationElement> all; Rect area; using (ask.Activate()) { var root = AutomationElement.FromHandle(w); area = root.Cached.BoundingRectangle; all = root.FindAll(TreeScope.Descendants, kind).Cast<AutomationElement>().ToList(); }
            bool toggles(AutomationElement e) => (bool)e.GetCachedPropertyValue(AutomationElement.IsTogglePatternAvailableProperty);
            AutomationElement pick(Regex r) => all.Where(e => r.IsMatch((e.Cached.Name ?? "").Trim())).OrderByDescending(toggles).FirstOrDefault();
            mic = pick(Mic); sound = pick(Sound); var on = all.Where(toggles).ToList();
            // Em outra língua, valem as posições: os dois ficam lado a lado, no canto de baixo à esquerda.
            if (mic == null && sound == null) for (int i = 0; i + 1 < on.Count; i++) {
                Rect a = on[i].Cached.BoundingRectangle, b = on[i + 1].Cached.BoundingRectangle; if (a.IsEmpty || b.IsEmpty || area.IsEmpty) continue;
                if (Math.Abs(a.Top - b.Top) < 6 && b.Left > a.Left && b.Left - a.Right < 60 && a.Left - area.Left < 420 && area.Bottom - a.Bottom < 90) { mic = on[i]; sound = on[i + 1]; }
            }
            if (mic != null || sound != null) return true;
        }
        return false;
    }
    /// Inclui a janela escondida na bandeja do Windows.
    static List<IntPtr> Windows() {
        var ps = System.Diagnostics.Process.GetProcessesByName("Discord"); var ids = new HashSet<int>(ps.Select(p => p.Id)); foreach (var p in ps) p.Dispose(); var r = new List<IntPtr>();
        EnumWindows((h, l) => { GetWindowThreadProcessId(h, out int pid); if (ids.Contains(pid)) { var s = new System.Text.StringBuilder(64); GetClassName(h, s, 64); if (s.ToString() == "Chrome_WidgetWin_1" && GetWindowTextLength(h) > 0) r.Add(h); } return true; }, IntPtr.Zero); return r;
    }
    delegate bool Each(IntPtr h, IntPtr l);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EnumWindows(Each f, IntPtr l);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
}
