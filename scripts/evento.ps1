# Função comum: manda um evento para o Win Orbe, só dentro deste PC (127.0.0.1). Nunca atrapalha quem chamou.
function Enviar-Orbe($corpo) {
    try {
        $porta = if ($env:NOTCH_PORT) { $env:NOTCH_PORT } else { '47821' }
        $json = [Text.Encoding]::UTF8.GetBytes(($corpo | ConvertTo-Json -Compress))
        $r = [Net.WebRequest]::Create("http://127.0.0.1:$porta/event")
        $r.Proxy = $null; $r.Method = 'POST'; $r.ContentType = 'application/json'; $r.Timeout = 1500; $r.ContentLength = $json.Length
        $s = $r.GetRequestStream(); $s.Write($json, 0, $json.Length); $s.Close(); $r.GetResponse().Close(); return $true
    } catch { return $false }
}
