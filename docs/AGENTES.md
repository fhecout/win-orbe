# Ligar agentes ao Orbe

O Win Orbe escuta só dentro do seu PC, em `http://127.0.0.1:47821/event`. Ele mostra o que recebe e nunca executa nada que chega por ali. Pedidos vindos de sites são recusados.

## Claude Code

Em **Configurações > Privacidade > Agentes de IA**, clique em **Ligar** (ou abra `scripts\ligar-claude.cmd`). Isso acrescenta os ganchos do Orbe ao `settings.json` do Claude Code, preserva o que já existe e guarda uma cópia do arquivo antes. Para desfazer: `scripts\ligar-claude.cmd -Desligar`.

O que vai para o Orbe: o nome da ferramenta, o nome do arquivo, a descrição do comando, a pasta do projeto e o aviso de que ele precisa de você. O texto dos seus pedidos e o conteúdo dos arquivos não vão.

## Avisar quando um comando demorado terminar

```bat
scripts\orbe.cmd npm run build
```

O código de saída é o mesmo do comando, então dá para usar em outros scripts.

## Qualquer outra ferramenta

```bat
scripts\notch-event.cmd done "Build terminou" "Codex" "Minha loja"
```

Status: `running`, `processing`, `waiting`, `done`, `error` e `ended`. Pelo HTTP, mande um POST com `source`, `status`, `title` e, se quiser, `project`, `path`, `session` e `progress` (0 a 1).
