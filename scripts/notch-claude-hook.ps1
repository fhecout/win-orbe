# Gancho do Claude Code. Manda para o Win Orbe (só neste PC) uma linha curta do que está acontecendo.
# Não envia o texto dos seus pedidos nem o conteúdo dos arquivos: só o nome da ferramenta e do arquivo.
. "$PSScriptRoot\evento.ps1"
try { $d = (New-Object IO.StreamReader([Console]::OpenStandardInput(), [Text.Encoding]::UTF8)).ReadToEnd() | ConvertFrom-Json } catch { exit 0 }
function Rotulo($f, $e) {
    $n = "$(@($e.file_path, $e.notebook_path, $e.path | Where-Object { $_ })[0])"; if ($n) { $n = ($n -split '[\\/]')[-1] }
    switch -Regex ($f) {
        '^(Edit|MultiEdit|Write|NotebookEdit)$' { if ($n) { return "Editando $n" }; return 'Editando arquivos' }
        '^Read$' { if ($n) { return "Lendo $n" }; return 'Lendo arquivos' }
        '^(Bash|PowerShell)$' { $t = "$($e.description)".Trim(); if ($t.Length -gt 70) { $t = $t.Substring(0, 70) }; if ($t) { return $t }; return 'Rodando um comando' }
        '^(Grep|Glob)$' { return 'Procurando no código' }
        '^(WebSearch|WebFetch)$' { return 'Pesquisando na web' }
        '^(Agent|Task)$' { return 'Delegando a um subagente' }
        '^mcp__' { return "Usando $(($f -split '__')[1])" }
    }
    if ($f) { "Usando $f" } else { 'Trabalhando' }
}
switch ($d.hook_event_name) {
    'UserPromptSubmit' { $s = 'running'; $t = 'Pensando' }
    'PreToolUse' { $s = 'running'; $t = Rotulo $d.tool_name $d.tool_input }
    'Notification' { $s = 'waiting'; $t = if ($d.message) { "$($d.message)" } else { 'Precisa de você.' } }
    'Stop' { $s = 'done'; $t = 'Terminou. Sua vez.' }
    'SessionEnd' { $s = 'ended'; $t = '' }
    default { exit 0 }
}
$pasta = "$($d.cwd)"; Enviar-Orbe @{ source = 'Claude Code'; status = $s; title = $t; project = ($pasta.TrimEnd('\', '/') -split '[\\/]')[-1]; path = $pasta; session = "$($d.session_id)" } | Out-Null
exit 0
