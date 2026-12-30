using System.Windows.Media.Imaging;

namespace WinOrbe;

sealed class TrayWidget : View {
    readonly FileService f = App.Files; readonly WidgetSize size; int pulse; string key; static readonly double[] Tilt = { -3, 2, -1.5, 3, -2 };
    public TrayWidget(WidgetSize s) { size = s; pulse = f.DropPulse; Watch(f); Background = Brushes.Transparent; }
    protected override void Refresh() {
        var k = string.Join(",", f.Items.Select(i => i.Id + i.Available)) + f.Working; bool drop = pulse != f.DropPulse; pulse = f.DropPulse; if (k == key) return; key = k;
        var head = U.H(6, U.Title("Bandeja"), f.Items.Count == 0 ? null : U.Card(U.Micro(f.Items.Count.ToString()), 7, C.White(0.12).B(), 6, 1).MidY(), f.Working == null ? null : U.Micro(f.Working, C.Blue), U.Space(), f.Items.Count == 0 ? U.Gap(1, 22) : new Pill("Limpar", f.Clear));
        FrameworkElement body = Blocks.Empty("tray.and.arrow.down", "Arraste arquivos, links ou textos até a ilha.");
        if (f.Items.Count > 0) { var row = U.H(6); int n = 0; foreach (var i in f.Items) row.Children.Add(Tile(i, n++, drop)); var s = U.Scroll(row, true); s.PreviewMouseWheel += (a, e) => { s.ScrollToHorizontalOffset(s.HorizontalOffset - e.Delta); e.Handled = true; }; body = s; }
        Fill(U.V(8, head, body.Grow()));
    }
    FrameworkElement Tile(TrayItem i, int n, bool drop) {
        bool ok = i.Available; FrameworkElement pic = i.IsFile ? new Border { Width = 46, Height = 46 } : U.Card(new Ico(i.Kind == "link" ? "link" : "text.alignleft", 18, C.Text2), 10, C.White(0.08).B()).Sized(46, 46);
        if (i.IsFile) { var b = (Border)pic; Task.Run(() => Apps.Icon(ok ? i.Value : null, 96, true)).ContinueWith(t => Ui.Post(() => b.Child = t.Result != null ? U.Pic(t.Result, 46) : (UIElement)new Ico("doc.fill", 24, C.Text3))); }
        var turn = new RotateTransform(Tilt[n % 5]); var sc = new ScaleTransform(1, 1); pic.RenderTransformOrigin = new Point(0.5, 0.5); pic.RenderTransform = new TransformGroup { Children = { turn, sc } }; pic.HorizontalAlignment = HorizontalAlignment.Center;
        var spin = new Spring(Tilt[n % 5], v => turn.Angle = v); var grow = new Spring(1, v => sc.ScaleX = sc.ScaleY = v);
        if (drop && n == 0 && !Motion.Still) { grow.Snap(0.5); grow.To(1, 0.4, 0.5); }
        var t2 = U.V(3, pic, U.Micro(ok ? i.Name : "Indisponível", ok ? C.Text2 : C.Red).Middle()); t2.Width = 66; t2.Background = Brushes.Transparent; t2.Tip(i.IsFile ? i.Value : i.Value.Length > 300 ? i.Value.Substring(0, 300) : i.Value); t2.Cursor = Cursors.Hand;
        t2.MouseEnter += (s, e) => { spin.To(0, 0.25, 0.7); grow.To(1.08, 0.25, 0.7); }; t2.MouseLeave += (s, e) => { spin.To(Tilt[n % 5], 0.25, 0.7); grow.To(1, 0.25, 0.7); };
        Point? from = null; t2.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) { from = null; f.Open(i); } else from = e.GetPosition(t2); e.Handled = true; }; t2.MouseLeftButtonUp += (s, e) => { from = null; e.Handled = true; };
        t2.MouseMove += (s, e) => { if (from == null || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(t2) - from.Value).Length < 5) return; from = null; if (!ok) return; App.Manager.MenuHold++; Island.DraggingOut = true; try { DragDrop.DoDragDrop(t2, FileService.Data(i), DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link); } catch (Exception x) { Log.Error("arrastar", x); } finally { Island.DraggingOut = false; App.Manager.MenuHold = Math.Max(0, App.Manager.MenuHold - 1); } };
        t2.ContextMenu = U.Menu(U.Item(i.Kind == "text" ? "Copiar" : "Abrir", () => f.Open(i), false, ok), i.IsFile ? U.Item("Mostrar na pasta", () => Shell.Reveal(i.Value), false, ok) : null, i.IsFile ? U.Item("Copiar arquivo", () => Copy.Set(FileService.Data(i)), false, ok) : null, i.Kind != "text" ? U.Item(i.IsFile ? "Copiar caminho" : "Copiar link", () => Copy.Text(i.Value)) : null,
            i.IsFile && ok ? "-" : null, FileService.IsImage(i) ? U.Item("Diminuir imagem", () => f.Shrink(i)) : null, i.IsFile && ok ? U.Item("Criar zip", () => f.Zip(i)) : null, "-", U.Item("Remover da bandeja", () => f.Remove(i))); return t2;
    }
}

