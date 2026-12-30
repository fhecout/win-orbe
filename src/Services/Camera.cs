using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;

namespace WinOrbe;

/// Espelho. A câmera só liga quando você clica e desliga ao sair da tela. Nada é gravado.
sealed class CameraService : Observable {
    public bool Running { get; private set; } public bool Starting { get; private set; } public string Error { get; private set; } public WriteableBitmap Image { get; private set; } public List<(string Id, string Name)> Devices { get; private set; } = new List<(string, string)>();
    object capture, reader; int turn; volatile bool busy;
    public string Chosen { get => App.Settings.Raw("camera", ""); set { App.Settings.SetRaw("camera", value); if (Running) { Stop(); Start(); } } }
    public void Start() {
        if (Running || Starting) return; Error = null; if (Environment.OSVersion.Version.Major < 10) { Error = "O espelho precisa do Windows 10 ou mais novo."; Raise(); return; } Starting = true; int me = ++turn; Raise();
        Ui.Run(async () => { try { await Open(me); } catch (UnauthorizedAccessException) { Error = "Permita a câmera em Configurações do Windows > Privacidade > Câmera."; } catch (Exception e) { Log.Write("câmera: " + e.Message); Error = "Não consegui abrir a câmera."; } if (me != turn) return; Starting = false; if (Error != null) Stop(); Raise(); });
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    async Task Open(int me) {
        var found = await Windows.Devices.Enumeration.DeviceInformation.FindAllAsync(Windows.Devices.Enumeration.DeviceClass.VideoCapture); Devices = found.Select(d => (d.Id, d.Name)).ToList(); if (Devices.Count == 0) { Error = "Nenhuma câmera encontrada."; return; }
        var c = new MediaCapture(); try { await c.InitializeAsync(new MediaCaptureInitializationSettings { VideoDeviceId = Devices.Any(d => d.Id == Chosen) ? Chosen : Devices[0].Id, StreamingCaptureMode = StreamingCaptureMode.Video, MemoryPreference = MediaCaptureMemoryPreference.Cpu, SharingMode = MediaCaptureSharingMode.ExclusiveControl }); } catch { c.Dispose(); throw; }
        var src = c.FrameSources.Values.Where(s => s.Info.SourceKind == MediaFrameSourceKind.Color).OrderBy(s => s.Info.MediaStreamType == MediaStreamType.VideoPreview ? 0 : 1).FirstOrDefault(); if (src == null) { c.Dispose(); Error = "Nenhuma câmera encontrada."; return; }
        // Um tamanho médio basta para o espelho e pesa pouco.
        var f = src.SupportedFormats.Where(x => x.VideoFormat.Width >= 640 && x.VideoFormat.Width <= 1280 && x.FrameRate.Denominator > 0 && x.FrameRate.Numerator / (double)x.FrameRate.Denominator >= 24).OrderBy(x => x.VideoFormat.Width).FirstOrDefault(); if (f != null) try { await src.SetFormatAsync(f); } catch { }
        var r = await c.CreateFrameReaderAsync(src); r.AcquisitionMode = MediaFrameReaderAcquisitionMode.Realtime; r.FrameArrived += Frame; await r.StartAsync(); if (me != turn) { await Shut(c, r); return; } capture = c; reader = r; Running = true;
    }
    void Frame(MediaFrameReader r, MediaFrameArrivedEventArgs a) {
        if (busy) return; busy = true;
        try {
            using (var f = r.TryAcquireLatestFrame()) using (var raw = f?.VideoMediaFrame?.SoftwareBitmap) {
                if (raw == null) { busy = false; return; } int w, h; byte[] px; using (var b = SoftwareBitmap.Convert(raw, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied)) { w = b.PixelWidth; h = b.PixelHeight; px = new byte[w * h * 4]; b.CopyToBuffer(px.AsBuffer()); }
                Ui.Post(() => { busy = false; if (!Running) return; bool first = Image == null || Image.PixelWidth != w || Image.PixelHeight != h; if (first) Image = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgr32, null); Image.WritePixels(new Int32Rect(0, 0, w, h), px, w * 4, 0); if (first) Raise(); });
            }
        } catch { busy = false; }
    }
    public void Stop() { turn++; Starting = false; if (reader != null || capture != null) Off(); Running = false; Image = null; Raise(); }
    [MethodImpl(MethodImplOptions.NoInlining)] void Off() { var c = (MediaCapture)capture; var r = (MediaFrameReader)reader; capture = reader = null; r.FrameArrived -= Frame; Ui.Run(() => Shut(c, r)); }
    [MethodImpl(MethodImplOptions.NoInlining)] static async Task Shut(MediaCapture c, MediaFrameReader r) { try { await r.StopAsync(); } catch { } r.Dispose(); c.Dispose(); }
}
