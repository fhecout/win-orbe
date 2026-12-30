using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace WinOrbe;

/// Print da tela: congela, você escolhe a área ou a janela, e ela vai para a área de transferência.
sealed class ScreenshotService {
    readonly List<CaptureWindow> open = new List<CaptureWindow>(); IntPtr before; public bool Active => open.Count > 0;
    public void Start() {
        if (Active) { Cancel(); return; } before = Native.GetForegroundWindow(); App.Manager.Close(true); App.Manager.Suspended = true;
        Ui.After(App.Manager.State.Closed() ? 0.05 : 0.3, () => { try { Show(); } catch (Exception e) { Log.Error("print", e); Cancel(); } });
    }
    void Show() {
        var rects = Windows(); foreach (var s in Manager.Connected()) { var w = new CaptureWindow(s, Grab(s), rects); w.Pick = r => Done(w, r); w.Cancel = Cancel; open.Add(w); } foreach (var w in open) w.Show();
        Native.GetCursorPos(out var p); var front = open.Find(w => w.Screen.Contains(p.X, p.Y)) ?? open.FirstOrDefault(); if (front != null) { Native.SetForegroundWindow(new WindowInteropHelper(front).Handle); front.Activate(); front.Focus(); }
    }
    static BitmapSource Grab(ScreenInfo s) {
        using (var b = new System.Drawing.Bitmap(s.W, s.H, System.Drawing.Imaging.PixelFormat.Format32bppRgb)) { using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(s.X, s.Y, 0, 0, b.Size); var h = b.GetHbitmap(); try { var i = Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); var o = new FormatConvertedBitmap(i, PixelFormats.Bgr32, null, 0); o.Freeze(); return o; } finally { Native.DeleteObject(h); } }
    }
    static List<RECT> Windows() {
        var l = new List<RECT>(); int me = System.Diagnostics.Process.GetCurrentProcess().Id;
        Native.EnumProc p = (h, x) => { if (!Native.IsWindowVisible(h) || Native.IsIconic(h) || Native.Cloaked(h) || h == Native.GetShellWindow()) return true; Native.GetWindowThreadProcessId(h, out int pid); if (pid == me || (Native.GetWindowLong(h, Native.GWL_EXSTYLE) & Native.WS_EX_TRANSPARENT) != 0) return true; var r = Native.Bounds(h); if (r.W >= 60 && r.H >= 40) l.Add(r); return true; };
        Native.EnumWindows(p, IntPtr.Zero); GC.KeepAlive(p); return l;
    }
    void Release() { open.Clear(); App.Manager.Suspended = false; if (before != IntPtr.Zero) Native.SetForegroundWindow(before); before = IntPtr.Zero; }
    void Cancel() { var l = open.ToArray(); Release(); foreach (var w in l) w.Leave(); }
    void Done(CaptureWindow w, Int32Rect r) {
        var others = open.Where(x => x != w).ToArray(); var crop = new CroppedBitmap(w.Still, r); crop.Freeze(); Release(); foreach (var o in others) o.Leave(); w.Fly(r);
        var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(crop)); var ms = new System.IO.MemoryStream(); e.Save(ms); var png = ms.ToArray(); var d = new DataObject(); d.SetData("PNG", new System.IO.MemoryStream(png), false); d.SetImage(crop); bool ok = Copy.Set(d);
        Ui.After(0.42, () => { if (!ok) { System.Media.SystemSounds.Beep.Play(); return; } SoundFx.Play(SoundFx.Kind.done); App.Activities.Post(new Activity { Symbol = "camera.viewfinder", Tint = C.Green, Title = "Print copiado", Subtitle = $"{r.Width} × {r.Height} · cole com Ctrl+V", ActionTitle = "Salvar", Action = () => Save(png), Duration = 4, Art = () => U.RoundPic(crop, 34, 8) }); });
    }
    static void Save(byte[] png) { try { var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Print " + DateTime.Now.ToString("yyyy-MM-dd 'às' HH.mm.ss") + ".png"); File.WriteAllBytes(f, png); Shell.Reveal(f); } catch (Exception e) { Log.Error("salvar print", e); System.Media.SystemSounds.Beep.Play(); } }
}

sealed class CaptureWindow : Window {
    public readonly ScreenInfo Screen; public readonly BitmapSource Still; public Action<Int32Rect> Pick; public Action Cancel; readonly List<RECT> windows; readonly Veil veil; Point? from; bool dragging, done;
    public CaptureWindow(ScreenInfo s, BitmapSource still, List<RECT> windows) {
        Screen = s; Still = still; this.windows = windows; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; AllowsTransparency = true; Background = Brushes.Transparent; WindowStartupLocation = WindowStartupLocation.Manual; Left = s.X; Top = s.Y; Width = 200; Height = 200; Cursor = Cursors.Cross; Title = "Selecionar área do print"; Focusable = true; FontFamily = F.Family;
        veil = new Veil { Still = still }; Content = veil; SourceInitialized += (a, e) => Native.SetWindowPos(new WindowInteropHelper(this).Handle, Native.HWND_TOPMOST, s.X, s.Y, s.W, s.H, 0); Loaded += (a, e) => { Native.SetWindowPos(new WindowInteropHelper(this).Handle, Native.HWND_TOPMOST, s.X, s.Y, s.W, s.H, 0); Track(); };
        MouseLeftButtonDown += (a, e) => { if (!done) { from = e.GetPosition(veil); dragging = false; CaptureMouse(); } }; MouseMove += (a, e) => Track(); MouseRightButtonDown += (a, e) => { if (!done) Cancel(); }; MouseLeave += (a, e) => { if (from == null) { veil.Hole = Rect.Empty; veil.InvalidateVisual(); } };
        MouseLeftButtonUp += (a, e) => { if (done || from == null) return; Track(); from = null; ReleaseMouseCapture(); if (veil.Hole.Width >= 2 && veil.Hole.Height >= 2) Choose(veil.Hole); else dragging = false; };
        KeyDown += (a, e) => { if (done) return; if (e.Key == Key.Escape) Cancel(); else if (e.Key == Key.Space || e.Key == Key.Enter) Choose(new Rect(0, 0, veil.ActualWidth, veil.ActualHeight)); };
    }
    double K => Screen.W / Math.Max(1, veil.ActualWidth);
    void Track() {
        if (done) return; var p = Mouse.GetPosition(veil); if (from is Point o) { if (dragging || (p - o).Length >= 4) { dragging = true; veil.Hole = Rect.Intersect(new Rect(o, p), new Rect(0, 0, veil.ActualWidth, veil.ActualHeight)); veil.Radius = 0; } }
        else { Native.GetCursorPos(out var c); var w = windows.Cast<RECT?>().FirstOrDefault(r => c.X >= r.Value.L && c.X < r.Value.R && c.Y >= r.Value.T && c.Y < r.Value.B); veil.Hole = w is RECT q ? Rect.Intersect(new Rect((q.L - Screen.X) / K, (q.T - Screen.Y) / K, q.W / K, q.H / K), new Rect(0, 0, veil.ActualWidth, veil.ActualHeight)) : Rect.Empty; veil.Radius = 8; }
        veil.Badge = dragging && !veil.Hole.IsEmpty ? $"{Math.Round(veil.Hole.Width * K)} × {Math.Round(veil.Hole.Height * K)}" : null; veil.Hint = from == null; veil.InvalidateVisual();
    }
    void Choose(Rect r) { int x = Math.Max(0, (int)Math.Round(r.X * K)), y = Math.Max(0, (int)Math.Round(r.Y * K)), w = Math.Min(Still.PixelWidth - x, (int)Math.Round(r.Width * K)), h = Math.Min(Still.PixelHeight - y, (int)Math.Round(r.Height * K)); if (w < 1 || h < 1) return; done = true; Pick(new Int32Rect(x, y, w, h)); }
    public void Leave() { done = true; IsHitTestVisible = false; veil.Fade(0, 0.14); Ui.After(0.16, Close); }
    /// O recorte voa até a ilha.
    public void Fly(Int32Rect r) {
        if (Motion.Still) { Leave(); return; } IsHitTestVisible = false; double k = K; var pic = new Border { Background = new ImageBrush(new CroppedBitmap(Still, r)) { Stretch = Stretch.UniformToFill }, BorderBrush = C.White(0.9).B(), BorderThickness = new Thickness(2), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        double x0 = r.X / k, y0 = r.Y / k, w0 = r.Width / k, h0 = r.Height / k, h1 = 40, w1 = Math.Min(90, Math.Max(24, w0 / Math.Max(1, h0) * h1)), x1 = veil.ActualWidth / 2 - w1 / 2, y1 = 6, t = 0; Content = null; Content = U.Z(veil, pic); veil.Fade(0, 0.2); Action<double> step = null;
        step = dt => { t = Math.Min(1, t + dt / 0.46); double e = 1 - Math.Pow(1 - t, 3); pic.Width = w0 + (w1 - w0) * e; pic.Height = h0 + (h1 - h0) * e; pic.Margin = new Thickness(x0 + (x1 - x0) * e, y0 + (y1 - y0) * (t * t * (3 - 2 * t)), 0, 0); pic.CornerRadius = new CornerRadius(10 * e); pic.Opacity = t > 0.8 ? (1 - t) / 0.2 : 1; if (t >= 1) { Frames.Remove(step); Close(); } }; step(0); Frames.Add(step);
    }
    sealed class Veil : FrameworkElement {
        public BitmapSource Still; public Rect Hole = Rect.Empty; public double Radius; public string Badge; public bool Hint = true; const string Help = "Arraste a área   ·   Clique numa janela   ·   Espaço: tela inteira   ·   Esc: cancelar";
        protected override void OnRender(DrawingContext dc) {
            var all = new Rect(0, 0, ActualWidth, ActualHeight); dc.DrawImage(Still, all); Geometry g = new RectangleGeometry(all); bool hole = !Hole.IsEmpty && Hole.Width > 0 && Hole.Height > 0; if (hole) g = new CombinedGeometry(GeometryCombineMode.Exclude, g, new RectangleGeometry(Hole, Radius, Radius)); dc.DrawGeometry(C.Black(0.48).B(), null, g);
            if (hole) dc.DrawRoundedRectangle(null, new Pen(Brushes.White, 2), Rect.Inflate(Hole, 1, 1), Radius + 1, Radius + 1); if (Badge != null) Box(dc, Badge, 12, Hole.X + Hole.Width / 2, Hole.Bottom + 34 <= ActualHeight ? Hole.Bottom + 10 : Hole.Bottom - 34, 24, 20); if (Hint) Box(dc, Help, 13, ActualWidth / 2, 70, 36, 44);
        }
        void Box(DrawingContext dc, string s, double size, double cx, double y, double h, double pad) { var t = Shapes.Text(s, size, Colors.White, FontWeights.SemiBold); double w = t.Width + pad, x = Math.Min(Math.Max(6, cx - w / 2), ActualWidth - w - 6); dc.DrawRoundedRectangle(C.Rgb(0x121212, 0.94).B(), new Pen(C.White(0.14).B(), 1), new Rect(x, y, w, h), h / 2, h / 2); dc.DrawText(t, new Point(x + pad / 2, y + (h - t.Height) / 2)); }
    }
}
