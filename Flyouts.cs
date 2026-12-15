using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;
using static GlowBar.Theme;
using Timer = System.Windows.Forms.Timer;

namespace GlowBar;

/// <summary>Bitmap em memória de vídeo GDI com canal alfa, para entregar ao DWM ou ao UpdateLayeredWindow.</summary>
sealed class DibSurface : IDisposable
{
    public IntPtr Dc { get; private set; }
    IntPtr dib;
    Bitmap bmp;

    public Bitmap Get(int w, int h)
    {
        if (bmp != null && bmp.Width == w && bmp.Height == h) return bmp;
        Dispose();
        var bi = new Native.BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
        Dc = Native.CreateCompatibleDC(IntPtr.Zero);
        dib = Native.CreateDIBSection(Dc, ref bi, 0, out var bits, IntPtr.Zero, 0);
        Native.SelectObject(Dc, dib);
        return bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits);
    }

    public static Graphics Open(Bitmap b)
    {
        var g = Graphics.FromImage(b);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; // ClearType não funciona sobre fundo transparente
        g.Clear(Color.Transparent);
        return g;
    }

    public void Dispose()
    {
        bmp?.Dispose(); bmp = null;
        if (dib != IntPtr.Zero) Native.DeleteObject(dib);
        if (Dc != IntPtr.Zero) Native.DeleteDC(Dc);
        dib = Dc = IntPtr.Zero;
    }
}

/// <summary>
/// Base dos avisos flutuantes: sombra, borda e cantos do DWM, acrílico por trás, entra deslizando
/// e some sozinho. Não rouba o foco.
/// </summary>
abstract class Flyout : Form
{
    protected const double EnterMs = 240, ExitMs = 220;
    readonly Timer timer = new() { Interval = 15 };
    readonly Stopwatch clock = new();
    readonly DibSurface surface = new();
    double skip;
    Point home;
    int dir;
    protected bool Hovered;

