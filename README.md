<div align="center">
  <img src="assets/banner.png" alt="GlowBar" width="520" />

  <p>
    <a href="https://github.com/luanwolf/GlowBar/releases/latest"><img alt="Versão" src="https://img.shields.io/github/v/release/luanwolf/GlowBar?label=vers%C3%A3o&color=6A3DF0&style=flat-square" /></a>
    <img alt="Plataforma" src="https://img.shields.io/badge/Windows-11-0078D4?style=flat-square&logo=windows&logoColor=white" />
    <img alt="C#" src="https://img.shields.io/badge/C%23-WinForms-512BD4?style=flat-square&logo=dotnet&logoColor=white" />
    <img alt="Tamanho" src="https://img.shields.io/badge/tamanho-~250%20KB-2b3140?style=flat-square" />
    <a href="LICENSE"><img alt="Licença" src="https://img.shields.io/badge/licença-MIT-2b3140?style=flat-square" /></a>
  </p>
</div>

O GlowBar mostra um aviso no estilo do Windows 11 quando você aperta Caps Lock, Num Lock, Scroll Lock ou as teclas
de volume, quando o modo avião liga ou desliga e quando o brilho da tela muda. Ele também põe a música que está
tocando dentro da barra de tarefas, com capa e play/pausa. Um clique nela abre um mini player com progresso, voltar,
avançar, repetir e aleatório.

Funciona com Spotify, YouTube e outros sites no navegador, e com qualquer app que aparece no controle de mídia do Windows
(aquele que surge junto do volume).

Feito por **Heyash**.

## Começando

