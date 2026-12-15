using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static GlowBar.Theme;

namespace GlowBar;

/// <summary>Configurações com menu lateral, como o app Configurações do Win11.</summary>
sealed class SettingsForm : Form
{
    static readonly int[] Durations = { 1000, 1500, 2000, 3000, 5000 };
    static readonly (string Glyph, string Text)[] PageNames =
    {
        ("", "Teclas de bloqueio"), ("", "Player de mídia"), ("", "Personalização"), ("", "Sistema"),
    };

    readonly Settings S = App.I.S;
    readonly Panel[] pages = new Panel[PageNames.Length];
    readonly NavList nav;
    readonly int m = D(28), cw;
    StylePicker styles;
    Panel page;
    int y;

    public SettingsForm()
    {
        Text = "GlowBar";
        Icon = App.AppIcon();
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        KeyPreview = true;
        Font = UiFont(9.5f);
        int navW = D(268), W = D(920), H = Math.Min(D(660), (int)(Screen.FromPoint(Cursor.Position).WorkingArea.Height * 0.9));
        ClientSize = new Size(W, H);
        cw = W - navW - 2 * m - SystemInformation.VerticalScrollBarWidth;

        // menu lateral
        using (var ico = App.AppIcon(32))
            Controls.Add(new PictureBox { Image = ico.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Bounds = new Rectangle(D(22), D(20), D(28), D(28)) });
        var name = Lbl("GlowBar", SemiFont(11f), false);
        name.Location = new Point(D(58), D(20) + (D(28) - name.Height) / 2);
        Controls.Add(name);
        nav = new NavList(PageNames) { Bounds = new Rectangle(D(10), D(72), navW - D(20), PageNames.Length * D(44)), AccessibleName = "Páginas" };
        nav.Changed += (s, e) => ShowPage(nav.Value);
        Controls.Add(nav);
        var ver = Lbl("Versão " + Installer.Version, UiFont(8.5f), true);
        ver.Location = new Point(D(24), H - D(36));
        Controls.Add(ver);

        for (int i = 0; i < pages.Length; i++)
        {
            pages[i] = page = new Panel { Bounds = new Rectangle(navW, 0, W - navW, H), AutoScroll = true, Visible = i == 0 };
            Controls.Add(page);
            var title = Lbl(PageNames[i].Text, F(DisplayFamily, 20f), false);
            title.Location = new Point(m, D(22));
            page.Controls.Add(title);
            y = title.Bottom + D(8);
            Build(i);
            page.Controls.Add(new Label { Bounds = new Rectangle(0, y, 1, D(20)) }); // folga no fim da rolagem
        }
        KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
    }