    protected Flyout(int w, int h)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
        Size = new Size(D(w), D(h));
        timer.Tick += (s, e) => Step();
    }

    protected virtual bool ClickThrough => true;
    protected virtual double Hold => App.I.S.Duration;
    protected virtual int IdleInterval => int.MaxValue; // o player precisa redesenhar o progresso de tempos em tempos
    protected double Elapsed => clock.Elapsed.TotalMilliseconds + skip;
    protected override bool ShowWithoutActivation => true;
    public static bool Acrylic => App.I.S.Acrylic && Skin.AcrylicOk;
    /// <summary>Imagem desfocada por trás do acrílico (o player usa a capa).</summary>
    protected virtual Image BackdropArt => null;
    /// <summary>Cor de fundo própria desta janela no lugar da cor do tema (com acrílico, levemente translúcida).</summary>
    protected virtual Color? BaseColor => null;
    /// <summary>Cor pedida para os avisos de teclado e volume no estilo Fluent.</summary>
    protected static Color? OsdTint => Skin.Current is FluentSkin ? (Dark ? H(0x1A242B) : H(0xCFE0E9)) : null;
    /// <summary>O que está na tela agora (vale até o próximo desenho).</summary>
    protected Bitmap LastFrame => surface.Get(Width, Height);
    /// <summary>Volta a desenhar a cada quadro, mesmo se estava parado esperando.</summary>
    protected void Kick() { if (Visible && timer.Enabled) timer.Interval = 15; }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.Style = unchecked((int)0x80000000) | 0x40000;           // WS_POPUP | WS_THICKFRAME: o DWM desenha sombra, borda e cantos
            cp.ExStyle |= 0x08000000 | 0x80 | 0x8 | 0x80000;          // NOACTIVATE | TOOLWINDOW | TOPMOST | LAYERED (fade)
            if (ClickThrough) cp.ExStyle |= 0x20;                     // TRANSPARENT: o clique atravessa
            return cp;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x83 && m.WParam != IntPtr.Zero) { m.Result = IntPtr.Zero; return; } // WM_NCCALCSIZE: sem moldura visível
        if (m.Msg == 0x84) { m.Result = (IntPtr)1; return; }                               // WM_NCHITTEST: tudo é área cliente (sem redimensionar)
        if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; }                               // WM_MOUSEACTIVATE: nunca ativa
        base.WndProc(ref m);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        var mg = new Native.MARGINS { L = -1, R = -1, T = -1, B = -1 };
        Native.DwmExtendFrameIntoClientArea(Handle, ref mg); // pixels transparentes mostram o acrílico
        Native.SetLayeredWindowAttributes(Handle, 0, 0, 2);
    }

    /// <summary>Mostra o aviso. <paramref name="at"/>: canto superior esquerdo; nulo usa a posição escolhida nas configurações.</summary>
    protected void Open(Point? at)
    {
        if (Native.FullscreenApp()) return; // jogo ou vídeo em tela cheia: não cobre
        bool onScreen = Visible && Elapsed < EnterMs + Hold;
        var s = Skin.Current;
        Native.Dwm(Handle, 20, s.DarkFrame ? 1 : 0);
        if (Skin.AcrylicOk) Native.Dwm(Handle, 38, Acrylic ? 3 : 1); // 3 acrílico, 1 nenhum
        Native.Dwm(Handle, 33, s.Corner);
        Native.Dwm(Handle, 34, s.Border ? Native.ColorRef(Edge) : unchecked((int)0xFFFFFFFE)); // 0xFFFFFFFE = sem borda

        if (at is Point p) { home = p; dir = 1; } else Place();
        skip = onScreen ? EnterMs : 0; // já visível: troca o conteúdo sem repetir a entrada
        OnOpen(onScreen);
        clock.Restart();
        if (!Visible) { Location = home; Show(); }
        else Location = home;
        Native.SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13); // HWND_TOPMOST, sem mover/ativar
        timer.Interval = 15;
        timer.Start();
        Step();
    }

    protected virtual void OnOpen(bool wasOnScreen) { }
    protected virtual void OnHidden() { }

    /// <summary>Muda a altura deixando parada a borda mais perto da barra de tarefas (aberto embaixo, cresce para cima).</summary>
    protected void SetHeight(int h)
    {
        if (h == Height) return;
        var wa = Screen.FromPoint(home).WorkingArea;
        if (home.Y + Height / 2 > wa.Top + wa.Height / 2) home.Y = Math.Max(wa.Top, home.Y - (h - Height));
        Native.SetWindowPos(Handle, IntPtr.Zero, home.X, home.Y, Width, h, 0x14); // NOZORDER|NOACTIVATE
        Invalidate();
    }

    /// <summary>Começa a sumir agora.</summary>
    public void Dismiss()
    {
        if (!Visible) return;
        skip = EnterMs + Hold - clock.Elapsed.TotalMilliseconds;
        Hovered = false;
        Step();
    }

    void Place()
    {
        var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        int p = App.I.S.Position, c = p % 3, r = p / 3, m = D(24);
        int x = c == 0 ? wa.Left + m : c == 1 ? wa.Left + (wa.Width - Width) / 2 : wa.Right - Width - m;
        int y = r == 0 ? wa.Top + m : r == 1 ? wa.Top + (wa.Height - Height) / 2 : wa.Bottom - Height - m;
        home = new Point(x, y);
        dir = r == 0 ? -1 : 1; // de cima entra descendo; do meio e de baixo, subindo
    }

    protected static double Ease(double x) => 1 - Math.Pow(1 - Math.Min(1, Math.Max(0, x)), 3);

    /// <summary>Enquanto devolver true, o aviso redesenha a cada quadro.</summary>
    protected virtual bool Animate(double t) => false;

    void Step()
    {
        if (Hovered && Elapsed > EnterMs) { clock.Restart(); skip = EnterMs; } // mouse em cima: não some
        double t = Elapsed, hold = Hold;

        double vis, slide;
        if (t < EnterMs) { vis = Ease(t / EnterMs); slide = 1 - vis; }
        else if (t < EnterMs + hold) { vis = 1; slide = 0; }
        else
        {
            double x = (t - EnterMs - hold) / ExitMs;
            if (x >= 1) { timer.Stop(); Hide(); OnHidden(); return; }
            vis = 1 - Ease(x); slide = 0;
        }

        Native.SetLayeredWindowAttributes(Handle, 0, (byte)(vis * 255), 2);
        Native.SetWindowPos(Handle, IntPtr.Zero, home.X, home.Y + (int)(slide * dir * D(18)), 0, 0, 0x15); // NOSIZE|NOZORDER|NOACTIVATE
        Invalidate();

        bool idle = t >= EnterMs && !Animate(t) && t < EnterMs + hold;
        timer.Interval = idle ? (int)Math.Max(15, Math.Min(IdleInterval, EnterMs + hold - t)) : 15;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        var bmp = surface.Get(Width, Height);
        using (var g = DibSurface.Open(bmp))
        {
            var s = Skin.Current;
            var rc = new RectangleF(0, 0, Width, Height);
            if (Acrylic && BackdropArt is Image art) { Blurred(g, art, rc); s.Tint(g, rc); }
            s.Background(g, rc, !Acrylic);
            if (BaseColor is Color bc) using (var b = new SolidBrush(Color.FromArgb(Acrylic ? 215 : 255, bc))) g.FillRectangle(b, rc);
            Render(g);
        }
        var hdc = e.Graphics.GetHdc();
        Native.BitBlt(hdc, 0, 0, Width, Height, surface.Dc, 0, 0, 0x00CC0020); // SRCCOPY mantém o canal alfa
        e.Graphics.ReleaseHdc(hdc);
    }

    protected abstract void Render(Graphics g);

    Image blurFor;
    Bitmap blur;

    /// <summary>
    /// Capa reduzida a poucos pixels e ampliada de novo: vira um borrão com as cores dela,
    /// que o acrílico mistura com o que está atrás da janela.
    /// </summary>
    void Blurred(Graphics g, Image art, RectangleF r)
    {
        if (blurFor != art)
        {
            blur?.Dispose();
            blur = new Bitmap(12, 12);
            using (var bg = Graphics.FromImage(blur))
            {
                bg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                float side = Math.Min(art.Width, art.Height);
                bg.DrawImage(art, new Rectangle(0, 0, 12, 12), new RectangleF((art.Width - side) / 2, (art.Height - side) / 2, side, side), GraphicsUnit.Pixel);
            }
            blurFor = art;
        }
        using var ia = new ImageAttributes();
        ia.SetWrapMode(WrapMode.TileFlipXY); // sem borda escura nas pontas
        ia.SetColorMatrix(new ColorMatrix { Matrix33 = 0.75f });
        var old = g.InterpolationMode;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.DrawImage(blur, Rectangle.Round(r), 0, 3.5f, 12, 5, GraphicsUnit.Pixel, ia); // faixa do meio, no formato da janela
        g.InterpolationMode = old;
    }

    protected override void OnMouseEnter(EventArgs e) { Hovered = true; base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { Hovered = false; base.OnMouseLeave(e); }
    protected override void Dispose(bool disposing) { surface.Dispose(); blur?.Dispose(); base.Dispose(disposing); }
}

