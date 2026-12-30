<p align="center">
  <img src="docs/midia/capa.jpg" alt="Win Orbe" width="760">
</p>

<h1 align="center">Win Orbe</h1>

<p align="center">
  <b>Um bonequinho chamado Orbe mora no topo da tela do seu Windows.</b><br>
  Leve o cursor até o topo e ele abre.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Windows-10%20e%2011-0078D4" alt="Windows 10 e 11">
  <img src="https://img.shields.io/badge/C%23-WPF-512BD4" alt="C# e WPF">
  <img src="https://img.shields.io/badge/tamanho-1%20MB-FF5A4F" alt="Cerca de 1 MB">
  <img src="https://img.shields.io/badge/depend%C3%AAncias-nenhuma-2AC84D" alt="Sem dependências">
  <img src="https://img.shields.io/badge/licen%C3%A7a-MIT-FFC42A" alt="Licença MIT">
</p>

<p align="center">
  <a href="https://github.com/fhecout/win-orbe/releases/latest/download/Win-Orbe-Instalar.exe"><b>⬇️ Baixar para Windows (.exe)</b></a> ·
  <a href="https://github.com/fhecout/win-orbe/releases/latest/download/Win-Orbe.zip">Baixar em .zip</a>
</p>

<p align="center"><b>Português</b> · <a href="#english">English</a> · <a href="https://github.com/fhecout/mac-orbe">Versão para Mac</a></p>

![O Orbe abrindo no Windows](docs/midia/demo.gif)

▶️ [Assista ao vídeo de lançamento](docs/midia/win-orbe.mp4) (35 segundos, com som)