    void Build(int i)
    {
        switch (i)
        {
            case 0:
                Section("Aviso na tela");
                var pick = new PositionPicker(S.Position);
                pick.Changed += (s, e) => { S.Position = pick.Value; S.Save(); App.I.Preview(); };
                Row("", "Posição", "Escolha em que parte da tela o aviso aparece", new Control[] { pick }, 120,
                    new RoundButton("Testar aviso", RoundButton.Kind.Link, "").Also(b => b.Click += (s, e) => App.I.Preview()));
                var dur = new Segmented(new[] { "1s", "1,5s", "2s", "3s", "5s" }, Math.Max(0, Array.IndexOf(Durations, S.Duration)));
                dur.Changed += (s, e) => { S.Duration = Durations[dur.Value]; S.Save(); };
                Row("", "Duração", "Tempo do aviso na tela", new Control[] { dur });
                Row("", "Teclas", "Quais teclas avisam", new Control[]
                {
                    KeyChip("Caps", S.Caps, v => S.Caps = v),
                    KeyChip("Num", S.Num, v => S.Num = v),
                    KeyChip("Scroll", S.Scroll, v => S.Scroll = v),
                });
                Row("", "Modo avião", "Avisa quando o modo avião liga ou desliga",
                    new Control[] { TestButton("modo avião", App.I.PreviewAirplane), Toggle(S.Airplane, v => { S.Airplane = v; S.Save(); }) });
                Row("", "Brilho", "Mostra o nível quando o brilho da tela do notebook muda",
                    new Control[] { TestButton("brilho", App.I.PreviewBrightness), Toggle(S.Brightness, v => { S.Brightness = v; S.Save(); }) });
                break;

            case 1:
                Section("Barra de tarefas");
                Row("", "Player na barra de tarefas", "Mostra a música tocando, com capa e play/pausa",
                    new Control[] { Toggle(S.Widget, v => { S.Widget = v; S.Save(); App.I.SyncWidget(); }) });
                var side = new Segmented(new[] { "Esquerda", "Direita" }, S.WidgetSide);
                side.Changed += (s, e) => { S.WidgetSide = side.Value; S.Save(); App.I.SyncWidget(); };
                Row("", "Lado na barra", "Perto do Iniciar ou perto do relógio", new Control[] { side });
                Row("", "Repetir e aleatório", "Mostra esses botões no player, quando o app de música permite",
                    new Control[] { Toggle(S.ShuffleRepeat, v => { S.ShuffleRepeat = v; S.Save(); styles?.Reset(); App.I.ShowPlayer(); }) });
                BuildLists();
                Section("Volume");
                Row("", "Aviso de volume", Volume.Ok ? "Troca o aviso de volume do Windows pelo do GlowBar e deixa mudar o volume com a roda do mouse no player" : "Nenhum dispositivo de som encontrado",
                    new Control[] { Toggle(S.VolumeOsd, v => { S.VolumeOsd = v; S.Save(); }) });
                Section("Teclado");
                Row("", "Abrir com as teclas de mídia", "Play, pausa, avançar e voltar mostram o player",
                    new Control[] { Toggle(S.MediaKeys, v => { S.MediaKeys = v; S.Save(); }) });
                Row("", "Ver o player", "Abre o player agora, no lugar dos avisos",
                    new Control[] { new RoundButton("Mostrar player", RoundButton.Kind.Primary).Also(b => b.Click += (s, e) => App.I.ShowPlayer()) });
                break;

            case 2:
                var theme = new Segmented(new[] { "Sistema", "Claro", "Escuro" }, S.Theme);
                theme.Changed += (s, e) => { S.Theme = theme.Value; S.Save(); App.I.RefreshTheme(); };
                Row("", "Tema", "Vale para o estilo Fluent e para esta janela", new Control[] { theme });
                var acr = Toggle(Flyout.Acrylic, v => { S.Acrylic = v; S.Save(); App.I.ShowPlayer(); });
                acr.Enabled = Skin.AcrylicOk;
                Row("", "Efeito acrílico", Skin.AcrylicOk ? "Fundo translúcido nos avisos e no player. No player, ele pega as cores da capa" : "Precisa do Windows 11 versão 22H2 ou mais nova",
                    new Control[] { acr });
                Section("Estilo");
                var note = Lbl("Muda o visual dos avisos, do player e do widget na barra de tarefas.", UiFont(9f), true);
                note.Location = new Point(m + D(2), y - D(4));
                page.Controls.Add(note);
                y = note.Bottom + D(10);
                int pickH = D(164) * ((Skin.All.Length + 1) / 2) - D(12); // cada linha da grade: 152 de prévia + 12 de espaço
                var card = new Card { Bounds = new Rectangle(m, y, cw, pickH + D(32)) };
                styles = new StylePicker(S.Skin) { Bounds = new Rectangle(D(16), D(16), cw - D(32), pickH), AccessibleName = "Estilo" };
                styles.Changed += (s, e) => { S.Skin = styles.Value; S.Save(); App.I.RefreshTheme(); App.I.ShowPlayer(); };
                card.Controls.Add(styles);
                page.Controls.Add(card);
                y = card.Bottom + D(4);
                break;

            case 3:
                Section("Geral");
                Row("", "Ícone na área de notificação", "Sem o ícone, abra o GlowBar de novo para ver esta tela", new Control[] { Toggle(S.ShowTray, App.I.SetTray) });
                Row("", "Iniciar com o Windows", "O GlowBar abre quando você entra no Windows", new Control[] { Toggle(Settings.AutoStart, v => Settings.AutoStart = v) });
                BuildUpdates();
                Row("", "Encerrar ou remover", "Feche agora ou apague o app do PC", new Control[]
                {
                    new RoundButton("Encerrar").Also(b => b.Click += (s, e) => App.I.Quit()),
                    new RoundButton("Remover", RoundButton.Kind.Danger).Also(b => b.Click += (s, e) => App.I.Uninstall()),
                });
                break;
        }
    }