/// <summary>Aviso de Caps/Num/Scroll Lock, com o interruptor deslizando até o novo estado.</summary>
sealed class LockOsd : Flyout
{
    public const int W = 320, H = 80;
    static readonly string[] Names = { "Caps Lock", "Num Lock", "Scroll Lock", "Modo avião" };
    const double KnobMs = 280;
    int kind;
    bool on;
    float knob;
    double knobFrom;

    public LockOsd() : base(W, H) { }

    protected override Color? BaseColor => OsdTint;

    public void Display(int kind, bool on)
    {
        this.kind = kind; this.on = on;
        Open(null);
    }

    protected override void OnOpen(bool wasOnScreen) => knobFrom = wasOnScreen ? EnterMs : 90;

    protected override bool Animate(double t)
    {
        double k = Ease((t - knobFrom) / KnobMs);
        knob = (float)(on ? k : 1 - k);
        return t < knobFrom + KnobMs;
    }

    protected override void Render(Graphics g) => Paint(g, Skin.Current, Width, Height, kind, on, knob);

    /// <summary>Também usado pelas prévias da tela de estilos.</summary>
    public static new void Paint(Graphics g, Skin s, float w, float h, int kind, bool on, float knob)
    {
        float p = D(16), k = h - 2 * p;
        var tile = new RectangleF(p, p, k, k);
        s.Tile(g, tile, on);
        var gc = s.TileFg(on);
        if (kind == 3) s.Glyph(g, "\uE709", 17f, gc, tile); // avião
        else if (kind == 2) s.Glyph(g, "", 17f, gc, tile);
        else s.Text(g, kind == 0 ? (on ? "A" : "a") : "1", s.Big(18f), gc, new RectangleF(tile.X, tile.Y - D(1), tile.Width, tile.Height), StringAlignment.Center, StringAlignment.Center);

        float sw = D(40), sh = D(20), tx = tile.Right + D(14), tw = w - tx - sw - p - D(10);
        s.Text(g, Names[kind], s.Title(11.5f), s.Fg, new RectangleF(tx, p - D(1), tw, k / 2), StringAlignment.Near, StringAlignment.Far);
        var sc = on ? s.Hi : s.Sub;
        float sy = p + k / 2 + D(2);
        float ix = kind == 3 ? 0 : D(16); // cadeado só nas teclas de bloqueio
        if (kind != 3) s.Text(g, on ? "" : "", F(IconFamily, 9f), sc, new RectangleF(tx, sy, D(16), D(18)), StringAlignment.Near, StringAlignment.Center);
        s.Text(g, on ? "Ativado" : "Desativado", s.Body(9.5f), sc, new RectangleF(tx + ix, sy, tw - ix, D(18)), StringAlignment.Near, StringAlignment.Center);
        s.Switch(g, new RectangleF(w - p - sw, (h - sh) / 2, sw, sh), knob);
    }
}

/// <summary>Player de mídia: capa, título, artista, progresso e botões. Clicável, fica aberto enquanto o mouse está em cima.</summary>
sealed class MediaFlyout : Flyout
{
    public const int W = 380, H = 128;
    const int Row = 30, Rows = 7, Header = 34, ListH = Header + Rows * Row + 10;
    // ids dos botões: 0 voltar, 1 play/pausa, 2 avançar, 3 aleatório, 4 repetir, 5 lista; 100+ = linha da lista
    int hot = -1, pressed = -1;
    bool listOpen;
    string source;        // "spotify", "ext" ou nulo (sem lista para este app)
    TrackList spotifyList;
    int scroll;
    TrackList ListShown => source == "spotify" ? spotifyList : source == "ext" ? App.I.Bridge.List : null;
    string note;          // aviso curto no lugar do tempo ("este app não deixa...")
    DateTime noteUntil;

    public MediaFlyout() : base(W, H) { }

