# Remove o Win Orbe. Suas preferências e notas só saem se você confirmar.
$destino = Join-Path $env:LOCALAPPDATA 'Programs\WinOrbe'
Get-Process WinOrbe -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$destino*" } | ForEach-Object { $_ | Stop-Process -Force; $_.WaitForExit(5000) | Out-Null }
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name WinOrbe -ErrorAction SilentlyContinue
Remove-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\WinOrbe' -Recurse -ErrorAction SilentlyContinue
Remove-Item 'HKCU:\Software\Classes\winorbe' -Recurse -ErrorAction SilentlyContinue
Remove-Item (Join-Path ([Environment]::GetFolderPath('Programs')) 'Win Orbe.lnk') -ErrorAction SilentlyContinue
if (Test-Path $destino) { Remove-Item $destino -Recurse -Force }
$dados = Join-Path $env:APPDATA 'WinOrbe'
if ((Test-Path $dados) -and (Read-Host 'Apagar também suas notas e preferências? (s/N)') -eq 's') { Remove-Item $dados -Recurse -Force }
Write-Host 'Win Orbe removido. Se você ligou o Claude Code, rode antes ou depois: scripts\ligar-claude.cmd -Desligar'