    /// <summary>Versão atual e um botão para procurar a nova agora, sem esperar as 6 h da busca automática.</summary>
    void BuildUpdates()
    {
        bool installed = Installer.IsInstalledCopy;
        string idle = installed ? $"Versão {Installer.Version}. Atualiza sozinho pelo GitHub" : $"Versão {Installer.Version}. Atualiza sozinho depois de instalado";
        var check = new RoundButton("Procurar agora") { Width = D(124), Enabled = installed };
        var desc = Row("", "Atualizações", idle, new Control[] { check });
        check.Click += async (s, e) =>
        {
            check.Enabled = false;
            desc.Text = "Procurando versão nova…";
            try
            {
                var v = await App.I.Update(now: true); // achou: o app reinicia sozinho e reabre esta tela
                desc.Text = v == null ? $"Versão {Installer.Version}. Já é a mais nova" : $"Instalando a versão {v.ToString(3)}…";
            }
            catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or System.Threading.Tasks.TaskCanceledException) { desc.Text = "Não deu para falar com o GitHub. Tente mais tarde"; }
            catch { desc.Text = "Não deu para instalar a versão nova. Tente de novo"; }
            check.Enabled = true;
        };
    }

    /// <summary>
    /// Spotify (login com o app de desenvolvedor do próprio usuário) e a extensão do navegador. As duas linhas têm o
    /// mesmo desenho: descrição curta, uma linha de links embaixo, luz de status e um botão da mesma largura à direita.
    /// Mensagens longas (instruções, erros) vão para um aviso, para a linha não mudar de tamanho.
    /// </summary>
    void BuildLists()
    {
        Section("Lista de músicas no player");
        int btnW = D(124);
        Panel Line(params Control[] cs) // linha embaixo da descrição, do tamanho do que tem dentro
        {
            var pn = new Panel { Height = D(30), BackColor = CardBg };
            pn.Controls.AddRange(cs);
            return pn;
        }
        // enfileira os itens pedidos e encolhe o painel para não cobrir os botões (Visible não serve: a página ainda está oculta)
        void Fit(Panel pn, params Control[] shown)
        {
            int x = 0;
            foreach (Control c in pn.Controls) c.Visible = Array.IndexOf(shown, c) >= 0;
            foreach (var c in shown) { c.Location = new Point(x, (pn.Height - c.Height) / 2); x = c.Right + D(8); }
            pn.Width = Math.Max(1, x - D(8));
        }

        // Spotify
        var sp = App.I.Spotify;
        var spStatus = new StatusLight();
        var connect = new RoundButton("Desconectar") { Width = btnW };
        var id = new TextBox { Text = sp.ClientId ?? "", Width = D(200), Font = UiFont(9.5f), BorderStyle = BorderStyle.FixedSingle, BackColor = CardBg, ForeColor = Fg, AccessibleName = "Client ID do Spotify" };
        var dash = new RoundButton("Painel do Spotify", RoundButton.Kind.Link, "").Also(b => b.Click += (s, e) => System.Diagnostics.Process.Start("https://developer.spotify.com/dashboard"));
        var spLine = Line(id, dash);
        string SpotifyText() => sp.Connected ? (sp.User != null ? $"Conta: {sp.User}" : "Playlist e fila do Spotify no player") : "Cole o Client ID do seu app";
        var desc = Row("", "Spotify", SpotifyText(), new Control[] { spStatus, connect }, 0, spLine);
        void ShowSpotify()
        {
            bool on = sp.Connected;
            spStatus.Set(on ? StatusLight.State.On : StatusLight.State.Off, on ? "Conectado" : "Desconectado");
            connect.Text = on ? "Desconectar" : "Conectar";
            connect.Invalidate();
            if (on) Fit(spLine, dash); else Fit(spLine, id, dash);
            desc.Text = SpotifyText();
        }
        ShowSpotify();
        connect.Click += async (s, e) =>
        {
            if (sp.Connected) { sp.Disconnect(); ShowSpotify(); App.I.SyncWidget(); return; }
            connect.Enabled = false;
            desc.Text = "Termine o login no navegador";
            string err = await sp.Connect(id.Text);
            connect.Enabled = true;
            ShowSpotify();
            App.I.SyncWidget(); // o botão da lista no widget depende do Spotify conectado
            if (err != null) ConfirmDialog.Info(this, "Spotify", err);
        };

        // extensão: a luz acompanha a conexão ao vivo
        var bridge = App.I.Bridge;
        var extStatus = new StatusLight();
        var install = new RoundButton("Instalar") { Width = btnW };
        var folder = new RoundButton("Abrir a pasta", RoundButton.Kind.Link, "").Also(b => b.Click += (s, e) => OpenFolder());
        var extLine = Line(folder);
        Fit(extLine, folder);
        string ExtText() => !bridge.Connected ? "YouTube Music e SoundCloud"
            : bridge.Outdated ? "Recarregue a extensão no navegador"
            : $"YouTube Music e SoundCloud, v{bridge.ExtVersion}";
        var extDesc = Row("", "Extensão do navegador", ExtText(), new Control[] { extStatus, install }, 0, extLine);
        void ShowExtension()
        {
            if (!bridge.Connected) extStatus.Set(StatusLight.State.Off, "Não conectada");
            else if (bridge.Outdated) extStatus.Set(StatusLight.State.Warn, "Desatualizada");
            else extStatus.Set(StatusLight.State.On, "Conectada");
            install.Text = bridge.Connected ? "Atualizar" : "Instalar";
            install.Invalidate();
            extDesc.Text = ExtText();
        }
        ShowExtension();
        void OpenFolder()
        {
            try
            {
                Bridge.Extract();
                System.Diagnostics.Process.Start("explorer.exe", "\"" + Bridge.Folder + "\"");
            }
            catch (Exception ex) { ConfirmDialog.Info(this, "Extensão do navegador", "Não deu para criar a pasta: " + ex.Message); }
        }
        install.Click += (s, e) =>
        {
            OpenFolder();
            ConfirmDialog.Info(this, "Extensão do navegador", bridge.Connected
                ? "Os arquivos da extensão foram atualizados. Na página de extensões do navegador, clique em Recarregar na extensão do GlowBar."
                : "1. No navegador, abra a página de extensões (edge://extensions, chrome://extensions ou brave://extensions).\n2. Ligue o modo de desenvolvedor.\n3. Clique em \"Carregar sem compactação\" e escolha a pasta que acabou de abrir.");
        };
        Action changed = () => ShowExtension();
        bridge.Changed += changed;
        FormClosed += (s, e) => bridge.Changed -= changed;
    }
    void ShowPage(int i)
    {
        for (int j = 0; j < pages.Length; j++) pages[j].Visible = j == i;
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); ApplyTheme(); }

    public void ApplyTheme()
    {
        BackColor = Bg;
        Native.Caption(Handle, Bg);
        foreach (var p in pages) { p.BackColor = Bg; Native.SetWindowTheme(p.Handle, Dark ? "DarkMode_Explorer" : "Explorer", null); } // barra de rolagem
        styles?.Reset();
        Walk(this);
        Invalidate(true);
    }

    void Walk(Control parent)
    {
        foreach (Control c in parent.Controls)
        {
            var back = parent is Card ? CardBg : Bg;
            if (c is Label l) { l.ForeColor = (string)l.Tag == "sub" ? FgSub : Fg; l.BackColor = back; }
            if (c is PictureBox p) p.BackColor = back;
            if (c is Panel && parent is Card) c.BackColor = back; // painel dentro de um cartão (Client ID do Spotify)
            if (c is TextBox tb) { tb.BackColor = back; tb.ForeColor = Fg; }
            Walk(c);
        }
    }

    static Label Lbl(string text, Font f, bool sub)
    {
        var l = new Label { Text = text, Font = f, Tag = sub ? "sub" : null, UseMnemonic = false, AutoSize = false };
        l.Size = l.PreferredSize;
        return l;
    }

    void Section(string name)
    {
        y += D(14);
        var l = Lbl(name, SemiFont(10.5f), false);
        l.Location = new Point(m + D(2), y);
        page.Controls.Add(l);
        y = l.Bottom + D(8);
    }

    /// <summary>Linha do Win11: ícone, título e descrição à esquerda, controles à direita.</summary>
    /// <returns>O texto de descrição, para quem quiser trocá-lo depois (cabe até a altura de três linhas).</returns>
    Label Row(string glyph, string title, string desc, Control[] right, int h = 0, Control below = null)
    {
        int pad = D(18), tx = pad + D(38);

        // o texto só pode ir até onde os controles começam; se não couber, quebra linha e a linha cresce
        int controlsW = 0;
        foreach (var c in right) controlsW += c.Width + D(8);
        int textW = cw - pad - controlsW - D(16) - tx;
        var t = Lbl(title, UiFont(10.5f), false);
        var d = Lbl(desc, UiFont(9f), true);
        t.Size = t.GetPreferredSize(new Size(textW, 0));
        d.Size = d.GetPreferredSize(new Size(textW, 0));
        d.Width = Math.Max(d.Width, textW);
        int block = t.Height + d.Height + (below != null ? D(4) + below.Height : 0);
        int rh = Math.Max(D(h > 0 ? h : 68), block + D(24)), top = (rh - block) / 2;

        var card = new Card { Bounds = new Rectangle(m, y, cw, rh) };
        var icon = Lbl(glyph, F(IconFamily, 14f), false);
        icon.Location = new Point(pad, (rh - icon.Height) / 2);
        t.Location = new Point(tx, top);
        d.Location = new Point(tx, t.Bottom);
        card.Controls.AddRange(new Control[] { icon, t, d });
        if (below != null) { below.Location = new Point(tx - D(8), d.Bottom + D(4)); card.Controls.Add(below); }

        int x = cw - pad;
        for (int i = right.Length - 1; i >= 0; i--)
        {
            var c = right[i];
            x -= c.Width;
            c.Location = new Point(x, (rh - c.Height) / 2);
            if (c is not RoundButton and not Chip) c.AccessibleName = title;
            card.Controls.Add(c);
            x -= D(8);
        }
        if (right.Length == 1 && right[0] is ToggleSwitch ts) t.Click += (s, e) => ts.Checked = !ts.Checked;
        page.Controls.Add(card);
        y += rh + D(4);
        return d;
    }

    static ToggleSwitch Toggle(bool v, Action<bool> changed)
    {
        var t = new ToggleSwitch(v);
        t.Changed += (s, e) => changed(t.Checked);
        return t;
    }

    /// <summary>Mostra o aviso agora, sem esperar o sistema (modo avião e brilho são difíceis de provocar).</summary>
    static RoundButton TestButton(string what, Action show) =>
        new RoundButton("Testar", RoundButton.Kind.Link) { AccessibleName = "Testar aviso de " + what }.Also(b => b.Click += (s, e) => show());

    Chip KeyChip(string text, bool v, Action<bool> set)
    {
        var c = new Chip(text, v) { AccessibleName = text + " Lock" };
        c.Changed += (s, e) => { set(c.Checked); S.Save(); };
        return c;
    }
}