    protected override bool ClickThrough => false;
    protected override double Hold => Math.Max(3000, App.I.S.Duration * 2);
    protected override int IdleInterval => App.I.Media.Current is { Playing: true, Art: null } ? Skin.FrameMs // capa vazia animada
        : App.I.Media.Current?.Playing == true || note != null ? 500 : int.MaxValue;

    public void Display(Point? at) => Open(at);
    protected override Image BackdropArt => App.I.Media.Current?.Art;

    string shownKey;
    Image shownArt;
    Bitmap fadeFrom;              // quadro da música anterior, sumindo por cima da nova
    readonly Stopwatch fade = new();
    const double FadeMs = 300;

    /// <summary>A música mudou: se o player está aberto, a troca de título e capa acontece com um fade curto.</summary>
    public new void Refresh()
    {
        var t = App.I.Media.Current;
        string key = t == null ? null : t.Title + "\n" + t.Artist;
        if (Visible && (key != shownKey || t?.Art != shownArt))
        {
            fadeFrom?.Dispose();
            fadeFrom = new Bitmap(LastFrame); // cópia: a superfície vai ser redesenhada
            fade.Restart();
            Kick();
        }
        bool songChanged = key != shownKey;
        shownKey = key; shownArt = t?.Art;
        if (songChanged) marquee.Restart();
        if (listOpen && songChanged) LoadList(); // a música atual na lista mudou
        if (Visible) Invalidate();
    }

    protected override bool Animate(double t) => fadeFrom != null || moving;
    readonly Stopwatch marquee = Stopwatch.StartNew(); // relógio do letreiro: zera a cada música
    bool moving;                                         // título ou artista correndo agora
    protected override void OnOpen(bool wasOnScreen) { if (!wasOnScreen) marquee.Restart(); }

    /// <summary>A música atual vem de uma aba com a extensão (o navegador sozinho não deixa mudar aleatório e repetir).</summary>
    static bool ViaExtension => App.I.Bridge.Matches(App.I.Media.Current);

    /// <summary>A música atual, com aleatório e repetir da extensão quando ela controla a aba.</summary>
    static NowPlaying Track()
    {
        var t = App.I.Media.Current;
        if (!ViaExtension) return t;
        var l = App.I.Bridge.List;
        var c = t.Copy();
        c.CanShuffle = c.CanRepeat = true;
        c.Shuffle = l.Shuffle == true;
        c.Repeat = l.Repeat;
        return c;
    }

    /// <summary>Tem lista para mostrar? Também decide o botão da lista no widget.</summary>
    public static bool ListAvailable(NowPlaying t) => ListSource(t) != null;

    /// <summary>De onde vem a lista da música atual: Spotify pela API ou a extensão do navegador.</summary>
    static string ListSource(NowPlaying t)
    {
        if (t == null) return null;
        if ((t.Source ?? "").IndexOf("spotify", StringComparison.OrdinalIgnoreCase) >= 0) return App.I.Spotify.Connected ? "spotify" : null;
        return App.I.Bridge.Matches(t) ? "ext" : null;
    }

    /// <summary>A extensão mandou outra fila.</summary>
    public void ListChanged()
    {
        if (listOpen && source != "spotify") { source = ListSource(App.I.Media.Current); FollowCurrent(); }
        if (Visible) Invalidate();
    }

    async void LoadList()
    {
        source = ListSource(App.I.Media.Current);
        if (source == "ext") App.I.Bridge.Request();
        else if (source == "spotify")
        {
            var l = await App.I.Spotify.Load();
            if (!listOpen) return;
            spotifyList = l;
        }
        FollowCurrent();
        Invalidate();
    }

    int followed = -2;
    /// <summary>Rola até a música que está tocando quando ela muda (sem brigar com a rolagem do usuário).</summary>
    void FollowCurrent()
    {
        var l = ListShown;
        if (l == null || l.Current == followed) return;
        followed = l.Current;
        if (l.Current >= 0) scroll = Math.Max(0, Math.Min(l.Current - 1, l.Items.Count - Rows));
    }

    public void ToggleList()
    {
        listOpen = !listOpen;
        SetHeight(D(listOpen ? H + ListH : H));
        if (listOpen) { followed = -2; LoadList(); }
    }

    protected override void OnHidden()
    {
        listOpen = false;
        Height = D(H);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (listOpen && e.Y > D(H) && ListShown is TrackList l)
        {
            scroll = Math.Max(0, Math.Min(scroll - Math.Sign(e.Delta) * 2, l.Items.Count - Rows));
            hot = Hit(e.Location);
            Invalidate();
        }
        else App.I.WheelVolume(e.Delta);
        base.OnMouseWheel(e);
    }

    /// <summary>Retângulo de cada botão, pelo id; vazio quando o botão não aparece.</summary>
    static RectangleF[] Buttons(float w, float h, bool list)
    {
        bool extra = App.I.S.ShuffleRepeat;
        int[] order = extra ? new[] { 3, 0, 1, 2, 4 } : new[] { 0, 1, 2 };
        float p = D(14), tx = h, bw = extra ? D(36) : D(40), bh = D(32), gap = extra ? D(4) : D(6), y = h - p - bh;
        float x = tx + (w - tx - p - (order.Length * bw + (order.Length - 1) * gap)) / 2;
        var r = new RectangleF[6];
        foreach (int id in order) { r[id] = new RectangleF(x, y, bw, bh); x += bw + gap; }
        if (list) r[5] = new RectangleF(w - p - D(28), p - D(4), D(28), D(28));
        return r;
    }

