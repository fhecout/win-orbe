using System.Collections.Specialized;
using System.IO.Compression;
using System.Windows.Media.Imaging;

namespace WinOrbe;

sealed class TrayItem {
    public string Id { get; set; } = Guid.NewGuid().ToString("N"); public string Kind { get; set; } = "file"; public string Value { get; set; } = "";
    [System.Web.Script.Serialization.ScriptIgnore] public bool IsFile => Kind == "file"; [System.Web.Script.Serialization.ScriptIgnore] public bool Available => !IsFile || File.Exists(Value) || Directory.Exists(Value);
    [System.Web.Script.Serialization.ScriptIgnore] public string Name => IsFile ? Path.GetFileName(Value.TrimEnd('\\')) is var n && n.Length > 0 ? n : Value : Kind == "link" ? Uri.TryCreate(Value, UriKind.Absolute, out var u) ? u.Host : "Link" : Value.Length > 40 ? Value.Substring(0, 40) : Value;
}

/// Bandeja: guarda só o caminho dos arquivos, nunca uma cópia.
sealed class FileService : Observable {
    public List<TrayItem> Items { get; private set; } = Store.Load<List<TrayItem>>("bandeja") ?? new List<TrayItem>(); public int DropPulse; public string Working;
    static readonly HashSet<string> Images = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".bmp", ".tif", ".tiff", ".heic", ".webp" };
    void Save() { Store.SaveSoon(() => Items, "bandeja"); Raise(); }
    public static bool Accepts(IDataObject d) { try { return d.GetDataPresent(DataFormats.FileDrop) || d.GetDataPresent(DataFormats.UnicodeText) || d.GetDataPresent(DataFormats.Text); } catch { return false; } }
    public bool Receive(IDataObject d) {
        var add = new List<TrayItem>();
        try {
            if (d.GetDataPresent(DataFormats.FileDrop) && d.GetData(DataFormats.FileDrop) is string[] fs) add.AddRange(fs.Select(f => new TrayItem { Value = f }));
            else if ((d.GetData(DataFormats.UnicodeText) ?? d.GetData(DataFormats.Text)) is string t && t.Trim().Length > 0) { t = t.Trim(); add.Add(new TrayItem { Kind = Shell.IsWebUrl(t) ? "link" : "text", Value = t.Length > 20000 ? t.Substring(0, 20000) : t }); }
        } catch (Exception e) { Log.Error("bandeja", e); }
        if (add.Count == 0) return false; var have = new HashSet<string>(Items.Select(i => i.Value)); Items = add.Where(a => !have.Contains(a.Value)).Concat(Items).ToList(); DropPulse++; Save(); return true;
    }
    public void Remove(TrayItem i) { Items = Items.Where(x => x != i).ToList(); Save(); } public void Clear() { Items = new List<TrayItem>(); Save(); }
    public void Open(TrayItem i) { if (i.IsFile) { if (i.Available) Shell.Open(i.Value); } else if (i.Kind == "link") { if (Shell.IsWebUrl(i.Value)) Shell.Open(i.Value); } else Copy.Text(i.Value); }
    public static DataObject Data(TrayItem i) { var d = new DataObject(); if (i.IsFile) d.SetFileDropList(new StringCollection { i.Value }); else d.SetText(i.Value); return d; }
    public static bool IsImage(TrayItem i) => i.IsFile && Images.Contains(Path.GetExtension(i.Value)) && File.Exists(i.Value);
    static string Free(string dir, string name, string ext) { var p = Path.Combine(dir, name + ext); for (int n = 2; File.Exists(p); n++) p = Path.Combine(dir, $"{name} {n}{ext}"); return p; }
    void Work(string what, Func<(string path, string note)> f) {
        Working = what; Raise(); Task.Run(() => { try { var r = f(); Ui.Post(() => { Working = null; Items = Items.Where(x => x.Value != r.path).Prepend(new TrayItem { Value = r.path }).ToList(); Save(); App.Orbe.Cheer(3); App.Activities.Post(new Activity { Symbol = "checkmark.circle.fill", Tint = C.Green, Title = r.note, ActionTitle = "Mostrar", Action = () => Shell.Reveal(r.path), Duration = 5 }); }); } catch (Exception e) { Log.Error(what, e); Ui.Post(() => { Working = null; Raise(); App.Activities.Post(new Activity { Symbol = "exclamationmark.triangle.fill", Tint = C.Orange, Title = "Não deu certo", Subtitle = "O arquivo original continua como estava." }); }); } });
    }
    static string Size(long b) => b >= 1e6 ? (b / 1e6).ToString("0.0", App.Pt) + " MB" : Math.Max(1, b / 1000) + " KB";
    /// Uma cópia menor ao lado da original, com no máximo 1600 pixels.
    public void Shrink(TrayItem i) => Work("Diminuindo…", () => {
        BitmapFrame src; using (var s = File.OpenRead(i.Value)) { src = BitmapDecoder.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0]; }
        int turn = 0; try { if (src.Metadata is BitmapMetadata m && m.GetQuery("/app1/ifd/{ushort=274}") is ushort o) turn = o == 3 ? 180 : o == 6 ? 90 : o == 8 ? 270 : 0; } catch { }
        double k = Math.Min(1, 1600.0 / Math.Max(src.PixelWidth, src.PixelHeight)); BitmapSource b = new TransformedBitmap(src, new TransformGroup { Children = { new ScaleTransform(k, k), new RotateTransform(turn) } }); bool alpha = Alpha(b);
        BitmapEncoder enc = alpha ? new PngBitmapEncoder() : (BitmapEncoder)new JpegBitmapEncoder { QualityLevel = 82 }; enc.Frames.Add(BitmapFrame.Create(b)); var to = Free(Path.GetDirectoryName(i.Value), Path.GetFileNameWithoutExtension(i.Value) + " menor", alpha ? ".png" : ".jpg");
        using (var s = File.Create(to)) enc.Save(s); return (to, $"De {Size(new System.IO.FileInfo(i.Value).Length)} para {Size(new System.IO.FileInfo(to).Length)}");
    });
    static bool Alpha(BitmapSource b) { var c = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0); var px = new byte[c.PixelWidth * 4]; for (int y = 0; y < c.PixelHeight; y += Math.Max(1, c.PixelHeight / 64)) { c.CopyPixels(new Int32Rect(0, y, c.PixelWidth, 1), px, px.Length, 0); for (int x = 3; x < px.Length; x += 4) if (px[x] < 250) return true; } return false; }
    public void Zip(TrayItem i) => Work("Criando zip…", () => {
        bool dir = Directory.Exists(i.Value); var from = i.Value.TrimEnd('\\'); var to = Free(Path.GetDirectoryName(from), dir ? Path.GetFileName(from) : Path.GetFileNameWithoutExtension(from), ".zip");
        if (dir) ZipFile.CreateFromDirectory(from, to, CompressionLevel.Optimal, true); else using (var z = ZipFile.Open(to, ZipArchiveMode.Create)) z.CreateEntryFromFile(from, Path.GetFileName(from)); return (to, "Zip criado: " + Size(new System.IO.FileInfo(to).Length));
    });
}