O Win Orbe é a versão para Windows do [Mac Orbe](https://github.com/fhecout/mac-orbe): uma ilha no topo da tela com música, agenda, Discord, arquivos, timer, notas, som, desempenho e rede. É grátis e o código é aberto. Mude, melhore e faça o seu próprio Orbe.

> **Versão nova, em teste.** Até agora o aplicativo só foi conferido em um Windows simulado. Veja [o que ainda falta testar](#o-que-ainda-falta-testar). As imagens desta página são animações do vídeo de lançamento, com dados de exemplo.

## Conteúdo

- [O que ele faz](#o-que-ele-faz)
- [Instalar](#instalar)
- [Como usar](#como-usar)
- [Mude com IA](#mude-com-ia)
- [Estrutura do projeto](#estrutura-do-projeto)
- [Ligue o seu agente de código](#ligue-o-seu-agente-de-código)
- [Privacidade](#privacidade)
- [Limites conhecidos](#limites-conhecidos)
- [Contribua](#contribua)

## O que ele faz

| Página | O que tem |
|---|---|
| **Início** | Player de música, cartões de Claude, ChatGPT, WhatsApp e Discord, agenda e uma prateleira com seus aplicativos |
| **Foco** | Timer, Pomodoro, processador, memória, bateria ou disco, agentes de código e notas |
| **Reunião** | Sua pauta em letra grande, com rolagem automática |
| **Arquivos** | Bandeja de arquivos, histórico do que você copiou (desligado até você ligar) e espelho da câmera |
| **Som** | Um volume para cada aplicativo, além da saída e do microfone |
| **Desempenho** | O que está usando o processador e a memória |
| **Rede** | Quem está usando a internet, com teste de ping e de velocidade |

| Música | Discord |
|---|---|
| ![Música](docs/midia/musica.jpg) | ![Discord](docs/midia/discord.jpg) |
| **Agenda** | **Reunião** |
| ![Agenda](docs/midia/agenda.jpg) | ![Reunião](docs/midia/reuniao.jpg) |
| **Som** | **Desempenho** |
| ![Som](docs/midia/som.jpg) | ![Desempenho](docs/midia/desempenho.jpg) |
| **Rede** | **E ainda tem mais** |
| ![Rede](docs/midia/rede.jpg) | ![Timer, arquivos, notas, visuais, print e atualização](docs/midia/mais.jpg) |

**E o Orbe?** Ele fica no canto da ilha. Pisca, segue o cursor com os olhos, dança quando toca música e comemora quando um agente de código termina. São seis visuais, e você escolhe a cor. Clique nele e ele pula.

**Alguns detalhes**

- **Música na ilha:** a capa do álbum e as barrinhas aparecem à esquerda enquanto toca. Funciona com Spotify, Apple Music, navegador e outros players que usam os controles do Windows.
- **Agenda sem configurar:** lê as contas do Windows e o Outlook clássico, quando está aberto. Você também escreve direto nela, como "Dentista amanhã 15h30", e recebe um aviso 5 minutos antes.
- **Discord sem abrir a janela:** mute o microfone ou desligue o áudio pela ilha.
- **Print fácil:** aperte `Ctrl+Shift+S`, arraste a área e cole com `Ctrl+V`.
- **Atualiza por dentro:** quando sai versão nova, clique em **Atualizar**. Se preferir, ligue **Atualizar sozinho**.
- **Do seu jeito:** mova, aumente e adicione widgets, crie páginas e escolha em quais monitores o Orbe aparece.
- **Avisos opcionais:** download terminado, água, pausa, reunião, fone conectado e pull request.
- **Limite dos planos:** quanto você já usou do Claude Code, Codex, Antigravity e Grok.

## Instalar

1. Baixe o **[Win-Orbe-Instalar.exe](https://github.com/fhecout/win-orbe/releases/latest/download/Win-Orbe-Instalar.exe)**.
2. Abra o arquivo. Ele instala e já abre o Orbe, sem pedir administrador.
3. Passe o mouse no topo da tela.

Se aparecer a tela azul "O Windows protegeu o computador", clique em **Mais informações > Executar assim mesmo**. Ela aparece porque o aplicativo não tem assinatura digital paga.

**Prefere o zip?** Baixe o [Win-Orbe.zip](https://github.com/fhecout/win-orbe/releases/latest/download/Win-Orbe.zip), extraia e abra o `Instalar.cmd`.

**Para remover:** Configurações do Windows > Aplicativos > Win Orbe > Desinstalar.

| Windows | Situação |
|---|---|
| 11 e 10 (versão 1903 ou mais nova) | Não precisa instalar nada antes |
| 10 mais antigo | Precisa do [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48). Sem os controles de música antes da versão 1809 |
| 8.1 e 7 SP1 | Precisa do .NET Framework 4.8. Sem controles de música e espelho, e sem garantia |
| 8.0, Vista e XP | Não funciona |

### Compilar pelo código

Você precisa do [.NET SDK 8](https://dotnet.microsoft.com/download) ou mais novo.

```bat
git clone https://github.com/fhecout/win-orbe.git
cd win-orbe
Compilar.cmd
Instalar.cmd
```

## Como usar

- **Abrir:** leve o cursor até o topo da tela. Tire o cursor e a ilha fecha. `Esc` também fecha.
- **Fixar:** clique no alfinete ou puxe a barra de cima para baixo.
- **Editar os widgets:** clique no ícone de grade, ou vá em **Configurações > Painel**.
- **Guardar um arquivo:** arraste até a ilha. O original não sai do lugar.
- **Mais opções:** clique com o botão direito na ilha ou no ícone perto do relógio.

| Atalho | Ação | Atalho | Ação |
|---|---|---|---|
| `Ctrl+Alt+N` | Abrir | `Ctrl+Alt+O` | Nova nota |
| `Ctrl+Alt+M` | Música | `Ctrl+Alt+T` | Timer |
| `Ctrl+Alt+C` | Agenda | `Ctrl+Alt+P` | Fixar |
| `Ctrl+Alt+B` | Bandeja | `Ctrl+Shift+S` | Print |

Todos podem ser trocados em **Configurações > Atalhos**.

## Mude com IA

Você não precisa saber C#. Baixe o projeto, abra a pasta em uma ferramenta de código com IA (Claude Code, Codex, Cursor ou outra) e cole um prompt.

**Comece por aqui**

```text
Este é o Win Orbe, um aplicativo para Windows em C# e WPF que vive no topo da tela.
Leia primeiro o README.md. Depois me explique em palavras simples como o projeto é organizado
e sugira três melhorias pequenas que eu possa fazer. Não altere nenhum arquivo ainda.
```

**Mude a aparência do Orbe**

```text
Em src/Design/Orbe.cs, deixe o Orbe [roxo, com três olhos e uma cartola pequena].
Mantenha a piscada, os olhos que seguem o cursor e o pulo ao clicar.
Compile com dotnet build src/WinOrbe.csproj -c Release e corrija os erros.
```

**Crie um widget**

```text
Crie um widget novo para o Win Orbe que [conte quantos copos de água eu bebi hoje].
Siga o padrão dos arquivos em src/Widgets. Sem bibliotecas externas, sem conta e sem rede.
Salve os dados localmente e compile com dotnet build src/WinOrbe.csproj -c Release.
```

## Estrutura do projeto

```text
src/Core/       Janelas, estados, mouse, telas, preferências e instalador
src/Design/     Cores, ícones, animações e o Orbe (Orbe.cs)
src/Services/   Música, som, rede, agenda, Discord, agentes, arquivos e atualização
src/Views/      A ilha fechada e o painel aberto
src/Widgets/    Os widgets e as telas de Som, Desempenho e Rede
src/Settings/   Configurações
scripts/        Instalação e ganchos dos agentes
app/            O programa já compilado
```

## Ligue o seu agente de código

Para o Claude Code, clique em **Ligar** em **Configurações > Privacidade > Agentes de IA**. O Orbe mostra o que ele está fazendo e avisa quando termina.

Para um comando demorado, coloque `scripts\orbe.cmd` na frente:

```bat
scripts\orbe.cmd npm run build
```

Qualquer outra ferramenta pode mandar avisos para o Orbe, que escuta só no seu PC. Veja [docs/AGENTES.md](docs/AGENTES.md).

## Privacidade

- Sem conta, sem servidor e sem telemetria.
- Seus dados ficam em `%APPDATA%\WinOrbe`.
- O histórico do que você copia vem desligado e ignora gerenciadores de senhas.
- Para dançar no ritmo, se você ligar, o Orbe ouve o som do PC só com o painel aberto. Nada é gravado.
- As conexões com a internet são só estas:
  - a consulta de versão nova no GitHub, que dá para desligar, e o download da atualização;
  - um calendário por link, se você colar um;
  - a sua pergunta ao ChatGPT, enviada pelo Codex, se você escolher responder na ilha;
  - a lista de pull requests do GitHub, se você cadastrar um repositório;
  - o uso dos planos, consultado pelas próprias ferramentas que você ligar;
  - o ping e o teste de velocidade (Cloudflare), só quando você clica.

## Limites conhecidos

- PC não tem notch, então o Orbe desenha uma ilha preta no topo da tela. Ela some em tela cheia.
- Agendas usadas só no navegador ou no Outlook novo não ficam disponíveis para outros programas no Windows. Para elas existe a opção do link `.ics`.
- Se o Orbe não encontrar o botão do Discord durante uma chamada, ele corta o microfone pelo Windows e devolve quando a chamada acaba. Nesse caso, os outros programas também ficam sem microfone.
- O WhatsApp e o Discord não mostram contador de mensagens.
- O volume por aplicativo vai até 100%.
- Medir a internet de cada aplicativo em KB/s pede autorização de administrador, só quando você clica.
- A interface está só em português.

### O que ainda falta testar

No Windows simulado foram conferidos: instalar, abrir e fechar, páginas, timer, edição do painel, configurações, avisos dos agentes e atualização por dentro.

Falta conferir em um PC de verdade: controles de música, agenda, Discord, som por aplicativo, dança no ritmo, câmera, print, arrastar arquivos, digitar nas notas, prateleira de aplicativos, rede por aplicativo, fones, mais de um monitor e telas com escala de 125% ou mais.

Testou? Conte nas [Issues](https://github.com/fhecout/win-orbe/issues) o que funcionou e o que não funcionou. Em **Configurações > Sobre** há um botão que copia o diagnóstico.

## Contribua

Faça um fork, crie uma branch, confira se o `Compilar.cmd` termina sem erros e abra um pull request com uma imagem ou um vídeo curto. Erros, ideias e Orbes diferentes são bem-vindos nas [Issues](https://github.com/fhecout/win-orbe/issues).

**Quem programou**

- **[Felipe Couto](https://github.com/fhecout):** criador e dono do Orbe.
- **[Nicolas Almeida](https://github.com/AlmeidaSNicolas):** no Mac Orbe, os visuais e os modos do Orbe, a porcentagem de uso, o aviso de versão nova e a automação que publica cada versão.
- **[Lucas Canto](https://github.com/eulucaslim):** no Mac Orbe, a capa do álbum automática e o uso do Claude Code, Codex, Antigravity e Grok.

## Licença

[MIT](LICENSE). Use, mude e compartilhe. Ícones e marcas em [LICENSES.md](LICENSES.md). O Win Orbe não tem ligação com a Microsoft nem com as marcas que aparecem nele.

---

# English

**A little guy named Orbe lives at the top of your Windows screen.** Move your cursor up there and he opens.

Win Orbe is the Windows version of [Mac Orbe](https://github.com/fhecout/mac-orbe): an island with music, calendar, Discord, files, timer, meeting notes, per-app volume, performance and network. It is free, open source, about 1 MB, and has nothing else to install on Windows 11 and Windows 10 (1903 or later). The interface is in Portuguese for now.

**Install**

1. Download **[Win-Orbe-Instalar.exe](https://github.com/fhecout/win-orbe/releases/latest/download/Win-Orbe-Instalar.exe)** and open it. It needs no administrator rights.
2. If SmartScreen appears, click **More info > Run anyway**. The app is not code-signed.
3. Move your mouse to the top of the screen.

Prefer a zip? Get [Win-Orbe.zip](https://github.com/fhecout/win-orbe/releases/latest/download/Win-Orbe.zip), extract it and open `Instalar.cmd`. To build it yourself, install the .NET SDK 8 and run `Compilar.cmd`.

**Privacy:** no account, no server, no telemetry. Your data stays in `%APPDATA%\WinOrbe`.

**Status:** this is an early version, checked so far only in a simulated Windows. Music, calendar, Discord, per-app volume and multi-monitor still need testing on real PCs. Please report what you find in [Issues](https://github.com/fhecout/win-orbe/issues). The images on this page are animations from the launch video, with sample data.
