# Manual do GlowBar

Passo a passo para ligar a lista de músicas do player com o Spotify, com o YouTube Music e com o SoundCloud.
Os números vermelhos nas imagens mostram onde clicar, na ordem.

- [Abrir as configurações](#abrir-as-configurações)
- [Spotify](#spotify)
- [YouTube Music e SoundCloud (extensão do navegador)](#youtube-music-e-soundcloud-extensão-do-navegador)
- [Usar a lista no player](#usar-a-lista-no-player)
- [Atualizações](#atualizações)

## Abrir as configurações

![Menu do ícone do GlowBar na área de notificação](assets/manual/01-bandeja.png)

1. Clique com o botão direito no ícone do GlowBar, perto do relógio. Se ele não aparecer, ele pode estar escondido na
   setinha `^`.
2. Escolha **Configurações**. Clicar com o botão esquerdo no ícone também abre.

A lista de músicas fica em **Player de mídia > Lista de músicas no player**.

## Spotify

O Spotify só deixa um programa ler a sua fila e as suas playlists com um "app de desenvolvedor". Ele é seu, de graça,
e leva uns dois minutos para criar. O GlowBar não tem servidor: ele conversa direto com o Spotify usando esse app.

![Seção do Spotify nas configurações do GlowBar](assets/manual/02-spotify-config.png)

**No GlowBar:** clique em **Painel do Spotify** (1). O site do Spotify para desenvolvedores abre no navegador. Entre
com a sua conta do Spotify e clique em **Create app**.

### Criar o app

![Formulário Create app no painel do Spotify](assets/manual/03-spotify-criar-app.png)

1. Em **App name** e **App description**, escreva o que quiser. Por exemplo: `GlowBar`.
2. Em **Redirect URIs**, cole exatamente `http://127.0.0.1:8888/`, com a barra no final, e clique em **Add**.
3. Marque **Web API** e aceite os termos.
4. Clique em **Save**.

### Copiar o Client ID e liberar a sua conta

![Página do app no painel do Spotify, com o Client ID e a aba User Management](assets/manual/04-spotify-client-id.png)

5. Na página do app, abra **Settings** e copie o **Client ID**.
6. Abra a aba **User Management** e adicione o seu nome e o e-mail da sua conta do Spotify. Apps novos só funcionam
   para as contas que estão nessa lista.

### Conectar

De volta ao GlowBar (imagem do começo desta seção):

2. Cole o Client ID no campo.
3. Clique em **Conectar**. O navegador abre a página de login do Spotify: entre e aceite. A página avisa quando pode
   ser fechada.

![Spotify conectado nas configurações do GlowBar](assets/manual/05-spotify-conectado.png)

Pronto: a luz fica verde e mostra a sua conta. O Client ID e o login ficam guardados só no seu PC, protegidos pelo
Windows.

### Se não funcionar

O player mostra a resposta do Spotify no lugar da lista:

| Mensagem | O que fazer |
|---|---|
| Fala de **Premium** | É uma regra do Spotify para apps de desenvolvedor. A conta dona do app precisa ter Premium |
| Fala de **usuário** ou de **User Management** | Confira o passo 6: o e-mail tem que ser o da conta que está tocando a música |
| **Abra o Spotify em algum aparelho primeiro** | Toque qualquer coisa no Spotify e tente de novo |
| **O login expirou** | Clique em Desconectar e depois em Conectar |

## YouTube Music e SoundCloud (extensão do navegador)

Para esses dois serviços, uma extensão lê a fila na aba do site e manda para o GlowBar. Ela funciona no Edge, no
Chrome e no Brave, e só conversa com o próprio PC (o GlowBar). Nada sai para a internet.

![Seção da extensão nas configurações do GlowBar](assets/manual/06-extensao-instalar.png)

1. **No GlowBar:** clique em **Instalar**. A pasta da extensão abre no Explorador de Arquivos. Ela fica em
   `%LOCALAPPDATA%\Programs\GlowBar\extension`, junto com o app.

![Página de extensões do navegador](assets/manual/07-extensao-navegador.png)

2. **No navegador:** abra a página de extensões. Digite na barra de endereço `edge://extensions`,
   `chrome://extensions` ou `brave://extensions` e ligue o **Modo do desenvolvedor**.
3. Clique em **Carregar sem compactação** (no Edge: **Carregar descompactada**) e escolha a pasta que o GlowBar abriu.
4. A extensão do GlowBar aparece na lista. O botão de recarregar (a setinha redonda) só é preciso se o GlowBar pedir.

Abra o YouTube Music ou o SoundCloud e toque alguma coisa. A luz da extensão nas configurações fica verde.

> [!NOTE]
> O navegador pode mostrar um aviso sobre extensões em modo de desenvolvedor. É normal para extensões instaladas
> por pasta, como esta.

## Usar a lista no player

![Player do GlowBar com a lista de músicas aberta](assets/manual/08-player-lista.png)

1. Clique no botão de lista, no canto do player. No widget da barra de tarefas, ele fica ao lado do play.
2. Clique numa música para tocar. A que está tocando fica destacada e a lista acompanha a música atual.

No YouTube Music e no SoundCloud, os botões de aleatório e repetir do player também passam a funcionar. No YouTube
Music, o aleatório embaralha a fila uma vez, como o botão do próprio site.

## Atualizações

O GlowBar se atualiza sozinho. Um minuto depois de abrir, e depois a cada 6 horas, ele olha a
[última versão no GitHub](https://github.com/luanwolf/GlowBar/releases/latest). Quando tem uma nova, ele baixa,
confere se o arquivo chegou inteiro, espera o player e as configurações estarem fechados e reinicia já na versão nova.
Um aviso perto do relógio mostra a versão instalada.

A extensão do navegador vem junto: a pasta dela é atualizada sozinha, e a própria extensão se recarrega. Quem
instalou a extensão antes da versão 2.2 precisa clicar em recarregar uma única vez (passo 4 da extensão).