sealed class ClipItem { public string Id { get; set; } = Guid.NewGuid().ToString("N"); public string Kind { get; set; } public string Text { get; set; } public string App { get; set; } public bool Pinned { get; set; } public DateTime Added { get; set; } = DateTime.UtcNow; }

/// Histórico do que foi copiado. Só neste PC, e só quando ligado.
sealed class ClipboardService : Observable {
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    public List<ClipItem> Items { get; private set; } = new List<ClipItem>(); IntPtr window; bool on; uint own; static string Folder => Path.Combine(Paths.Support, "copiados"); public static string ImagePath(ClipItem i) => Path.Combine(Folder, Path.GetFileName(i.Id) + ".png");
    public void Start(IntPtr w) { window = w; App.Settings.Changed += Sync; Sync(); }
    void Sync() { bool now = App.Settings.ClipboardEnabled; if (now == on) return; on = now; if (on) { Items = Store.Load<List<ClipItem>>("copiados") ?? new List<ClipItem>(); Trim(); Native.AddClipboardFormatListener(window); } else Native.RemoveClipboardFormatListener(window); Raise(); }
    void Save() { Store.SaveSoon(() => Items, "copiados", 0.8); Raise(); }
    public void Updated() { if (on && !App.Settings.ClipboardPaused) Ui.After(0.12, () => Read(0)); }
    void Read(int tries) {
        uint seq = GetClipboardSequenceNumber(); if (seq == own) return;
        try {
            var d = Clipboard.GetDataObject(); if (d == null) return; foreach (var f in new[] { "ExcludeClipboardContentFromMonitorProcessing", "Clipboard Viewer Ignore" }) if (d.GetDataPresent(f)) return;
            if (d.GetDataPresent("CanIncludeInClipboardHistory") && d.GetData("CanIncludeInClipboardHistory") is System.IO.MemoryStream m && m.ReadByte() == 0) return;
            Native.GetWindowThreadProcessId(Native.GetClipboardOwner(), out int pid); var exe = Path.GetFileNameWithoutExtension(Apps.PathOf(pid) ?? "").ToLowerInvariant(); if (exe.Length > 0 && App.Settings.ClipboardExcluded.Any(x => exe.Contains(x.ToLowerInvariant()))) return; var from = exe.Length > 0 ? Owner.Of(pid).Name : "";
            if (d.GetDataPresent(DataFormats.FileDrop) && d.GetData(DataFormats.FileDrop) is string[] fs && fs.Length > 0) Add("file", string.Join("\n", fs), from, null);
            else if (d.GetDataPresent(DataFormats.UnicodeText) && d.GetData(DataFormats.UnicodeText) is string t) { if (t.Trim().Length > 0) { if (t.Length > 20000) t = t.Substring(0, 20000); Add(Shell.IsWebUrl(t.Trim()) ? "link" : Code(t) ? "code" : "text", t, from, null); } }
            else if (d.GetDataPresent(DataFormats.Bitmap) && Clipboard.GetImage() is BitmapSource b) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); var ms = new System.IO.MemoryStream(); e.Save(ms); if (ms.Length < 12_000_000) { using (var sha = System.Security.Cryptography.SHA256.Create()) Add("image", $"Imagem {b.PixelWidth} × {b.PixelHeight}#" + BitConverter.ToString(sha.ComputeHash(ms.ToArray()), 0, 8), from, ms.ToArray()); } }
        } catch (System.Runtime.InteropServices.COMException) { if (tries < 4) Ui.After(0.15, () => Read(tries + 1)); } catch (Exception e) { Log.Write("copiados: " + e.GetType().Name); }
    }
    static bool Code(string t) => t.Contains("\n") && System.Text.RegularExpressions.Regex.Matches(t, @"[{};]\s*$|^\s*(def|func|function|class|import|const|let|var|public|if|for|return)\b|=>", System.Text.RegularExpressions.RegexOptions.Multiline).Count >= 2;
    void Add(string kind, string text, string app, byte[] image) {
        var old = Items.Find(i => i.Kind == kind && i.Text == text); var n = new ClipItem { Kind = kind, Text = text, App = app, Pinned = old?.Pinned ?? false }; if (old != null) { n.Id = old.Id; Items.Remove(old); } if (image != null) try { Paths.Folder(Folder); File.WriteAllBytes(ImagePath(n), image); } catch { return; } Items.Insert(0, n); Trim(); Save();
    }
    void Trim() {
        var keep = DateTime.UtcNow.AddDays(-App.Settings.ClipboardExpiryDays); int n = 0; Items = Items.Where(i => i.Pinned || (++n <= App.Settings.ClipboardMax && (App.Settings.ClipboardExpiryDays <= 0 || i.Added > keep))).ToList();
        try { if (Directory.Exists(Folder)) { var ids = new HashSet<string>(Items.Select(i => i.Id)); foreach (var f in Directory.GetFiles(Folder, "*.png")) if (!ids.Contains(Path.GetFileNameWithoutExtension(f))) File.Delete(f); } } catch { }
    }
    public void Copy(ClipItem i) {
        var d = new DataObject(); if (i.Kind == "image") { try { d.SetImage(Load(i, 0)); } catch { return; } } else if (i.Kind == "file") { var c = new StringCollection(); c.AddRange(i.Text.Split('\n')); d.SetFileDropList(c); } else d.SetText(i.Text); WinOrbe.Copy.Set(d); own = GetClipboardSequenceNumber();
    }
    public static BitmapSource Load(ClipItem i, int px) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; if (px > 0) b.DecodePixelHeight = px; b.UriSource = new Uri(ImagePath(i)); b.EndInit(); b.Freeze(); return b; }
    public void TogglePin(ClipItem i) { i.Pinned = !i.Pinned; Save(); } public void Remove(ClipItem i) { Items.Remove(i); Trim(); Save(); } public void Clear() { Items = Items.Where(i => i.Pinned).ToList(); Trim(); Save(); }
}