sealed class ClipboardWidget : View {
    readonly ClipboardService c = App.Copied; readonly TextBox query = new TextBox(); readonly Flex list = U.V(1); readonly Grid field; ScrollViewer scroll; bool stars; string mode, copied;
    public ClipboardWidget(WidgetSize s) { Watch(c, App.Settings); field = U.Field(query, "Buscar"); query.TextChanged += (a, e) => Rows(); }
    IconButton star, pause;
    protected override void Refresh() {
        if (!App.Settings.ClipboardEnabled) { mode = null; Fill(Blocks.Empty("doc.on.clipboard", "Histórico local do que você copia. Senhas e conteúdo confidencial são ignorados.", "Ativar histórico", () => App.Settings.ClipboardEnabled = true)); return; }
        if (mode == null) {
            mode = "on"; if (field.Parent is Border old) old.Child = null; if (scroll != null) scroll.Content = null; star = new IconButton("star.fill", 10, () => { stars = !stars; Refresh(); }, "Só os favoritos", 22); pause = new IconButton("pause.fill", 10, () => App.Settings.ClipboardPaused = !App.Settings.ClipboardPaused, "Pausar", 22); scroll = U.Scroll(list);
            Fill(U.V(6, U.H(4, U.Card(U.H(5, new Ico("magnifyingglass", 9, C.Text3), field.Grow()), 11, C.White(0.08).B(), 8).Sized(-1, 22).Grow(), star, pause, new IconButton("trash", 10, c.Clear, "Limpar (os favoritos ficam)", 22)), scroll.Grow()));
        }
        star.Active = stars; star.Tint = stars ? C.Yellow : C.Text; bool p = App.Settings.ClipboardPaused; pause.Symbol = p ? "play.fill" : "pause.fill"; pause.Tint = p ? C.Orange : C.Text; pause.Tip(p ? "Voltar a guardar" : "Pausar"); Rows();
    }
    void Rows() {
        var q = query.Text.Trim(); var l = c.Items.Where(i => (!stars || i.Pinned) && (q.Length == 0 || i.Text.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0 || (i.App ?? "").IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)).OrderByDescending(i => i.Pinned).Take(60).ToList(); list.Children.Clear();
        if (l.Count == 0) { list.Children.Add(U.Caption(q.Length > 0 || stars ? "Nada encontrado." : "Copie algo e aparece aqui.", C.Text3).Middle().Pad(0, 24)); return; } foreach (var i in l) list.Children.Add(Row(i));
    }
    UIElement Row(ClipItem i) {
        string text = i.Kind == "image" ? i.Text.Split('#')[0] : i.Kind == "file" ? string.Join(", ", i.Text.Split('\n').Select(Path.GetFileName)) : i.Text.Trim().Split('\n')[0]; if (text.Length > 200) text = text.Substring(0, 200); bool done = copied == i.Id;
        FrameworkElement mark = done ? new Ico("checkmark", 10, C.Green) : new Ico(i.Kind switch { "link" => "link", "code" => "terminal.fill", "image" => "photo", "file" => "doc.fill", _ => "text.alignleft" }, 10, C.Text2); if (!done && i.Kind == "image") try { mark = U.RoundPic(ClipboardService.Load(i, 40), 18, 4); } catch { }
        var label = U.Caption(text, C.Text); if (i.Kind == "code") label.FontFamily = F.Mono; var app = U.Micro(i.App, C.Text3); app.MaxWidth = 80;
        var x = U.H(0, new IconButton("star.fill", 9, () => c.TogglePin(i), i.Pinned ? "Tirar dos favoritos" : "Favoritar", 20, i.Pinned ? C.Yellow : C.Text2), new IconButton("xmark", 9, () => c.Remove(i), "Remover", 20, C.Text2)).Show(false); var pin = i.Pinned ? new Ico("star.fill", 8, C.Yellow) : null;
        var b = U.Card(U.H(6, mark.Sized(18, -1), label.Grow(), app, pin, x), 6, Brushes.Transparent, 5).Sized(-1, 24); b.MouseEnter += (s, e) => { b.Background = C.White(0.08).B(); x.Show(true); app.Show(false); pin?.Show(false); }; b.MouseLeave += (s, e) => { b.Background = Brushes.Transparent; x.Show(false); app.Show(true); pin?.Show(true); };
        return b.OnTap(() => { c.Copy(i); copied = i.Id; Rows(); Ui.After(0.9, () => { if (copied == i.Id) { copied = null; Rows(); } }); });
    }
}

