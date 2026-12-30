using System.Diagnostics;
using Microsoft.Win32;

namespace WinOrbe;

/// O mesmo programa, com o nome Win-Orbe-Instalar.exe, se instala sozinho na pasta do usuário. Não pede administrador.
static class Installer {
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\WinOrbe"; static string Home => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "WinOrbe");
    public static bool Wanted => Path.GetFileName(Paths.Exe).StartsWith("Win-Orbe-Instalar", StringComparison.OrdinalIgnoreCase);
    public static int Run() {
        try {
            if (Net() < 528040) { MessageBox.Show("Seu Windows precisa do .NET Framework 4.8, gratuito, da Microsoft. Vou abrir a página.", "Win Orbe"); Shell.Open("https://dotnet.microsoft.com/download/dotnet-framework/net48"); return 1; }
            var exe = Path.Combine(Home, "WinOrbe.exe"); foreach (var p in Process.GetProcessesByName("WinOrbe")) using (p) try { if (string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(5000); } } catch { }
            Paths.Folder(Path.Combine(Home, "scripts")); File.WriteAllBytes(exe, File.ReadAllBytes(Paths.Exe)); var a = typeof(Installer).Assembly;
            foreach (var n in a.GetManifestResourceNames()) if (n.StartsWith("instalar/")) using (var s = a.GetManifestResourceStream(n)) using (var f = File.Create(Path.Combine(Home, n.Substring(9).Replace('/', Path.DirectorySeparatorChar)))) s.CopyTo(f);
            try { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); dynamic l = sh.CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Win Orbe.lnk")); l.TargetPath = exe; l.WorkingDirectory = Home; l.Description = "O Orbe no topo da tela"; l.Save(); } catch (Exception e) { Log.Error("atalho", e); }
            Register(true); Shell.Open(exe); return 0;
        } catch (Exception e) { Log.Error("instalar", e); MessageBox.Show("Não consegui instalar o Win Orbe.\n\n" + e.Message, "Win Orbe"); return 1; }
    }
    static int Net() { using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full")) return k?.GetValue("Release") as int? ?? 0; }
    /// Aparece em Configurações > Aplicativos, com a versão certa, e dá para desinstalar por lá.
    public static void Register(bool create) {
        try {
            if (!create && !string.Equals(Path.GetDirectoryName(Paths.Exe), Home, StringComparison.OrdinalIgnoreCase)) return;
            using (var k = Registry.CurrentUser.CreateSubKey(Key)) {
                k.SetValue("DisplayName", "Win Orbe"); k.SetValue("DisplayVersion", UpdateService.Current); k.SetValue("Publisher", "Felipe Couto"); k.SetValue("DisplayIcon", Path.Combine(Home, "WinOrbe.exe")); k.SetValue("InstallLocation", Home); k.SetValue("URLInfoAbout", "https://github.com/" + UpdateService.Repo);
                k.SetValue("UninstallString", "powershell.exe -NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(Home, "scripts", "desinstalar.ps1") + "\""); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1); k.SetValue("EstimatedSize", 1000);
            }
        } catch (Exception e) { Log.Error("lista de aplicativos instalados", e); }
    }
}