1. Baixe o `GlowBar.zip` na [página de releases](https://github.com/luanwolf/GlowBar/releases/latest).
2. Extraia e abra o `GlowBar.exe`. Não precisa de administrador.
3. Ele se instala sozinho em `%LOCALAPPDATA%\Programs\GlowBar`, cria o atalho no Menu Iniciar e abre as configurações.
   Pronto: o ícone fica na área de notificação e o app abre junto com o Windows.

> [!TIP]
> Da versão 2.2 em diante, o GlowBar se atualiza sozinho pela última release daqui do GitHub e mantém as suas
> configurações. Vindo de uma versão mais antiga, feche o GlowBar (_Sair_ no ícone da área de notificação) e abra o
> `GlowBar.exe` novo uma vez.

O [manual com imagens](MANUAL.md) mostra onde clicar para ligar o Spotify e instalar a extensão do navegador.

## O que dá pra fazer

### Avisos na tela

| Aviso | Detalhe |
| --- | --- |
| Caps Lock, Num Lock e Scroll Lock | Mostra a tecla, se ligou ou desligou e um interruptor que desliza até o novo estado |
| Volume | Substitui o aviso de volume do Windows: ícone, porcentagem e barra. Mudo também aparece |
| Modo avião | Avisa quando o modo avião liga ou desliga, com o mesmo interruptor das teclas |
| Brilho | Mostra o nível quando o brilho da tela muda. Só em notebook: o Windows não controla o brilho de monitor externo |
| Testar | O botão _Testar_ de cada aviso mostra como ele fica, sem precisar apertar a tecla ou ligar o modo avião |
| Roda do mouse | Girar a roda em cima do widget ou do player muda o volume, de 2 em 2% |
| Posição | Escolha um dos 9 pontos da tela (cantos, bordas ou centro) |
| Duração | De 1 a 5 segundos. Os avisos deixam o clique passar, então não atrapalham o que está embaixo |

### Música na barra de tarefas

| Parte | Detalhe |
| --- | --- |
| Widget | Capa, título, artista, play/pausa e lista de músicas dentro da barra, perto do Iniciar ou perto do relógio. Título ou artista grande demais corre devagar, como um letreiro |
| Player | Clique no widget: capa, progresso, voltar, play/pausa, avançar, repetir e aleatório. Fica aberto enquanto o mouse está em cima |
| Teclas de mídia | Play, pausa, avançar e voltar do teclado abrem o player por alguns segundos |
| Troca de música | Título e capa novos entram com um fade curto |
| Tela cheia | Em jogo, vídeo ou apresentação em tela cheia, o widget some e volta depois |
| Lista de músicas | Botão no canto do player: mostra a playlist ou a fila e toca a música que você clicar |

### Lista de músicas

O Windows não conta qual é a playlist, então cada serviço tem o seu caminho. Configure em Configurações > Player de mídia. O [manual](MANUAL.md) tem o passo a passo com imagens.

| Serviço | Como ligar |
| --- | --- |
| Spotify | Crie um app grátis no [painel do Spotify](https://developer.spotify.com/dashboard) com o endereço de retorno `http://127.0.0.1:8888/` e marque _Web API_. Cole o Client ID no GlowBar e clique em _Conectar_. O login acontece na página do próprio Spotify; o GlowBar guarda só o token, criptografado para o seu usuário do Windows. Ver a lista funciona em qualquer conta, trocar de música pela lista precisa do Premium |
| YouTube Music e SoundCloud | Clique em _Instalar_. A pasta da extensão abre: em `edge://extensions`, `chrome://extensions` ou `brave://extensions`, ligue o modo de desenvolvedor, clique em _Carregar sem compactação_ e escolha essa pasta. A extensão lê a fila da aba que está tocando e só conversa com o GlowBar, dentro do seu PC |

### Estilos

Os avisos, o player e o widget mudam de visual juntos. Na tela de configurações, cada estilo tem uma prévia do player
sobre um fundo da época dele.

![Avisos de Caps Lock, modo avião, volume e brilho nos 11 estilos](assets/estilos.png)

| Estilo | Visual |
| --- | --- |
| Fluent | Windows 11: acrílico, cor de destaque do sistema, cantos arredondados, tema claro ou escuro |
| Windows Update | O azul da tela de atualização, letra fina e tudo meio bugado: texto com fantasmas ciano e magenta e faixas deslocadas |
| Frutiger Aero | Vidro azul-piscina, bolhas, brilho e verde-limão |
| Windows 7 | Moldura de vidro, painel branco e botões em relevo |
| Windows 8 | Cor sólida de destaque, cantos retos, letras finas |
| Windows XP | Azul do Luna, botões prateados e progresso verde em blocos |
| Clássico 98 | Cinza com bordas em relevo, azul-marinho nos destaques |
| Vidro escuro | Preto brilhante, ciano nos destaques e botões redondos |
| Material | Lilás claro, tudo arredondado |
| Terminal | Fósforo verde sobre preto, letra monoespaçada |
| Vinil | Creme, madeira e vermelho-tijolo, título com serifa |

Com o efeito acrílico ligado, o fundo fica translúcido em todos os estilos e, no player, pega as cores da capa da música.

## Dicas do dia a dia

- **Repetir e aleatório não fazem nada:** alguns apps não deixam o Windows mudar essas opções (navegadores, por exemplo).
  O player avisa quando isso acontece. No Spotify eles funcionam; no YouTube Music e no SoundCloud, funcionam com a extensão.
  No YouTube Music o aleatório embaralha a fila uma vez, como o botão do próprio site.
- **Extensão desatualizada:** o GlowBar atualiza a pasta da extensão sozinho quando abre, e as versões 1.1 em diante
  se recarregam sozinhas. Vindo da 1.0, clique uma vez em _Recarregar_ na extensão do GlowBar, na página de extensões
  do navegador. A tela de configurações mostra a luz amarela enquanto a extensão estiver velha.
- **A lista do Spotify não aparece:** o player mostra a resposta do Spotify no lugar da lista. Se falar de Premium, é uma
  regra do Spotify para apps de desenvolvedor; se falar de usuário, adicione o seu e-mail em _User Management_ no painel.
- **Quero o aviso de volume do Windows de volta:** desligue _Aviso de volume_ em Configurações > Player de mídia.
- **Esconder o ícone da área de notificação:** pode. Para abrir as configurações depois, abra o GlowBar de novo pelo Menu Iniciar.
- **O Spotify dá erro 403 ao conectar:** em apps novos do painel, adicione a sua conta em _User Management_.
  As playlists feitas pelo Spotify (Daily Mix, Descobertas da Semana) não abrem pela API; nelas o player mostra a fila.
- **A lista do YouTube Music ou do SoundCloud sumiu:** recarregue a aba depois de instalar ou atualizar a extensão.
  Se o site mudar o layout, a extensão pode parar de ler a fila até uma atualização.
- **Widget em cima de outro app da barra:** troque o lado em _Lado na barra_ (perto do Iniciar ou perto do relógio).
- **Aparecem dois avisos de brilho:** alguns notebooks mostram o aviso do Windows junto com o do GlowBar. A tecla de
  brilho não passa pelo teclado como a de volume, então o GlowBar não consegue esconder o aviso do Windows. Se
  incomodar, desligue _Brilho_ em Configurações > Teclas de bloqueio.
- **O aviso de brilho aparece sozinho:** é o brilho automático do Windows ajustando a tela pela luz do ambiente.
- **Emoji no nome da música:** aparece em uma cor só, a do texto. Emoji de família e de tom de pele aparecem simplificados.

> [!IMPORTANT]
> O `.exe` não tem assinatura digital, então o Windows pode mostrar o aviso do SmartScreen na primeira vez.
> Clique em _Mais informações_ e depois em _Executar assim mesmo_.
>
> O efeito acrílico precisa do Windows 11 versão 22H2 ou mais nova. Em versões anteriores a opção fica desligada.
>
> Achou um bug? Abra uma [issue](https://github.com/luanwolf/GlowBar/issues) com os passos, a versão do Windows
> e o app de música que você usa.

## Desinstalar

Em **Configurações do Windows > Aplicativos > Aplicativos instalados**, procure _GlowBar_ e clique em _Desinstalar_.
Ou use _Remover_ em Configurações > Sistema, dentro do próprio app. Os dois apagam o app, o atalho e as configurações.

## Desenvolvimento

<details>
<summary>Compilar o projeto</summary>

### Pré-requisitos

- [.NET SDK](https://dotnet.microsoft.com/download) 8 ou mais novo. O app em si roda no .NET Framework 4.8, que já vem no Windows.
- [GitHub CLI](https://cli.github.com/) (`gh`) logado, só para publicar releases.

### Compilando

```powershell
.\build.ps1
```

Roda o autoteste (`tests\`) e gera o `bin\Release\net48\GlowBar.exe` com o ícone embutido. Abrir ele de lá instala
por cima da cópia instalada (feche o GlowBar antes). Sem o `dotnet` no PATH, o script usa o SDK instalado só para o
usuário pelo [dotnet-install.ps1](https://dot.net/v1/dotnet-install.ps1) (`-Channel 8.0`).

### Publicando uma versão

```powershell
.\release.ps1 notas.md
```

Troque a versão no `<Version>` do `GlowBar.csproj`, faça commit e push, e rode o script: ele testa, compila, monta o
`dist\GlowBar.zip` e cria a release `v<Version>` com as notas do arquivo. O zip leva só o `.exe`, assim o navegador
não bloqueia o download como faz com executáveis soltos. A tag sai do `<Version>`: é ela que o atualizador compara, e
ele só aceita um zip com um `GlowBar.exe` dessa versão ou mais nova.

### Estrutura

```text
Program.cs       # início, hook de teclado, configurações (registro), tema e o app na área de notificação
Flyouts.cs       # janelas: base dos avisos, aviso de teclado e modo avião, player, aviso de volume e brilho, widget da barra
Skins.cs         # os 11 estilos (Fluent, Windows Update, Frutiger Aero, Windows 7, 8 e XP, Clássico 98, Vidro escuro, Material, Terminal, Vinil)
Media.cs         # música tocando pelo controle de mídia do Windows (título, capa, progresso, comandos)
Volume.cs        # volume principal pela API de áudio do Windows
Watchers.cs      # modo avião (registro) e brilho da tela (WMI)
Settings.cs      # tela de configurações com menu lateral e prévias dos estilos
Ui.cs            # controles no estilo do Windows 11 (interruptor, seletor, botões, diálogo)
Installer.cs     # instalação por usuário, atalho e entrada em Aplicativos instalados
Spotify.cs       # lista de músicas do Spotify pela Web API (login PKCE com o Client ID do usuário)
Bridge.cs        # WebSocket em 127.0.0.1:38520 que conversa com a extensão do navegador
Updater.cs       # atualização automática pela última release do GitHub (confere o SHA-256 e troca o exe)
extension/       # extensão (Chrome/Edge) que lê a fila do YouTube Music e do SoundCloud; vai embutida no exe
make-icon.ps1    # desenha o app.ico
make-banner.ps1  # desenha o banner deste README
tests/           # autoteste: texto com emoji, tag da release, leitura do modo avião
build.ps1        # roda o autoteste e compila
release.ps1      # compila, monta o zip e publica a release
```

### Como funciona

- **Teclas:** um hook de teclado de baixo nível (`WH_KEYBOARD_LL`) só acorda o app nas teclas de bloqueio, mídia e volume.
  As de volume são seguradas antes do Windows, por isso o aviso dele não aparece.
- **Avisos:** janelas sem moldura com sombra, cantos e acrílico do DWM (`DWMWA_SYSTEMBACKDROP_TYPE`), desenhadas
  num bitmap com canal alfa. Nunca roubam o foco.
- **Música:** `GlobalSystemMediaTransportControlsSessionManager`, a mesma fonte do controle de mídia do Windows.
  A capa é baixada à parte e comparada com a da música anterior, porque os navegadores mandam o título novo antes da capa nova.
- **Widget:** uma janela transparente por pixel (`UpdateLayeredWindow`) por cima da barra de tarefas, não dentro dela,
  para nunca travar o Explorer. Ela se reposiciona quando a barra muda ou o Explorer reinicia.
- **Volume:** `IAudioEndpointVolume` do dispositivo de saída padrão, lido na hora de cada mudança.
- **Modo avião e brilho:** o modo avião é o valor `SystemRadioState` do registro, e o `RegNotifyChangeKeyValue` acorda o
  app quando ele muda. O brilho vem do evento `WmiMonitorBrightnessEvent` do WMI.
- **Emoji:** o GDI+ não troca de fonte sozinho, então o texto com emoji é desenhado em pedaços. Os emojis usam a Segoe UI
  Emoji, que guarda o contorno de cada um, e saem na cor do texto.
- **Lista de músicas:** o Spotify vem da Web API; o YouTube Music e o SoundCloud vêm da extensão, que lê a fila na página
  e clica no item escolhido. O WebSocket local só aceita conexões vindas de extensões (`Origin` `chrome-extension://`),
  então um site aberto no navegador não consegue falar com o GlowBar.
- **Leve:** nada de polling. Parado, o app só espera eventos do Windows.

</details>

## Créditos

Ideia do player na barra de tarefas inspirada no [FluentFlyout](https://github.com/unchihugo/FluentFlyout), de unchihugo.
Nenhum código veio de lá: o GlowBar foi escrito do zero em C# com WinForms.

## Licença

MIT. Os detalhes estão em [LICENSE](LICENSE).
