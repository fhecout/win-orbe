<p align="center"><img src="assets/orbe.png" alt="Orbe" width="140"></p>
<h1 align="center">Win Orbe</h1>
<p align="center"><b>O Orbe, agora no topo da tela do seu Windows.</b><br>Leve o cursor até o topo da tela e ele abre.</p>

A versão para Windows do [Mac Orbe](https://github.com/fhecout/mac-orbe): uma ilha no topo da tela com música, calendário, arquivos, timer, reuniões, notas, som, desempenho e rede. O aplicativo tem cerca de 1 MB e não instala nada junto.

> **Versão 0.3.0, primeiro teste.** Foi compilada e aberta num Windows simulado (Wine), e ainda não rodou num Windows de verdade. Veja [o que falta testar](#o-que-ainda-não-foi-testado).

[English](#english)

## Instalar

1. Baixe este projeto (**Code > Download ZIP** e extraia, ou `git clone`).
2. Abra o **Instalar.cmd**. Se o Windows mostrar um aviso azul, clique em **Mais informações > Executar assim mesmo**: o aplicativo não tem assinatura paga.
3. Passe o mouse no topo da tela.

Ele fica em `%LOCALAPPDATA%\Programs\WinOrbe` e não pede administrador. Para remover, abra o **Desinstalar.cmd**. Quando sai uma versão nova, o Orbe avisa e atualiza por dentro: clique em **Atualizar**, ou ligue **Configurações > Geral > Atualizar sozinho**.

### Em quais Windows funciona

| Windows | Situação |
|---|---|
| 11 e 10 (versão 1903 ou mais nova) | Tudo, sem instalar nada antes |
| 10 mais antigo | Precisa do [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48). Sem os controles de música antes da versão 1809 |
| 8.1 e 7 SP1 | Precisa do .NET Framework 4.8. Sem controles de música e espelho, e sem garantia |
| Vista, XP, 8.0 | Não funciona |

## O que ele faz

| Página | O que tem |
|---|---|
| **Início** | Player (Spotify, Apple Music, navegador), cartões de Claude, ChatGPT, WhatsApp e Discord, calendário e seus aplicativos |
| **Foco** | Timer, Pomodoro, processador, memória, bateria ou disco, agentes de código e notas |
| **Reunião** | Sua pauta em letra grande, com rolagem automática |
| **Arquivos** | Bandeja, histórico do que você copiou (desligado até você ligar) e espelho da câmera |
| **Som** | Volume de cada aplicativo, saída e microfone |
| **Desempenho** | O que está usando o processador e a memória |
| **Rede** | Quem está usando a internet, com ping e teste de velocidade |

Também tem: print da tela, uso dos planos do Claude Code, Codex, Antigravity e Grok, avisos de reunião, download, água e pausa, vários monitores, seis visuais do Orbe e um editor para mover, aumentar e adicionar widgets.

## Como usar

- **Abrir:** cursor no topo da tela. `Esc` fecha.
- **Fixar:** clique no alfinete, ou puxe a barra de cima para baixo.
- **Editar os widgets:** ícone de grade, ou **Configurações > Painel**.
- **Guardar um arquivo:** arraste até a ilha. O original não sai do lugar.
- **Mais opções:** clique direito na ilha ou no ícone perto do relógio.

`Ctrl+Alt+` **N** abre, **M** música, **C** calendário, **B** bandeja, **O** nova nota, **T** timer, **P** fixa. `Ctrl+Shift+S` tira print. Tudo muda em **Configurações > Atalhos**.

Para ligar o Claude Code e outros agentes, veja [docs/AGENTES.md](docs/AGENTES.md).

## Diferenças em relação ao Mac

- Não há notch no PC, então o Orbe desenha uma ilha preta no topo da tela. Ela some em tela cheia, e dá para afinar quando a janela está maximizada (**Configurações > Telas**).
- O calendário usa sozinho as contas do Windows e o Outlook clássico, quando está aberto, e aceita compromissos criados no próprio Orbe ("Dentista amanhã 15h30"). Agendas usadas só no navegador ou no Outlook novo não ficam disponíveis para outros programas no Windows; para elas existe a opção do link `.ics`.
- O volume por aplicativo vai até 100%.
- Os botões do Discord funcionam sem abrir a janela dele. Se o Orbe não encontrar o botão durante uma chamada, corta o microfone ou o som pelo Windows e devolve quando ela acaba.
- O WhatsApp e o Discord não mostram contador de mensagens: o Windows não informa isso a outros aplicativos.
- O modo de foco do Windows só é percebido quando a sua versão informa. Dá para escolher o modo à mão, ou com `winorbe://modo/trabalho`, `pessoal`, `naoperturbe` e `auto`.
- Medir a internet de cada aplicativo em KB/s pede autorização de administrador, só quando você clica.
- Os temas Vidro e Translúcido são transparentes, sem o desfoque do macOS.

## O que ainda não foi testado

No Windows simulado foram conferidos: abrir e fechar, páginas, timer, modo de edição, configurações e avisos dos agentes. Falta conferir num PC de verdade: música, som por aplicativo, dança no ritmo, câmera, print, arrastar arquivos, digitar nas notas, prateleira de aplicativos, rede por aplicativo, Discord, fones, mais de um monitor, telas com escala de 125% ou mais, e o instalador.

Achou um problema? **Configurações > Sobre > Copiar diagnóstico** e **Abrir o registro de erros**.

## Privacidade

Sem conta, sem servidor, sem telemetria. Os dados ficam em `%APPDATA%\WinOrbe`. As únicas conexões são: um calendário por link, se você colar um; a pergunta ao ChatGPT pelo Codex, se você escolher responder na ilha; pull requests no GitHub, se você cadastrar um repositório; o uso dos planos, consultado pelas próprias ferramentas que você ligar; a versão nova, que dá para desligar; e o ping e o teste de velocidade (Cloudflare), quando você clica.

## Compilar

Com o [.NET SDK 8](https://dotnet.microsoft.com/download) ou mais novo, abra o **Compilar.cmd** e depois o **Instalar.cmd**. É C# com WPF, sem pacotes que vão junto com o aplicativo.

```text
src/Core/       Janelas, estados, mouse, telas e preferências
src/Design/     Cores, ícones, animações e o Orbe (Orbe.cs)
src/Services/   Música, som, rede, calendário, agentes, arquivos
src/Views/      A ilha fechada e o painel aberto
src/Widgets/    Os widgets e as telas de Som, Desempenho e Rede
src/Settings/   Configurações
scripts/        Instalador e ganchos dos agentes
```

## Contribuições

- **[Felipe Couto](https://github.com/fhecout):** criador e dono do Orbe.
- **[Nicolas Almeida](https://github.com/AlmeidaSNicolas):** no Mac Orbe, os visuais e os modos do Orbe, a porcentagem de uso, o aviso de versão nova e a automação que publica cada versão.
- **[Lucas Canto](https://github.com/eulucaslim):** no Mac Orbe, a capa do álbum automática e o uso do Claude Code, Codex, Antigravity e Grok.

Licença [MIT](LICENSE). Ícones e marcas em [LICENSES.md](LICENSES.md).

## English

**Orbe, now at the top of your Windows screen.** The Windows version of [Mac Orbe](https://github.com/fhecout/mac-orbe): an island with music, calendar, files, timer, meeting notes, per-app volume, performance and network. About 1 MB, nothing else to install. The interface is in Portuguese.

Download the project and open **Instalar.cmd**. If SmartScreen shows up, click **More info > Run anyway** (the app is not signed). Works on Windows 11 and Windows 10 1903 or later. Older versions need .NET Framework 4.8 and lose some features. Version 0.3.0 is a first test: it was only run under Wine so far.