/// <summary>Menu lateral: ícone e texto, com a pílula de destaque no item atual.</summary>
sealed class NavList : FluentControl
{
    readonly (string Glyph, string Text)[] items;
    int sel, hot = -1;
    public event EventHandler Changed;
    public int Value => sel;

    public NavList((string, string)[] items)
    {
        this.items = items;
        AccessibleRole = AccessibleRole.PageTabList;
        AccessibleDescription = items[0].Item2;
    }

    RectangleF Item(int i) => new(D(2), i * D(44) + D(2), Width - D(4), D(40));
    int Hit(Point p) { for (int i = 0; i < items.Length; i++) if (Item(i).Contains(p)) return i; return -1; }

    void Pick(int i)
    {
        if (i < 0 || i == sel) return;
        sel = i;
        AccessibleDescription = items[i].Text;
        AccessibilityNotifyClients(AccessibleEvents.DescriptionChange, -1);
        Invalidate();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.Location); if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = -1; base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Pick(Hit(e.Location)); }
    protected override bool IsInputKey(Keys k) => k is Keys.Up or Keys.Down || base.IsInputKey(k);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Up) Pick(Math.Max(0, sel - 1));
        if (e.KeyCode == Keys.Down) Pick(Math.Min(items.Length - 1, sel + 1));
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        for (int i = 0; i < items.Length; i++)
        {
            var r = Item(i);
            if (i == sel) Draw.Fill(g, Color.FromArgb(Dark ? 15 : 10, Fg), r, D(4));
            else if (i == hot) Draw.Fill(g, Color.FromArgb(Dark ? 10 : 7, Fg), r, D(4));
            if (i == sel) Draw.Fill(g, Accent, new RectangleF(r.X, r.Y + (r.Height - D(16)) / 2, D(3), D(16)), D(1.5f));
            Draw.Text(g, items[i].Glyph, F(IconFamily, 12f), Fg, new RectangleF(r.X + D(14), r.Y, D(20), r.Height));
            Draw.Text(g, items[i].Text, UiFont(10f), Fg, new RectangleF(r.X + D(46), r.Y, r.Width - D(50), r.Height));
            if (i == sel && KeyboardFocus) Draw.Stroke(g, Fg, RectangleF.Inflate(r, -1, -1), D(4), 1.5f);
        }
    }
}