    bool HasList => listOpen || ListSource(App.I.Media.Current) != null;

    int Hit(Point pt)
    {
        var b = Buttons(Width, D(H), HasList);
        for (int i = 0; i < b.Length; i++) if (!b[i].IsEmpty && b[i].Contains(pt)) return i;
        if (listOpen && ListShown is TrackList l && pt.Y >= D(H + Header) && pt.Y < D(H + Header + Rows * Row))
        {
            int i = scroll + (pt.Y - D(H + Header)) / D(Row);
            if (i < l.Items.Count) return 100 + i;
        }
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.Location); if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = pressed = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { pressed = Hit(e.Location); Invalidate(); base.OnMouseDown(e); }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        int h = Hit(e.Location);
        if (h >= 0 && h == pressed)
        {
            var m = App.I.Media;
            switch (h)
            {
                case 0: m.Previous(); break;
                case 1: m.PlayPause(); break;
                case 2: m.Next(); break;
                case 3 or 4 when ViaExtension && App.I.Bridge.Outdated: Note("Atualize a extensão do GlowBar nas configurações"); break;
                case 3 when ViaExtension:
                    App.I.Bridge.Command("shuffle");
                    if (App.I.Bridge.List.Shuffle == null) Note("A fila foi embaralhada"); // no YouTube Music é uma ação, não fica ligado
                    break;
                case 4 when ViaExtension: App.I.Bridge.Command("repeat"); break;
                case 3: if (m.Current?.CanShuffle == true) m.ToggleShuffle(); else Note("Este app não deixa ativar o aleatório"); break;
                case 4: if (m.Current?.CanRepeat == true) m.CycleRepeat(); else Note("Este app não deixa mudar o repetir"); break;
                case 5: ToggleList(); break;
                default: PlayRow(h - 100); break;
            }
        }
        pressed = -1;
        Invalidate();
        base.OnMouseUp(e);
    }

    void Note(string text) { note = text; noteUntil = DateTime.UtcNow.AddSeconds(3.5); Kick(); }

    async void PlayRow(int i)
    {
        var l = ListShown;
        if (l == null || i >= l.Items.Count) return;
        if (source == "ext") { App.I.Bridge.Play(i); return; }
        if (await App.I.Spotify.Play(l, i) is string err) { Note(err); return; }
        await System.Threading.Tasks.Task.Delay(800); // o Spotify demora um pouco para refletir a troca
        if (listOpen) LoadList();
    }

    protected override void Render(Graphics g)
    {
        if (note != null && DateTime.UtcNow > noteUntil) note = null;
        moving = Paint(g, Skin.Current, Width, D(H), Track(), hot, pressed, note, HasList, listOpen, marquee.Elapsed.TotalSeconds);
        if (listOpen) PaintList(g, Skin.Current);
        if (fadeFrom == null) return;
        double x = fade.Elapsed.TotalMilliseconds / FadeMs;
        if (x >= 1) { fadeFrom.Dispose(); fadeFrom = null; return; }
        using var ia = new ImageAttributes();
        ia.SetColorMatrix(new ColorMatrix { Matrix33 = (float)(1 - Ease(x)) });
        int fh = Math.Min(fadeFrom.Height, D(H)); // só a parte de cima: a lista se atualiza sozinha
        g.DrawImage(fadeFrom, new Rectangle(0, 0, fadeFrom.Width, fh), 0, 0, fadeFrom.Width, fh, GraphicsUnit.Pixel, ia);
    }

    void PaintList(Graphics g, Skin s)
    {
        float p = D(14), top = D(H), w = Width;
        using (var pen = new Pen(Color.FromArgb(45, s.Fg))) g.DrawLine(pen, p, top, w - p, top);
        var l = ListShown;
        string head = source == null ? "Sem lista" : l == null ? "Carregando…" : l.Name ?? l.Service;
        s.Text(g, head, s.Title(10.5f), s.Fg, new RectangleF(p, top + D(4), w - 2 * p - D(100), D(Header - 6)));
        if (l != null) s.Text(g, l.Service, s.Body(8f), s.Sub, new RectangleF(w - p - D(100), top + D(4), D(100), D(Header - 6)), StringAlignment.Far);

        var body = new RectangleF(p, top + D(Header), w - 2 * p, D(Rows * Row));
        string msg = source == null
            ? (App.I.Media.Current?.Source ?? "").IndexOf("spotify", StringComparison.OrdinalIgnoreCase) >= 0
                ? "Conecte o Spotify nas configurações para ver a lista"
                : "Para YouTube Music e SoundCloud, instale a extensão do GlowBar no navegador (Configurações > Player de mídia)"
            : l?.Note ?? (l != null && l.Items.Count == 0 ? "A lista está vazia" : null);
        if (msg != null)
        {
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var b = new SolidBrush(s.Sub);
            g.DrawString(msg, s.Body(9f), b, RectangleF.Inflate(body, -D(16), -D(16)), sf);
            return;
        }
        if (l == null) return;

        for (int r = 0; r < Rows && scroll + r < l.Items.Count; r++)
        {
            int i = scroll + r;
            var it = l.Items[i];
            bool cur = i == l.Current, over = hot == 100 + i;
            var rc = new RectangleF(body.X - D(4), body.Y + r * D(Row) + D(1), body.Width + D(8), D(Row) - D(2));
            s.Row(g, rc, over || pressed == 100 + i, cur);
            var fg = cur ? s.Hi : s.Fg;
            if (cur) s.Glyph(g, "", 8f, s.Hi, new RectangleF(rc.X, rc.Y, D(28), rc.Height));
            else s.Text(g, (i + 1).ToString(), s.Body(8f), s.Sub, new RectangleF(rc.X, rc.Y, D(28), rc.Height), StringAlignment.Center);
            float tx = rc.X + D(30), tw = rc.Width - D(36), split = tw * 0.62f;
            s.Text(g, it.Title, s.Body(9.5f), fg, new RectangleF(tx, rc.Y, split, rc.Height));
            s.Text(g, it.Artist, s.Body(8.5f), s.Sub, new RectangleF(tx + split + D(8), rc.Y, tw - split - D(8), rc.Height));
        }

        if (l.Items.Count > Rows) // barrinha de rolagem
        {
            float track = body.Height, th = Math.Max(D(16), track * Rows / l.Items.Count), ty = body.Y + (track - th) * scroll / (l.Items.Count - Rows);
            using var b = new SolidBrush(Color.FromArgb(90, s.Sub));
            g.FillRectangle(b, w - D(5), ty, D(2), th);
        }
    }

    /// <returns>true se o título ou o artista estão correndo (precisa redesenhar).</returns>
    /// <param name="marquee">segundos do letreiro; negativo deixa o texto parado com reticências (prévias)</param>
    public static new bool Paint(Graphics g, Skin s, float w, float h, NowPlaying t, int hot, int pressed, string note = null, bool list = false, bool listOpen = false, double marquee = -1)
    {
        float p = D(14), a = h - 2 * p;
        var art = new RectangleF(p, p, a, a);
        s.Art(g, t?.Art, art, t?.Playing == true);

        float tx = art.Right + D(14), tw = w - tx - p - (list ? D(30) : 0);
        bool moving = false;
        var titleR = new RectangleF(tx, p - D(2), tw, D(24));
        var artistR = new RectangleF(tx, p + D(20), tw, D(20));
        if (t != null && marquee >= 0)
        {
            moving |= s.Marquee(g, t.Title, s.Title(12f), s.Fg, titleR, marquee);
            moving |= s.Marquee(g, t.Artist ?? "", s.Body(9.5f), s.Sub, artistR, marquee);
        }
        else
        {
            s.Text(g, t?.Title ?? "Nada tocando", s.Title(12f), s.Fg, titleR);
            s.Text(g, t != null ? t.Artist ?? "" : "Abra um app de música", s.Body(9.5f), s.Sub, artistR);
        }

        float bw = w - tx - p; // a barra de tempo usa a largura toda, até embaixo do botão da lista
        if (note != null) s.Text(g, note, s.Body(8f), s.Sub, new RectangleF(tx, p + D(46), bw, D(24)));
        else if (t != null && t.Duration > TimeSpan.Zero)
        {
            var now = t.Now;
            s.Bar(g, new RectangleF(tx, p + D(48), bw, D(4)), (float)(now.TotalSeconds / t.Duration.TotalSeconds));
            var tr = new RectangleF(tx, p + D(54), bw, D(16));
            s.Text(g, Time(now), s.Body(8f), s.Sub, tr);
            s.Text(g, Time(t.Duration), s.Body(8f), s.Sub, tr, StringAlignment.Far);
        }

        var b = Buttons(w, h, list);
        for (int i = 0; i < b.Length; i++)
        {
            if (b[i].IsEmpty) continue;
            if (i == 5) // lista: botão pequeno no canto, afundado enquanto a lista está aberta
            {
                s.Button(g, b[5], hot == 5, pressed == 5 || listOpen);
                s.Glyph(g, "", 10f, s.ButtonFg, b[5]);
                continue;
            }
            // repetir e aleatório se comportam como os outros botões; ligado aparece afundado, em todos os estilos
            bool on = t != null && (i == 3 ? t.CanShuffle && t.Shuffle : i == 4 && t.CanRepeat && t.Repeat != 0);
            if (t != null) s.Button(g, b[i], hot == i, pressed == i || on);
            string glyph = i switch
            {
                0 => "", 2 => "", 3 => "",
                4 => t?.Repeat == 1 ? "" : "",
                _ => t?.Playing == true ? "" : "",
            };
            s.Glyph(g, glyph, i == 1 ? 14f : 12f, t == null ? s.Sub : s.ButtonFg, b[i]);
            if (on)
            {
                float d = D(4);
                using var dot = new SolidBrush(s is FluentSkin ? Accent : s.ButtonFg);
                g.FillEllipse(dot, b[i].X + (b[i].Width - d) / 2, b[i].Bottom - d - D(1), d, d);
            }
        }
        return moving;
    }

    static string Time(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
}

