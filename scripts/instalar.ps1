# Copia o Win Orbe para a pasta do seu usuário, cria o atalho no menu Iniciar e abre. Não pede administrador.
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $raiz 'app\WinOrbe.exe'
if (-not (Test-Path $exe)) { Write-Host 'Não achei app\WinOrbe.exe. Abra o Compilar.cmd primeiro.'; exit 1 }
$net = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -ErrorAction SilentlyContinue).Release
if (-not $net -or $net -lt 528040) {
    Write-Host 'Seu Windows precisa do .NET Framework 4.8 (gratuito, da Microsoft). Vou abrir a página.'
    Start-Process 'https://dotnet.microsoft.com/download/dotnet-framework/net48'; exit 1
}
$destino = Join-Path $env:LOCALAPPDATA 'Programs\WinOrbe'
Get-Process WinOrbe -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$destino*" } | ForEach-Object { $_ | Stop-Process -Force; $_.WaitForExit(5000) | Out-Null }
New-Item -ItemType Directory -Force "$destino\scripts" | Out-Null
Copy-Item (Join-Path $raiz 'app\*') $destino -Force
Copy-Item (Join-Path $PSScriptRoot '*') "$destino\scripts" -Force
Get-ChildItem $destino -Recurse -File | Unblock-File
$s = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'Win Orbe.lnk'))
$s.TargetPath = "$destino\WinOrbe.exe"; $s.WorkingDirectory = $destino; $s.Description = 'O Orbe no topo da tela'; $s.Save()
Start-Process "$destino\WinOrbe.exe"
Write-Host 'Win Orbe instalado. Passe o mouse no topo da tela.'