/// <summary>Grade de duas colunas com prévias reais de cada estilo: o player desenhado sobre um papel de parede.</summary>
sealed class StylePicker : FluentControl
{
    readonly Bitmap[] cache = new Bitmap[Skin.All.Length];
    int sel, hot = -1;
    public event EventHandler Changed;
    public int Value => sel;

    public StylePicker(int value)
    {
        sel = value;
        AccessibleRole = AccessibleRole.List;
        AccessibleDescription = Skin.All[sel].Name;
    }

    /// <summary>Descarta as prévias (tema, cor de destaque ou música mudaram).</summary>
    public void Reset()
    {
        for (int i = 0; i < cache.Length; i++) { cache[i]?.Dispose(); cache[i] = null; }
        Invalidate();
    }

    RectangleF Cell(int i)
    {
        int rows = (Skin.All.Length + 1) / 2;
        float gap = D(12), w = (Width - gap) / 2, h = (Height - gap * (rows - 1)) / rows;
        return new RectangleF(i % 2 * (w + gap), i / 2 * (h + gap), w, h);
    }

    int Hit(Point p) { for (int i = 0; i < Skin.All.Length; i++) if (Cell(i).Contains(p)) return i; return -1; }

    void Pick(int i)
    {
        if (i < 0 || i == sel) return;
        sel = i;
        AccessibleDescription = Skin.All[i].Name;
        AccessibilityNotifyClients(AccessibleEvents.DescriptionChange, -1);
        Invalidate();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.Location); if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = -1; base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Pick(Hit(e.Location)); }
    protected override bool IsInputKey(Keys k) => k is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(k);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        int i = sel + e.KeyCode switch { Keys.Left => -1, Keys.Right => 1, Keys.Up => -2, Keys.Down => 2, _ => 0 };
        if (i >= 0 && i < Skin.All.Length) Pick(i);
        base.OnKeyDown(e);
    }

    static readonly NowPlaying Sample = new()
    {
        Title = "Nome da música", Artist = "Artista", Playing = true, CanShuffle = true, CanRepeat = true, Repeat = 2,
        Position = TimeSpan.FromSeconds(83), Duration = TimeSpan.FromSeconds(214), PositionAt = DateTime.UtcNow,
    };

    Bitmap Render(int i)
    {
        var s = Skin.All[i];
        int w = D(MediaFlyout.W), h = D(MediaFlyout.H);
        var full = new Bitmap(w, h);
        using (var g = Graphics.FromImage(full))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            var t = App.I.Media.Current;
            if (t != null) t = new NowPlaying { Title = t.Title, Artist = t.Artist, Art = t.Art, Playing = t.Playing, Shuffle = t.Shuffle, Repeat = t.Repeat, CanShuffle = t.CanShuffle, CanRepeat = t.CanRepeat, Position = t.Now, Duration = t.Duration, PositionAt = DateTime.UtcNow };
            s.Background(g, new RectangleF(0, 0, w, h), true);
            MediaFlyout.Paint(g, s, w, h, t ?? Sample, -1, -1);
        }
        return full;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        for (int i = 0; i < Skin.All.Length; i++)
        {
            var c = Cell(i);
            var s = Skin.All[i];
            var wall = new RectangleF(c.X + 0.5f, c.Y + 0.5f, c.Width - 1, c.Height - D(30));
            using (var b = s.Wall == null
                ? new LinearGradientBrush(wall, Dark ? H(0x0F2A5C) : H(0xD5E5FF), Dark ? H(0x5B86E0) : H(0x86ACF2), 35f)
                : new LinearGradientBrush(RectangleF.Inflate(wall, 0, 1), Color.Black, Color.Black, 90f) { InterpolationColors = s.Wall })
            using (var p = Draw.Round(wall, D(6)))
                g.FillPath(b, p);

            // o player em escala, com sombra, no meio do papel de parede
            var bmp = cache[i] ??= Render(i);
            float scale = Math.Min((wall.Width - D(24)) / bmp.Width, (wall.Height - D(20)) / bmp.Height);
            var dst = new RectangleF(wall.X + (wall.Width - bmp.Width * scale) / 2, wall.Y + (wall.Height - bmp.Height * scale) / 2, bmp.Width * scale, bmp.Height * scale);
            float rad = s.Radius * scale;
            var shadow = dst; shadow.Offset(0, D(3));
            Draw.Fill(g, Color.FromArgb(55, 0, 0, 0), RectangleF.Inflate(shadow, D(1), D(1)), rad + D(1));
            using (var tex = new TextureBrush(bmp) { WrapMode = WrapMode.Clamp })
            using (var p = Draw.Round(dst, Math.Max(0.5f, rad)))
            {
                tex.TranslateTransform(dst.X, dst.Y);
                tex.ScaleTransform(scale, scale);
                g.FillPath(tex, p);
            }

            bool on = i == sel;
            if (on) Draw.Stroke(g, Accent, RectangleF.Inflate(wall, -D(1), -D(1)), D(6), D(2));
            else if (i == hot) Draw.Stroke(g, FgSub, wall, D(6));
            var label = new RectangleF(c.X, wall.Bottom + D(4), c.Width, D(24));
            if (on) Draw.Text(g, "", F(IconFamily, 9f), Accent, new RectangleF(label.X + D(2), label.Y, D(16), label.Height));
            Draw.Text(g, s.Name, on ? SemiFont(9.5f) : UiFont(9.5f), Fg, new RectangleF(label.X + (on ? D(20) : D(2)), label.Y, label.Width, label.Height));
            if (on && KeyboardFocus) Draw.Stroke(g, Fg, RectangleF.Inflate(c, D(2), D(2)), D(7), 1.5f);
        }
    }

    protected override void Dispose(bool disposing) { if (disposing) foreach (var b in cache) b?.Dispose(); base.Dispose(disposing); }
}
