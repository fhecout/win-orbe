# orbe <comando> : roda o comando e o Orbe avisa quando terminar. O código de saída é o mesmo do comando.
. "$PSScriptRoot\evento.ps1"
if ($args.Count -eq 0) { Write-Host 'Uso: orbe npm run build'; exit 2 }
$texto = ($args -join ' '); if ($texto.Length -gt 60) { $texto = $texto.Substring(0, 59) + '…' }
$base = @{ source = 'Terminal'; project = (Split-Path (Get-Location) -Leaf); path = (Get-Location).Path; session = "orbe-$PID" }
Enviar-Orbe ($base + @{ status = 'running'; title = $texto }) | Out-Null
$inicio = Get-Date; $global:LASTEXITCODE = 0; $codigo = 0
$cmd = $args[0]; $resto = @($args | Select-Object -Skip 1)
try { & $cmd @resto; $codigo = $global:LASTEXITCODE; if ($null -eq $codigo) { $codigo = 0 } } catch { [Console]::Error.WriteLine($_.Exception.Message); $codigo = 1 }
$t = (Get-Date) - $inicio
$tempo = if ($t.TotalHours -ge 1) { '{0}h {1}min' -f [int][Math]::Floor($t.TotalHours), $t.Minutes } elseif ($t.TotalMinutes -ge 1) { '{0}min {1}s' -f $t.Minutes, $t.Seconds } else { '{0}s' -f [int]$t.TotalSeconds }
if ($codigo -eq 0) { Enviar-Orbe ($base + @{ status = 'done'; title = "Terminou em ${tempo}: $texto" }) | Out-Null }
else { Enviar-Orbe ($base + @{ status = 'error'; title = "Falhou (código $codigo) depois de ${tempo}: $texto" }) | Out-Null }
exit $codigo