/// <summary>
/// Música tocando dentro da barra de tarefas: capa, título, artista e play/pausa.
/// É uma janela por cima da barra (não filha dela, para nunca travar o Explorer) que se reposiciona
/// quando a barra muda e some em tela cheia.
/// </summary>
sealed class TaskbarWidget : Form
{
    readonly DibSurface surface = new();
    readonly Native.WinEventProc proc; // referência viva para o GC
    readonly IntPtr winHook, moveHook;
    readonly int taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
    bool hover;
    int hoverBtn = -1;                                   // 0 play/pausa, 1 lista
    readonly Timer tick = new() { Interval = 33 };       // só roda com o letreiro correndo
    readonly Timer recheck = new() { Interval = 500 };
    readonly Stopwatch marquee = Stopwatch.StartNew();
    string shownKey;

    public TaskbarWidget()
    {
        tick.Tick += (s, e) => Redraw();
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        proc = (h, ev, hwnd, obj, child, thread, time) =>
        {
            // troca de janela: a barra pode ter subido por cima. Janela da frente mudou de tamanho: pode ter ido para tela cheia (F11)
            if (ev == 3 || (obj == 0 && hwnd == Native.GetForegroundWindow())) { Sync(); recheck.Stop(); recheck.Start(); }
        };
        // o Alt+Tab e a própria barra ainda se mexem logo depois da troca de janela: confere de novo
        recheck.Tick += (s, e) => { recheck.Stop(); Sync(); };
        winHook = Native.SetWinEventHook(3, 3, IntPtr.Zero, proc, 0, 0, 0);                // EVENT_SYSTEM_FOREGROUND, fora do processo
        moveHook = Native.SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, proc, 0, 0, 0);     // EVENT_OBJECT_LOCATIONCHANGE
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x80 | 0x8 | 0x80000; // NOACTIVATE | TOOLWINDOW | TOPMOST | LAYERED (alfa por pixel)
            return cp;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; } // nunca ativa
        if (m.Msg == taskbarCreated) Sync();                  // Explorer reiniciou
        base.WndProc(ref m);
    }

    /// <summary>Barra de tarefas do monitor principal, se ela estiver embaixo, visível e sem app em tela cheia.</summary>
    static bool Taskbar(out Rectangle bar, out Rectangle tray)
    {
        bar = tray = Rectangle.Empty;
        var h = Native.FindWindow("Shell_TrayWnd", null);
        if (h == IntPtr.Zero || !Native.GetWindowRect(h, out var r)) return false;
        bar = r.ToRect();
        var t = Native.FindWindowEx(h, IntPtr.Zero, "TrayNotifyWnd", null);
        if (t != IntPtr.Zero && Native.GetWindowRect(t, out var tr)) tray = tr.ToRect();

        var abd = new Native.APPBARDATA { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.APPBARDATA>() };
        bool autoHide = ((long)Native.SHAppBarMessage(4, ref abd) & 1) != 0; // ABM_GETSTATE & ABS_AUTOHIDE
        // shortcut: barra com ocultar automaticamente não mostra o widget; dá para acompanhar a barra se alguém pedir
        var screen = Screen.PrimaryScreen.Bounds;
        return !autoHide && !Native.FullscreenApp()
            && bar.Bottom == screen.Bottom && bar.Width == screen.Width && bar.Height < screen.Height / 3;
    }

    /// <summary>Mostra, esconde ou reposiciona. <paramref name="redraw"/>: música, tema ou estilo mudaram.</summary>
    public void Sync(bool redraw = false)
    {
        var t = App.I.Media.Current;
        if (!App.I.S.Widget || t == null || !Taskbar(out var bar, out var tray))
        {
            if (Visible) Hide();
            tick.Stop();
            return;
        }
        int h = bar.Height - D(10), w = D(250), y = bar.Top + (bar.Height - h) / 2;
        int x = App.I.S.WidgetSide == 1 && !tray.IsEmpty ? tray.Left - w - D(8) : bar.Left + D(12);
        var nb = new Rectangle(x, y, w, h);
        string key = t.Title + "\n" + t.Artist;
        if (key != shownKey) { shownKey = key; marquee.Restart(); }
        if (redraw || nb != Bounds || !Visible) { Bounds = nb; Redraw(); } // arrastar janelas não custa redesenho
        if (!Visible) Show();
        Native.SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13); // volta para cima da barra
    }

    RectangleF Btn => new(Width - D(36), (Height - D(30)) / 2f, D(30), D(30));
    RectangleF ListBtn => new(Width - D(68), (Height - D(30)) / 2f, D(30), D(30));
    bool HasList => MediaFlyout.ListAvailable(App.I.Media.Current);
    int HitBtn(Point pt) => Btn.Contains(pt) ? 0 : HasList && ListBtn.Contains(pt) ? 1 : -1;

    void Redraw()
    {
        var t = App.I.Media.Current;
        if (t == null) return;
        var s = Skin.Current;
        var bmp = surface.Get(Width, Height);
        using (var g = DibSurface.Open(bmp))
        {
            s.WidgetBack(g, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), hover);
            float a = Height - D(8);
            s.Art(g, t.Art, new RectangleF(D(4), D(4), a, a), t.Playing);
            bool list = HasList;
            float tx = D(4) + a + D(8), tw = (list ? ListBtn.X : Btn.X) - tx - D(4);
            // no Fluent, o mesmo texto da barra do Windows: peso normal e espaçamento natural das letras (sem grid fit)
            bool fluent = s is FluentSkin;
            if (fluent) g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            double mt = marquee.Elapsed.TotalSeconds;
            bool moving = s.Marquee(g, t.Title, fluent ? s.Body(9f) : s.Title(9f), s.WidgetFg, new RectangleF(tx, D(3), tw, Height / 2f - D(2)), mt, StringAlignment.Far);
            moving |= s.Marquee(g, t.Artist ?? "", s.Body(8.5f), s.WidgetSub, new RectangleF(tx, Height / 2f, tw, Height / 2f - D(3)), mt, StringAlignment.Near);
            bool spin = t.Art == null && t.Playing;
            tick.Interval = moving ? 33 : Skin.FrameMs;
            tick.Enabled = moving || spin;
            if (hoverBtn == 0) s.Button(g, Btn, true, false);
            s.Glyph(g, t.Playing ? "" : "", 11f, hoverBtn == 0 && s is (XpSkin or SevenSkin) ? s.ButtonFg : s.WidgetFg, Btn); // botões claros pedem ícone escuro
            if (list)
            {
                if (hoverBtn == 1) s.Button(g, ListBtn, true, false);
                s.Glyph(g, "", 10f, hoverBtn == 1 && s is (XpSkin or SevenSkin) ? s.ButtonFg : s.WidgetFg, ListBtn);
            }
        }
        var pos = new Native.POINT { X = Left, Y = Top };
        var size = new Native.SIZE { W = Width, H = Height };
        var src = new Native.POINT();
        var blend = new Native.BLEND { Op = 0, Alpha = 255, Format = 1 }; // AC_SRC_ALPHA
        Native.UpdateLayeredWindow(Handle, IntPtr.Zero, ref pos, ref size, surface.Dc, ref src, 0, ref blend, 2); // ULW_ALPHA
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int b = HitBtn(e.Location);
        if (!hover || b != hoverBtn) { hover = true; hoverBtn = b; Redraw(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { hover = false; hoverBtn = -1; Redraw(); base.OnMouseLeave(e); }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            switch (HitBtn(e.Location))
            {
                case 0: App.I.Media.PlayPause(); break;
                case 1: App.I.ShowList(Bounds); break;
                default: App.I.TogglePlayer(Bounds); break;
            }
        }
        base.OnMouseUp(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e) { App.I.WheelVolume(e.Delta); base.OnMouseWheel(e); }

    protected override void Dispose(bool disposing)
    {
        if (winHook != IntPtr.Zero) Native.UnhookWinEvent(winHook);
        if (moveHook != IntPtr.Zero) Native.UnhookWinEvent(moveHook);
        surface.Dispose();
        tick.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>Aviso de volume no lugar do aviso do Windows (e de brilho da tela): ícone, porcentagem e barra.</summary>
sealed class VolumeFlyout : Flyout
{
    public const int W = 320, H = 72;
    float level;
    bool mute, bright;

    public VolumeFlyout() : base(W, H) { }

    protected override Color? BaseColor => OsdTint;

    public void Display(float level, bool mute, bool bright = false)
    {
        this.level = level; this.mute = mute; this.bright = bright;
        Open(null);
        Invalidate();
    }

    protected override void Render(Graphics g)
    {
        var s = Skin.Current;
        float p = D(14), k = Height - 2 * p;
        var tile = new RectangleF(p, p, k, k);
        s.Tile(g, tile, !mute);
        // alto-falante com X no mudo ou no 0%, e de 1 a 3 ondas conforme o volume sobe
        string icon = bright ? "\uE706" : mute || level < 0.005f ? "\uE74F" : level <= 0.33f ? "\uE993" : level <= 0.66f ? "\uE994" : "\uE995";
        s.Glyph(g, icon, 15f, s.TileFg(!mute), tile);

        float tx = tile.Right + D(14), tw = Width - tx - p - D(4);
        var row = new RectangleF(tx, p - D(2), tw, k / 2);
        s.Text(g, bright ? "Brilho" : "Volume", s.Title(11f), s.Fg, row);
        s.Text(g, mute ? "Mudo" : $"{Math.Round(level * 100)}%", s.Body(10f), mute ? s.Sub : s.Fg, row, StringAlignment.Far);
        s.Bar(g, new RectangleF(tx, p + k * 0.72f - D(2), tw, D(4)), mute ? 0 : level);
    }
}