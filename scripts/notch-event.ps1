# notch-event <status> <título> [origem] [projeto]   status: running, processing, waiting, done, error
param([string]$status = 'done', [string]$titulo = '', [string]$origem = 'Terminal', [string]$projeto = '')
. "$PSScriptRoot\evento.ps1"
if (-not (Enviar-Orbe @{ status = $status; title = $titulo; source = $origem; project = $projeto })) { [Console]::Error.WriteLine('O Win Orbe não está aberto ou não está recebendo agentes (Configurações > Privacidade).'); exit 1 }