sealed class ShortcutItem { public string Id { get; set; } = Guid.NewGuid().ToString("N"); public string Kind { get; set; } = "app"; public string Name { get; set; } public string Target { get; set; } public string Exe { get; set; } }
sealed class ShortcutGroup { public string Id { get; set; } = Guid.NewGuid().ToString("N"); public string Name { get; set; } public List<ShortcutItem> Items { get; set; } = new List<ShortcutItem>(); }

sealed class ShortcutsService : Observable {
    public List<ShortcutGroup> Groups { get; private set; } = Store.Load<List<ShortcutGroup>>("atalhos") ?? new List<ShortcutGroup>(); public int Index { get; private set; } public HashSet<string> Running { get; private set; } = new HashSet<string>(); System.Windows.Threading.DispatcherTimer timer; int viewers;
    public ShortcutGroup Current => Groups.Count == 0 ? null : Groups[Math.Min(Math.Max(0, Index), Groups.Count - 1)];
    public ShortcutsService() { Apps.Ready += () => { if (Groups.Count == 0 && Apps.All.Count > 0) { Groups = Defaults(); if (Groups.Count > 0) Save(); } else Raise(); }; }
    static List<ShortcutGroup> Defaults() {
        ShortcutGroup g(string name, params string[] apps) => new ShortcutGroup { Name = name, Items = apps.Select(a => Apps.Find(a.Split('|'))).Where(a => a != null).GroupBy(a => a.Id).Select(a => Make(a.First())).Take(10).ToList() };
        const string files = "Explorador de Arquivos|File Explorer|Microsoft.Windows.Explorer", chrome = "Google Chrome", edge = "Microsoft Edge", term = "Terminal|Windows Terminal|Prompt de Comando|Command Prompt", code = "Visual Studio Code", store = "Bloco de Notas|Notepad";
        return new List<ShortcutGroup> {
            g("Favoritos", files, chrome, edge, "Firefox", term, code, "Obsidian", "Figma", "Spotify", store, "Calculadora|Calculator", "Configurações|Settings"), g("Desenvolvimento", term, code, "Cursor", "Visual Studio 2022|Visual Studio 2026", "Claude", "ChatGPT", "Codex", "GitHub Desktop", "Docker Desktop", "Android Studio", "Postman"),
            g("IA", "Claude", "ChatGPT", "Codex", "Copilot|Microsoft Copilot", "Cursor"), g("Design", "Figma", "Adobe Photoshop 2026|Adobe Photoshop 2025", "Adobe Illustrator 2026|Adobe Illustrator 2025", "CapCut", "Canva", "Paint", "Fotos|Photos"), g("Estudos", "Obsidian", "Notion", "OneNote", "Word", chrome, store),
            g("Comunicação", "WhatsApp", "Discord", "Slack", "Telegram|Telegram Desktop", "Microsoft Teams", "Zoom Workplace|Zoom", "Outlook|Outlook (new)|Mail|Email"), g("Entretenimento", "Spotify", "Apple Music", "Steam", "Netflix", "YouTube", "Xbox", "Discord", "VLC media player") }.Where(x => x.Items.Count > 0).ToList();
    }
    static ShortcutItem Make(InstalledApp a) => new ShortcutItem { Name = a.Name, Target = a.Target, Exe = a.Exe };
    void Save() { Store.SaveSoon(() => Groups, "atalhos"); Raise(); } public void Select(int i) { Index = i; Raise(); }
    public void Begin() { if (viewers++ == 0) { Poll(); timer = Ui.Every(3, Poll); } } public void End() { if (--viewers <= 0) { viewers = 0; timer?.Stop(); } }
    void Poll() => Task.Run(() => { try { var r = Apps.Running(); Ui.Post(() => { if (!r.SetEquals(Running)) { Running = r; Raise(); } }); } catch { } });
    public bool IsRunning(ShortcutItem i) { if (i.Kind != "app") return false; if (!string.IsNullOrEmpty(i.Exe)) { var e = Path.GetFileName(i.Exe).ToLowerInvariant(); return e != "explorer.exe" && e != "update.exe" && Running.Contains(e); } var n = i.Name.Replace(" ", "").ToLowerInvariant(); return Running.Any(r => r == n + ".exe" || r.StartsWith(n + ".")); }
    public ImageSource Icon(ShortcutItem i) => i.Kind == "link" ? null : Apps.Icon(i.Target, 96);
    public void Open(ShortcutItem i) { if (i.Kind == "link") { if (Shell.IsWebUrl(i.Target)) Shell.Open(i.Target); } else if (i.Target.StartsWith("shell:")) Shell.Open("explorer.exe", i.Target); else Shell.Open(i.Target); }
    public void OpenAll() { foreach (var i in Current?.Items.ToArray() ?? new ShortcutItem[0]) Open(i); }
    void Add(ShortcutItem i) { if (Groups.Count == 0) Groups.Add(new ShortcutGroup { Name = "Favoritos" }); if (Current.Items.Any(x => x.Target == i.Target)) return; Current.Items.Add(i); Save(); } public void Add(InstalledApp a) => Add(Make(a));
    public void Add(string path) { if (Shell.IsWebUrl(path)) { Add(new ShortcutItem { Kind = "link", Name = new Uri(path).Host, Target = path }); return; } bool dir = Directory.Exists(path); if (!dir && !File.Exists(path)) return; var ext = Path.GetExtension(path).ToLowerInvariant(); Add(new ShortcutItem { Kind = dir ? "folder" : ext == ".exe" || ext == ".lnk" ? "app" : "file", Name = dir ? Path.GetFileName(path.TrimEnd('\\')) : Path.GetFileNameWithoutExtension(path), Target = path, Exe = ext == ".exe" ? path : null }); }
    public bool Drop(IDataObject d) { if (d.GetData(DataFormats.FileDrop) is string[] f) { foreach (var x in f) Add(x); return true; } if (d.GetData(DataFormats.UnicodeText) is string t && Shell.IsWebUrl(t.Trim())) { Add(t.Trim()); return true; } return false; }
    public void Remove(ShortcutItem i) { Current.Items.Remove(i); Save(); } public void Move(ShortcutItem i, int d) { var l = Current.Items; int a = l.IndexOf(i), b = Math.Min(Math.Max(0, a + d), l.Count - 1); if (a < 0 || a == b) return; l.RemoveAt(a); l.Insert(b, i); Save(); }
    public void MoveTo(ShortcutItem i, ShortcutGroup g) { Current.Items.Remove(i); if (!g.Items.Any(x => x.Target == i.Target)) g.Items.Add(i); Save(); }
    public void AddGroup(string n) { Groups.Add(new ShortcutGroup { Name = n }); Index = Groups.Count - 1; Save(); } public void Rename(string n) { if (Current != null) { Current.Name = n; Save(); } } public void RemoveGroup() { if (Groups.Count < 2) return; Groups.Remove(Current); Index = Math.Max(0, Index - 1); Save(); }
}
