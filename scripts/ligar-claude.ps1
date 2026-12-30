# Liga (ou desliga, com -Desligar) os avisos do Claude Code no Orbe. Mexe só nos ganchos do Orbe e guarda uma cópia do arquivo antes.
param([switch]$Desligar)
$ErrorActionPreference = 'Stop'
$base = if ($env:CLAUDE_CONFIG_DIR) { $env:CLAUDE_CONFIG_DIR } else { Join-Path $env:USERPROFILE '.claude' }
$arquivo = Join-Path $base 'settings.json'
if (-not (Test-Path $base)) { Write-Host 'Não encontrei o Claude Code neste PC (pasta .claude).'; exit 1 }
$c = [pscustomobject]@{}
if (Test-Path $arquivo) {
    $texto = [IO.File]::ReadAllText($arquivo)
    if ($texto.Trim()) { try { $c = $texto | ConvertFrom-Json } catch { Write-Host "Não consegui ler $arquivo. Não mudei nada."; exit 1 } }
    Copy-Item $arquivo "$arquivo.antes-do-orbe-$(Get-Date -Format yyyyMMdd-HHmmss)"
}
$gancho = Join-Path $PSScriptRoot 'notch-claude-hook.ps1'
$comando = 'powershell -NoProfile -ExecutionPolicy Bypass -File "' + ($gancho -replace '\\', '/') + '"'
if (-not $c.PSObject.Properties['hooks']) { $c | Add-Member hooks ([pscustomobject]@{}) }
foreach ($evento in 'UserPromptSubmit', 'PreToolUse', 'Notification', 'Stop', 'SessionEnd') {
    $grupos = @()
    if ($c.hooks.PSObject.Properties[$evento]) {
        foreach ($g in @($c.hooks.$evento)) {
            $outros = @(@($g.hooks) | Where-Object { "$($_.command)" -notlike '*notch-claude-hook*' })
            if ($outros.Count -gt 0) { $g.hooks = $outros; $grupos += $g }
        }
        $c.hooks.PSObject.Properties.Remove($evento)
    }
    if (-not $Desligar) { $grupos += [pscustomobject]@{ hooks = @([pscustomobject]@{ type = 'command'; command = $comando; async = $true; timeout = 10 }) } }
    if ($grupos.Count -gt 0) { $c.hooks | Add-Member $evento @($grupos) }
}
if (@($c.hooks.PSObject.Properties).Count -eq 0) { $c.PSObject.Properties.Remove('hooks') }
[IO.File]::WriteAllText($arquivo, ($c | ConvertTo-Json -Depth 50), (New-Object Text.UTF8Encoding $false))
if ($Desligar) { Write-Host 'Desligado. O Claude Code não avisa mais o Orbe.' } else { Write-Host 'Pronto. Abra uma sessão nova do Claude Code e o Orbe mostra o que ele está fazendo.' }