sealed class MirrorWidget : View {
    readonly CameraService c = App.Camera; string key; Border pic; public MirrorWidget() { Watch(c); }
    protected override void Hidden() { if (!App.Manager.IsOpen || !IsVisible) c.Stop(); }
    protected override void Refresh() {
        var k = c.Running + "|" + c.Starting + "|" + c.Error + "|" + c.Devices.Count + (c.Image != null) + App.Settings.Raw("mirror", true) + App.Settings.Raw("mirrorBig", false); if (k == key) return; key = k; if (c.Error != null && !c.Running) { Fill(Blocks.Empty("video.slash", c.Error, "Tentar de novo", c.Start)); return; }
        if (!c.Running) { Fill(c.Starting ? Blocks.Empty("web.camera", "Abrindo a câmera…") : Blocks.Empty("web.camera", "Espelho", "Ligar", c.Start)); return; }
        bool flip = App.Settings.Raw("mirror", true), big = App.Settings.Raw("mirrorBig", false); pic = new Border { CornerRadius = new CornerRadius(12), Background = c.Image == null ? (Brush)Brushes.Black : new ImageBrush(c.Image) { Stretch = Stretch.UniformToFill, RelativeTransform = new ScaleTransform(flip ? -1 : 1, 1, 0.5, 0.5) }, Margin = new Thickness(big ? -Sp.CardPadding : 0) }; if (big) pic.CornerRadius = new CornerRadius(Sp.CardRadius); if (!big) pic.Width = double.NaN;
        var chip = U.Card(U.H(4, new PulseDot(C.Green, 5), U.Micro("Câmera ativa", Colors.White)), 8, C.Black(0.55).B(), 7, 2).Left().Top().Pad(5, 5, 0, 0); var bar = U.Card(U.H(1, new IconButton("arrow.left.and.line.vertical.and.arrow.right", 9, () => { App.Settings.SetRaw("mirror", !flip); Refresh(); }, "Espelhar", 20), c.Devices.Count < 2 ? null : Cam(), new IconButton(big ? "minus" : "plus", 9, () => { App.Settings.SetRaw("mirrorBig", !big); Refresh(); }, big ? "Diminuir" : "Aumentar", 20), new IconButton("stop.fill", 9, c.Stop, "Desligar", 20)), 11, C.Black(0.55).B(), 2, 1).Center().Bottom().Pad(0, 0, 0, 5); Fill(pic, chip, bar);
    }
    IconButton Cam() { IconButton b = null; b = new IconButton("camera.rotate", 9, () => { App.Manager.Active?.TakeFocus(); U.Menu(c.Devices.Select(d => (object)U.Item(d.Name, () => c.Chosen = d.Id, c.Chosen == d.Id)).ToArray()).Popup(b); }, "Trocar de câmera", 20); return b; }
}

/// Atalhos: os ícones crescem perto do cursor, como numa barra de aplicativos.
sealed class DockWidget : View {
    readonly ShortcutsService s = App.Shortcuts; readonly WidgetSize size; string key; public DockWidget(WidgetSize z) { size = z; Watch(s, App.Settings); AllowDrop = true; Background = Brushes.Transparent; DragOver += Over; DragEnter += Over; Drop += (a, e) => { if (e.Data.GetDataPresent(WidgetHost.Format)) return; if (s.Drop(e.Data)) e.Handled = true; }; }
    void Over(object o, DragEventArgs e) { if (e.Data.GetDataPresent(WidgetHost.Format) || !FileService.Accepts(e.Data)) return; e.Effects = DragDropEffects.Link & e.AllowedEffects; if (e.Effects == 0) e.Effects = DragDropEffects.Copy & e.AllowedEffects; e.Handled = true; }
    protected override void Shown() => s.Begin(); protected override void Hidden() => s.End();
    protected override void Refresh() {
        var cur = s.Current; var k = string.Join(",", s.Groups.Select(g => g.Id + g.Name)) + "|" + cur?.Id + string.Join(",", cur?.Items.Select(i => i.Id) ?? new string[0]) + App.Settings.DockMagnification + Apps.All.Count + Apps.Scanned; if (k != key) { key = k; Build(cur); } dock?.Update();
    }
    Dock dock;
    void Build(ShortcutGroup cur) {
        dock = null; if (cur == null) { Fill(Blocks.Empty("square.grid.2x2", Apps.Scanned ? "Nenhum aplicativo encontrado." : "Procurando seus aplicativos…")); return; } var tabs = U.H(2); int n = 0;
        foreach (var g in s.Groups) { int i = n++; bool sel = g == cur; var p = new Press(U.Label(g.Name, sel ? Colors.White : C.Text2), () => s.Select(i), 0.95) { Height = 20, CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 0, 8, 0), Background = C.White(sel ? 0.16 : 0.001).B() }; tabs.Children.Add(p); }
        var scroll = U.Scroll(tabs, true); scroll.PreviewMouseWheel += (a, e) => { scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - e.Delta); e.Handled = true; }; IconButton more = null; more = new IconButton("ellipsis", 11, () => { App.Manager.Active?.TakeFocus(); Menu().Popup(more); }, "Opções dos atalhos", 20);
        dock = new Dock(s, cur); Fill(U.V(4, U.H(4, scroll.Grow(), more).Sized(-1, 20), cur.Items.Count == 0 ? Blocks.Connect(null, "plus.app", "Grupo vazio", "Arraste um aplicativo, pasta ou link até aqui").Grow() : ((FrameworkElement)dock).Grow()));
    }
    ContextMenu Menu() => U.Menu(U.Item("Abrir todos", s.OpenAll, false, s.Current?.Items.Count > 0), U.Item("Adicionar aplicativo…", () => Dialogs.PickApp(s.Add)), U.Item("Adicionar pasta…", () => Dialogs.Folder(s.Add)), U.Item("Adicionar arquivo…", () => Dialogs.File(s.Add)), U.Item("Adicionar link…", () => Dialogs.Ask("Adicionar link", "Cole o endereço do site.", new[] { "https://" }, v => s.Add(v[0].Contains("://") ? v[0] : "https://" + v[0]))), "-",
        U.Item("Ícones crescem perto do cursor", () => App.Settings.DockMagnification = !App.Settings.DockMagnification, App.Settings.DockMagnification), "-", U.Item("Novo grupo…", () => Dialogs.Ask("Novo grupo", null, new[] { "Nome do grupo" }, v => s.AddGroup(v[0]))), U.Item("Renomear este grupo…", () => Dialogs.Ask("Renomear grupo", null, new[] { "Nome do grupo" }, v => s.Rename(v[0]))), U.Item("Remover este grupo", s.RemoveGroup, false, s.Groups.Count > 1));

    sealed class Dock : Canvas {
        const double Base = 32, Gap = 9, Boost = 0.42; readonly ShortcutsService s; readonly ShortcutGroup g; readonly List<Cell> cells = new List<Cell>(); readonly Border bubble = new Border { CornerRadius = new CornerRadius(7), Background = C.Rgb(0x3A3A3C).B(), Padding = new Thickness(7, 2, 7, 3), IsHitTestVisible = false, Visibility = Visibility.Collapsed }; readonly TextBlock name = U.Micro("", Colors.White, 1.05);
        sealed class Cell { public ShortcutItem Item; public FrameworkElement View; public ScaleTransform Scale = new ScaleTransform(1, 1); public TranslateTransform Up = new TranslateTransform(); public Spring Size, Jump; public Border Dot; public double X; }
        public Dock(ShortcutsService s, ShortcutGroup g) {
            this.s = s; this.g = g; Background = Brushes.Transparent; ClipToBounds = false; bubble.Child = name; Children.Add(bubble); SetZIndex(bubble, 9);
            foreach (var i in g.Items) {
                var icon = s.Icon(i); var v = new Grid { Width = Base, Height = Base, Background = Brushes.Transparent, Cursor = Cursors.Hand, RenderTransformOrigin = new Point(0.5, 1) }; v.Children.Add(icon != null ? U.Pic(icon, Base) : (UIElement)U.Card(new Ico(i.Kind == "link" ? "globe" : "app.dashed", 15, C.Text2), 8, C.White(0.1).B())); var c = new Cell { Item = i, View = v }; v.RenderTransform = new TransformGroup { Children = { c.Scale, c.Up } };
                c.Size = new Spring(1, z => { c.Scale.ScaleX = c.Scale.ScaleY = z; Lay(); }); c.Jump = new Spring(0, z => c.Up.Y = z); c.Dot = new Border { Width = 3.5, Height = 3.5, CornerRadius = new CornerRadius(2), Background = C.White(0.75).B(), IsHitTestVisible = false }; System.Windows.Automation.AutomationProperties.SetName(v, i.Name);
                v.MouseEnter += (a, e) => { name.Text = i.Name; bubble.Show(true); Tag = c; Lay(); }; v.MouseLeave += (a, e) => { if (Tag == c) { Tag = null; bubble.Show(false); } }; v.OnTap(() => { if (!Motion.Still) { c.Jump.To(-11, 0.16, 0.9); Ui.After(0.14, () => c.Jump.To(0, 0.3, 0.45)); } s.Open(i); }); v.ContextMenu = Menu(i); Children.Add(v); Children.Add(c.Dot); cells.Add(c);
            }
            SizeChanged += (a, e) => Lay(); MouseMove += (a, e) => Near(e.GetPosition(this).X); MouseLeave += (a, e) => Near(null); Update();
        }
        ContextMenu Menu(ShortcutItem i) => U.Menu(U.Item("Abrir", () => s.Open(i)), i.Target.Contains(":\\") ? U.Item("Mostrar na pasta", () => Shell.Reveal(i.Target)) : null, "-", U.Item("Mover para a esquerda", () => s.Move(i, -1)), U.Item("Mover para a direita", () => s.Move(i, 1)), s.Groups.Count > 1 ? U.Sub("Mover para", s.Groups.Where(x => x != g).Select(x => U.Item(x.Name, () => s.MoveTo(i, x)))) : null, "-", U.Item("Remover", () => s.Remove(i)));
        double Fit => cells.Count == 0 ? 1 : Math.Min(1, Math.Max(0.5, ActualWidth / (cells.Count * (Base + Gap) - Gap + Base * Boost)));
        void Near(double? x) { double slot = (Base + Gap) * Fit, w = cells.Count * slot, x0 = (ActualWidth - w) / 2; for (int i = 0; i < cells.Count; i++) { double z = 1; if (x is double p && App.Settings.DockMagnification && !Motion.Still) { double d = p - (x0 + (i + 0.5) * slot), sg = slot * 1.25; z = 1 + Boost * Math.Exp(-d * d / (2 * sg * sg)); } cells[i].Size.To(z * Fit, 0.16, 0.86); } }
        bool sized; void Lay() {
            if (ActualWidth <= 0) return; if (!sized) { sized = true; foreach (var c in cells) c.Size.Snap(Fit); } double gap = Gap * Fit, total = cells.Sum(c => Base * c.Size.Value) + Math.Max(0, cells.Count - 1) * gap, x = (ActualWidth - total) / 2, bottom = ActualHeight - 8;
            foreach (var c in cells) { double w = Base * c.Size.Value; c.X = x + w / 2; SetLeft(c.View, c.X - Base / 2); SetTop(c.View, bottom - Base); SetLeft(c.Dot, c.X - 1.75); SetTop(c.Dot, bottom + 3); x += w + gap; }
            if (Tag is Cell h) { bubble.Measure(new Size(300, 40)); SetLeft(bubble, Math.Max(0, Math.Min(ActualWidth - bubble.DesiredSize.Width, h.X - bubble.DesiredSize.Width / 2))); SetTop(bubble, bottom - Base * h.Size.Value - bubble.DesiredSize.Height - 3); }
        }
        public void Update() { foreach (var c in cells) c.Dot.Visibility = s.IsRunning(c.Item) ? Visibility.Visible : Visibility.Hidden; }
    }
}
