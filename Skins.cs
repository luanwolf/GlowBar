using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static GlowBar.Theme;

namespace GlowBar;

/// <summary>
/// Visual dos avisos, do player e do widget. Cada estilo desenha as mesmas peças do seu jeito;
/// o layout é o mesmo em todos.
/// </summary>
abstract class Skin
{
    public static readonly Skin[] All = { new FluentSkin(), new UpdateSkin(), new AeroSkin(), new SevenSkin(), new EightSkin(), new XpSkin(),
        new ClassicSkin(), new DarkGlassSkin(), new MaterialSkin(), new TerminalSkin(), new VinylSkin() };
    public static Skin Current => All[App.I.S.Skin];
    public static readonly bool AcrylicOk = Environment.OSVersion.Version.Build >= 22621; // backdrop do sistema: Win11 22H2+

    public abstract string Name { get; }
    /// <summary>Papel de parede da época do estilo, atrás do player nas prévias (de cima para baixo). Nulo: o azul do tema.</summary>
    public virtual ColorBlend Wall => null;
    protected static ColorBlend Blend(params (int rgb, float at)[] stops)
    {
        var b = new ColorBlend(stops.Length);
        for (int i = 0; i < stops.Length; i++) { b.Colors[i] = H(stops[i].rgb); b.Positions[i] = stops[i].at; }
        return b;
    }
    public virtual int Corner => 2;          // DWMWA_WINDOW_CORNER_PREFERENCE: 1 reto, 2 redondo, 3 pouco redondo
    public virtual float Radius => D(8);     // o mesmo arredondamento, para as prévias
    public virtual bool Border => true;
    public virtual bool DarkFrame => Dark;

    public virtual Color Fg => Theme.Fg;
    public virtual Color Sub => FgSub;
    public virtual Color Hi => Accent;       // texto de destaque ("Ativado")
    public virtual Color ButtonFg => Fg;     // ícones dos botões do player
    public virtual Color TileFg(bool on) => on ? OnAccent : FgSub;
    public virtual Color WidgetFg => TaskbarLight ? H(0x1B1B1B) : Color.White;
    public virtual Color WidgetSub => TaskbarLight ? H(0x5D5D5D) : H(0xC8C8C8);

    public virtual Font Title(float pt) => SemiFont(pt);
    public virtual Font Big(float pt) => F(DisplayFamily, pt);
    public virtual Font Body(float pt) => UiFont(pt);

    /// <summary>Fundo da janela. <paramref name="opaque"/>: sem acrílico por trás (prévias ou Windows antigo).</summary>
    public abstract void Background(Graphics g, RectangleF r, bool opaque);
    /// <summary>Camada entre a capa desfocada e o fundo, para o texto continuar legível.</summary>
    public virtual void Tint(Graphics g, RectangleF r) { }
    public abstract void Tile(Graphics g, RectangleF r, bool on);
    public abstract void Switch(Graphics g, RectangleF r, float knob);
    public abstract void Button(Graphics g, RectangleF r, bool hover, bool down);
    public abstract void Bar(Graphics g, RectangleF r, float frac);
    public abstract void WidgetBack(Graphics g, RectangleF r, bool hover);

    public virtual void Text(Graphics g, string s, Font f, Color c, RectangleF r,
        StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center) => Draw.Text(g, s, f, c, r, h, v);

    /// <summary>
    /// Ícone centralizado pelo desenho de verdade, não pela caixa da fonte: a fonte de ícones tem
    /// espaço sobrando embaixo e o ícone ficava baixo dentro dos botões.
    /// </summary>
    public void Glyph(Graphics g, string glyph, float pt, Color c, RectangleF r)
    {
        var f = F(IconFamily, pt);
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        using (var p = new GraphicsPath())
        {
            p.AddString(glyph, f.FontFamily, (int)f.Style, f.SizeInPoints * g.DpiY / 72f, r, sf);
            var b = p.GetBounds();
            if (b.Width > 0) r.Offset(r.X + r.Width / 2 - (b.X + b.Width / 2), r.Y + r.Height / 2 - (b.Y + b.Height / 2));
        }
        Text(g, glyph, f, c, r, StringAlignment.Center, StringAlignment.Center);
    }

    /// <summary>
    /// Texto que não cabe corre devagar para a esquerda e volta pelo outro lado, como um letreiro, com as pontas
    /// sumindo suave. O que cabe fica parado. <paramref name="t"/>: segundos desde que este texto apareceu.
    /// Devolve true enquanto o texto corre (quem chama redesenha a cada quadro).
    /// </summary>
    public bool Marquee(Graphics g, string s, Font f, Color c, RectangleF r, double t, StringAlignment v = StringAlignment.Center)
    {
        s ??= "";
        float w = Draw.Measure(g, s, f);
        if (w <= r.Width) { Text(g, s, f, c, r, StringAlignment.Near, v); return false; }
        const double Pause = 2.5; // parado no começo, para dar tempo de ler
        float gap = D(36), loop = w + gap, speed = D(28);
        double phase = t % (Pause + loop / speed);
        float off = phase < Pause ? 0 : (float)((phase - Pause) * speed);
        int bw = (int)Math.Ceiling(r.Width), bh = (int)Math.Ceiling(r.Height);
        using var bmp = new Bitmap(bw, bh, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var bg = Graphics.FromImage(bmp))
        {
            bg.TextRenderingHint = g.TextRenderingHint;
            bg.SmoothingMode = g.SmoothingMode;
            Text(bg, s, f, c, new RectangleF(-off, 0, w + D(8), r.Height), StringAlignment.Near, v);
            Text(bg, s, f, c, new RectangleF(-off + loop, 0, w + D(8), r.Height), StringAlignment.Near, v);
        }
        FadeEdges(bmp, off > 0 ? D(14) : 0, D(14));
        g.DrawImage(bmp, new RectangleF(r.X, r.Y, bw, bh));
        return true;
    }

    /// <summary>Apaga as pontas aos poucos (bitmap pré-multiplicado: multiplicar os 4 canais basta).</summary>
    static void FadeEdges(Bitmap b, float left, float right)
    {
        var data = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadWrite, b.PixelFormat);
        var px = new byte[data.Stride * b.Height];
        System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, px.Length);
        for (int x = 0; x < b.Width; x++)
        {
            float k = Math.Min(left > 0 ? x / left : 1, right > 0 ? (b.Width - 1 - x) / right : 1);
            if (k >= 1) continue;
            k = Math.Max(0, k);
            for (int y = 0; y < b.Height; y++)
                for (int i = y * data.Stride + x * 4, n = i + 4; i < n; i++) px[i] = (byte)(px[i] * k);
        }
        System.Runtime.InteropServices.Marshal.Copy(px, 0, data.Scan0, px.Length);
        b.UnlockBits(data);
    }

    /// <summary>Destaque de uma linha da lista (passando o mouse ou tocando agora): véu da cor do texto, legível em todo estilo.</summary>
    public void Row(Graphics g, RectangleF r, bool hover, bool current)
    {
        int a = (current ? 34 : 0) + (hover ? 22 : 0);
        if (a == 0) return;
        Draw.Fill(g, A(a, Fg), r, Radius > 0 ? D(4) : 0);
    }

    public virtual float ArtRadius => D(6);

    /// <summary>Quadro da animação da capa vazia: 8 por segundo, em passos secos, para custar quase nada. 0 = parado.</summary>
    protected static int Frame;
    public const int FrameMs = 125;

    /// <param name="playing">anima o ícone da capa vazia (quem chama redesenha a cada <see cref="FrameMs"/>)</param>
    public void Art(Graphics g, Image art, RectangleF r, bool playing = false)
    {
        if (art == null)
        {
            Frame = playing ? (Environment.TickCount & int.MaxValue) / FrameMs : 0;
            Tile(g, r, false);
            var st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(r.X, r.Y);
            g.ScaleTransform(r.Width / 64f, r.Height / 64f);
            NoArt(g, TileFg(false), Hi);
            g.Restore(st);
            return;
        }
        using var clip = Draw.Round(r, ArtRadius);
        var old = g.Clip;
        g.SetClip(clip, CombineMode.Intersect);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        // corta para quadrado sem distorcer (capas de vídeo vêm em 16:9)
        float side = Math.Min(art.Width, art.Height);
        g.DrawImage(art, r, new RectangleF((art.Width - side) / 2, (art.Height - side) / 2, side, side), GraphicsUnit.Pixel);
        g.Clip = old;
        ArtFrame(g, r);
    }

    protected virtual void ArtFrame(Graphics g, RectangleF r) => Draw.Stroke(g, Color.FromArgb(30, 128, 128, 128), r, ArtRadius);

    /// <summary>Ícone no lugar da capa, desenhado num quadrado de 64 unidades. <paramref name="fg"/>: cor do ícone, <paramref name="hi"/>: destaque.</summary>
    protected virtual void NoArt(Graphics g, Color fg, Color hi) => Note(g, fg, 1);

    /// <summary>Duas colcheias ligadas, centradas no quadrado de 64; <paramref name="k"/> encolhe em volta do centro.</summary>
    protected static void Note(Graphics g, Color c, float k)
    {
        var st = g.Save();
        g.TranslateTransform(32 * (1 - k), 32 * (1 - k));
        g.ScaleTransform(k, k);
        // pula e balança no ritmo, em 4 passos
        int step = (Frame / 2) & 3;
        g.TranslateTransform(32, 44 - (step == 2 ? 3 : step == 0 ? 0 : 1.5f));
        g.RotateTransform(step == 1 ? -6 : step == 3 ? 6 : 0);
        g.TranslateTransform(-32, -44);
        using (var b = new SolidBrush(c))
        {
            g.FillEllipse(b, 18, 38, 12, 9);
            g.FillEllipse(b, 33, 34, 12, 9);
            g.FillRectangle(b, 27, 19, 3, 24);
            g.FillRectangle(b, 42, 15, 3, 24);
            g.FillPolygon(b, new[] { new PointF(27, 19), new PointF(45, 15), new PointF(45, 21), new PointF(27, 25) });
        }
        g.Restore(st);
    }

    /// <summary>CD com reflexo, para os estilos Aero, 7 e XP.</summary>
    protected static void Cd(Graphics g, Color fg, Color hi)
    {
        using (var b = new SolidBrush(A(90, hi))) g.FillEllipse(b, 14, 14, 36, 36);
        using (var b = new SolidBrush(A(140, Color.White))) g.FillPie(b, 14, 14, 36, 36, -90 + Frame % 8 * 45, 70); // o reflexo gira: o disco parece rodar
        using (var p = new Pen(A(170, fg), 1.5f)) { g.DrawEllipse(p, 14, 14, 36, 36); g.DrawEllipse(p, 27, 27, 10, 10); }
        using (var b = new SolidBrush(A(170, fg))) g.FillEllipse(b, 30.5f, 30.5f, 3, 3);
    }

    // utilidades para os estilos brilhantes
    protected static void Gradient(Graphics g, RectangleF r, float rad, Color top, Color bottom)
    {
        if (r.Width < 1 || r.Height < 1) return;
        using var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), top, bottom, LinearGradientMode.Vertical);
        using var p = Draw.Round(r, rad);
        g.FillPath(b, p);
    }

    /// <summary>Reflexo de vidro na metade de cima.</summary>
    protected static void Gloss(Graphics g, RectangleF r, float rad, int alphaTop, int alphaBottom)
    {
        var top = new RectangleF(r.X + 1, r.Y + 1, r.Width - 2, r.Height * 0.48f);
        Gradient(g, top, Math.Max(1, rad - 1), Color.FromArgb(alphaTop, Color.White), Color.FromArgb(alphaBottom, Color.White));
    }

    protected static Color A(int a, Color c) => Color.FromArgb(a, c);
}

/// <summary>Windows 11: acrílico do sistema, cor de destaque, cantos de 8 px.</summary>
sealed class FluentSkin : Skin
{
    public override string Name => "Fluent";

    public override void Background(Graphics g, RectangleF r, bool opaque)
    {
        if (opaque) g.Clear(Surface);
    }

    public override void Tint(Graphics g, RectangleF r)
    {
        using var b = new SolidBrush(A(Dark ? 120 : 150, Surface));
        g.FillRectangle(b, r);
    }

    public override void Tile(Graphics g, RectangleF r, bool on)
    {
        if (on) Draw.Fill(g, Accent, r, D(8));
        else { Draw.Fill(g, A(Dark ? 22 : 14, Theme.Fg), r, D(8)); Draw.Stroke(g, A(Dark ? 30 : 24, Theme.Fg), r, D(8)); }
    }

    public override void Switch(Graphics g, RectangleF r, float knob)
    {
        float h = r.Height;
        var a = Accent;
        Draw.Fill(g, Lerp(A(0, a), a, knob), r, h / 2);
        if (knob < 1) Draw.Stroke(g, A((int)(255 * (1 - knob)), FgSub), r, h / 2);
        float d = D(12), cx = r.X + h / 2 + (r.Width - h) * knob, cy = r.Y + h / 2;
        using var b = new SolidBrush(Lerp(FgSub, OnAccent, knob));
        g.FillEllipse(b, cx - d / 2, cy - d / 2, d, d);
    }

    public override void Button(Graphics g, RectangleF r, bool hover, bool down)
    {
        if (hover || down) Draw.Fill(g, A(down ? (Dark ? 12 : 8) : (Dark ? 22 : 14), Theme.Fg), r, D(4));
    }

    public override void Bar(Graphics g, RectangleF r, float frac)
    {
        Draw.Fill(g, A(Dark ? 50 : 40, Theme.Fg), r, r.Height / 2);
        if (frac > 0) Draw.Fill(g, Accent, new RectangleF(r.X, r.Y, Math.Max(r.Height, r.Width * frac), r.Height), r.Height / 2);
    }

    public override void WidgetBack(Graphics g, RectangleF r, bool hover)
    {
        // alfa 1 em vez de 0: pixel totalmente transparente não recebe clique
        Draw.Fill(g, hover ? A(TaskbarLight ? 14 : 20, TaskbarLight ? Color.Black : Color.White) : A(1, Color.Black), r, D(4));
    }
}

/// <summary>Frutiger Aero: vidro azul-piscina brilhante, bolhas e verde-limão.</summary>
sealed class AeroSkin : Skin
{
    static readonly Color Sky = H(0x34ABEB), Sea = H(0x1172C4) /* mais fundos: texto branco legível */, Lime = H(0x8DE23B), Leaf = H(0x2FA414);
    public override string Name => "Frutiger Aero";
    public override ColorBlend Wall => Blend((0x2C9BE6, 0), (0xBDEBFF, 0.6f), (0x8FD45A, 0.62f), (0x3E9A2C, 1));
    public override float Radius => D(8);
    public override bool DarkFrame => false;
    public override Color Fg => Color.White;
    public override Color Sub => A(225, Color.White);
    public override Color Hi => H(0xD8FFB0);
    public override Color TileFg(bool on) => Color.White;
    public override Color WidgetFg => Color.White;
    public override Color WidgetSub => A(225, Color.White);
    protected override void NoArt(Graphics g, Color fg, Color hi) => Cd(g, fg, H(0x5CCBF7));
    public override Font Title(float pt) => F("Segoe UI Semibold", pt);
    public override Font Big(float pt) => F("Segoe UI Semibold", pt);
    public override Font Body(float pt) => F("Segoe UI", pt);
    public override float ArtRadius => D(8);

    public override void Background(Graphics g, RectangleF r, bool opaque)
    {
        Gradient(g, r, 0, A(opaque ? 255 : 170, Sky), A(opaque ? 255 : 195, Sea));
        // faixa de luz e bolhas, a marca do estilo. Ficam no alto, no tamanho de um aviso: com a lista aberta,
        // a janela cresce e bolhas proporcionais à altura cobririam as músicas
        float h = Math.Min(r.Height, r.Width * 0.36f);
        float bottom = r.Y + h;
        Gradient(g, new RectangleF(r.X, r.Y, r.Width, h * 0.45f), 0, A(120, Color.White), A(15, Color.White));
        Bubble(g, r.Right - h * 0.55f, bottom - h * 0.35f, h * 0.42f);
        Bubble(g, r.Right - h * 0.95f, bottom - h * 0.18f, h * 0.2f);
        Bubble(g, r.Right - h * 0.2f, r.Y + h * 0.25f, h * 0.16f);
    }

    static void Bubble(Graphics g, float cx, float cy, float d)
    {
        var rc = new RectangleF(cx - d / 2, cy - d / 2, d, d);
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(rc);
            using var pb = new PathGradientBrush(path) { CenterColor = A(0, Color.White), SurroundColors = new[] { A(70, Color.White) } };
            g.FillPath(pb, path);
        }
        using (var pen = new Pen(A(90, Color.White), Math.Max(1, d / 40))) g.DrawEllipse(pen, rc);
        using var hl = new SolidBrush(A(140, Color.White));
        g.FillEllipse(hl, cx - d * 0.28f, cy - d * 0.34f, d * 0.22f, d * 0.14f);
    }

    public override void Text(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment h, StringAlignment v)
    {
        var shadow = r; shadow.Offset(0, Math.Max(1, D(1)));
        Draw.Text(g, s, f, A(c.A * 3 / 4, H(0x0A3D6B)), shadow, h, v);
        Draw.Text(g, s, f, c, r, h, v);
    }

    public override void Tile(Graphics g, RectangleF r, bool on)
    {
        float rad = r.Width / 2.6f;
        if (on) Gradient(g, r, rad, Lime, Leaf);
        else Gradient(g, r, rad, A(90, Color.White), A(30, Color.White));
        Gloss(g, r, rad, 190, 30);
        Draw.Stroke(g, A(170, Color.White), r, rad);
    }

    public override void Switch(Graphics g, RectangleF r, float knob)
    {
        float h = r.Height;
        Gradient(g, r, h / 2, Lerp(A(60, Color.White), Lime, knob), Lerp(A(25, Color.White), Leaf, knob));
        Gloss(g, r, h / 2, 170, 20);
        Draw.Stroke(g, A(180, Color.White), r, h / 2);
        float d = h - D(4), cx = r.X + h / 2 + (r.Width - h) * knob, cy = r.Y + h / 2;
        var orb = new RectangleF(cx - d / 2, cy - d / 2, d, d);
        Gradient(g, orb, d / 2, Color.White, H(0xBFE6FA));
        Draw.Stroke(g, A(160, H(0x1A6FA8)), orb, d / 2);
    }

    public override void Button(Graphics g, RectangleF r, bool hover, bool down)
    {
        var c = RectangleF.Inflate(r, -D(2), -D(2));
        float d = Math.Min(c.Width, c.Height);
        c = new RectangleF(c.X + (c.Width - d) / 2, c.Y + (c.Height - d) / 2, d, d);
        Gradient(g, c, d / 2, A(hover ? 130 : 70, Color.White), A(hover ? 40 : 15, Color.White));
        if (down) Draw.Fill(g, A(50, H(0x0A3D6B)), c, d / 2);
        Gloss(g, c, d / 2, 150, 10);
        Draw.Stroke(g, A(hover ? 200 : 120, Color.White), c, d / 2);
    }

    public override void Bar(Graphics g, RectangleF r, float frac)
    {
        var t = RectangleF.Inflate(r, 0, D(1));
        Gradient(g, t, t.Height / 2, A(50, H(0x0A3D6B)), A(80, Color.White));
        if (frac > 0)
        {
            var f = new RectangleF(t.X, t.Y, Math.Max(t.Height, t.Width * frac), t.Height);
            Gradient(g, f, t.Height / 2, Lime, Leaf);
            Gloss(g, f, t.Height / 2, 200, 40);
        }
    }

    public override void WidgetBack(Graphics g, RectangleF r, bool hover)
    {
        Gradient(g, r, r.Height / 2, A(hover ? 235 : 200, Sky), A(hover ? 245 : 215, Sea));
        Gloss(g, r, r.Height / 2, 150, 15);
        Draw.Stroke(g, A(190, Color.White), r, r.Height / 2);
    }
}

/// <summary>Windows 7: moldura de vidro com reflexos e painel branco por dentro, botões em relevo.</summary>
sealed class SevenSkin : Skin
{
    static readonly Color Ink = H(0x1E1E1E), Gray = H(0x5A5A5A), Blue = H(0x3C7FB1), Green1 = H(0x48DB48), Green2 = H(0x0FA81F);
    public override string Name => "Windows 7";
    public override ColorBlend Wall => Blend((0x08306B, 0), (0x2E8BD8, 0.5f), (0x0B4A8F, 1));
    public override int Corner => 3;
    public override float Radius => D(4);
    public override bool DarkFrame => false;
    public override Color Fg => Ink;
    public override Color Sub => Gray;
    public override Color Hi => H(0x16812A);
    public override Color TileFg(bool on) => on ? H(0x1C4C74) : H(0x444444);
    public override Color WidgetFg => Color.White;
    public override Color WidgetSub => A(215, Color.White);
    protected override void NoArt(Graphics g, Color fg, Color hi) => Cd(g, fg, Blue);
    public override Font Title(float pt) => F("Segoe UI", pt, FontStyle.Bold);
    public override Font Big(float pt) => F("Segoe UI", pt);
    public override Font Body(float pt) => F("Segoe UI", pt);
    public override float ArtRadius => D(2);

    public override void Background(Graphics g, RectangleF r, bool opaque)
    {
        // vidro azulado com reflexos diagonais
        Gradient(g, r, 0, A(opaque ? 255 : 150, H(0x8CB4DC)), A(opaque ? 255 : 175, H(0x4F86BD)));
        using (var streak = new GraphicsPath())
        {
            streak.AddPolygon(new[] { new PointF(r.X + r.Width * 0.30f, r.Y), new PointF(r.X + r.Width * 0.42f, r.Y), new PointF(r.X + r.Width * 0.22f, r.Bottom), new PointF(r.X + r.Width * 0.10f, r.Bottom) });
            using var b = new SolidBrush(A(35, Color.White));
            g.FillPath(b, streak);
        }
        // painel branco onde fica o conteúdo
        var panel = RectangleF.Inflate(r, -D(6), -D(6));
        Gradient(g, panel, D(3), A(opaque ? 245 : 205, Color.White), A(opaque ? 245 : 215, H(0xE9EFF7)));
        Draw.Stroke(g, A(200, H(0x7393B8)), panel, D(3));
        Draw.Stroke(g, A(160, Color.White), RectangleF.Inflate(r, -0.5f, -0.5f), D(4));
    }

    public override void Tile(Graphics g, RectangleF r, bool on) => Bevel(g, r, on, false);

    /// <summary>Botão em relevo do Win7: metade de cima clara, de baixo mais escura.</summary>
    static void Bevel(Graphics g, RectangleF r, bool on, bool hover)
    {
        float rad = D(3);
        var top = new RectangleF(r.X, r.Y, r.Width, r.Height / 2);
        var bottom = new RectangleF(r.X, r.Y + r.Height / 2, r.Width, r.Height / 2);
        if (on || hover)
        {
            Gradient(g, r, rad, H(0xEAF6FD), H(0xA7D9F5));
            Gradient(g, bottom, 0, H(0xBEE6FD), H(0xA7D9F5));
        }
        else
        {
            Gradient(g, r, rad, H(0xF2F2F2), H(0xCFCFCF));
            Gradient(g, bottom, 0, H(0xDDDDDD), H(0xCFCFCF));
        }
        Gradient(g, top, 0, A(140, Color.White), A(40, Color.White));
        Draw.Stroke(g, on || hover ? Blue : H(0x707070), r, rad);
        Draw.Stroke(g, A(180, Color.White), RectangleF.Inflate(r, -1, -1), rad - 1);
    }

    public override void Switch(Graphics g, RectangleF r, float knob)
    {
        // trilho de barra de progresso, que enche de verde
        Draw.Fill(g, H(0xE6E6E6), r, D(2));
        if (knob > 0)
        {
            var f = new RectangleF(r.X, r.Y, r.Width * knob, r.Height);
            Gradient(g, f, D(2), Green1, Green2);
            Gloss(g, f, D(2), 170, 60);
        }
        Draw.Stroke(g, H(0xBCBCBC), r, D(2));
        float w = D(12);
        var thumb = new RectangleF(r.X + (r.Width - w) * knob, r.Y - D(2), w, r.Height + D(4));
        Bevel(g, thumb, false, false);
    }

    public override void Button(Graphics g, RectangleF r, bool hover, bool down)
    {
        if (hover || down) Bevel(g, r, down, hover);
    }

    public override void Bar(Graphics g, RectangleF r, float frac)
    {
        var t = RectangleF.Inflate(r, 0, D(2));
        Draw.Fill(g, H(0xE6E6E6), t, D(2));
        if (frac > 0)
        {
            var f = new RectangleF(t.X, t.Y, t.Width * frac, t.Height);
            Gradient(g, f, D(2), Green1, Green2);
            Gloss(g, f, D(2), 170, 60);
        }
        Draw.Stroke(g, H(0xBCBCBC), t, D(2));
    }

    public override void WidgetBack(Graphics g, RectangleF r, bool hover)
    {
        // botão de vidro da barra de tarefas do Win7
        Gradient(g, r, D(3), A(hover ? 110 : 70, Color.White), A(hover ? 45 : 20, Color.White));
        Gloss(g, r, D(3), hover ? 90 : 60, 5);
        Draw.Stroke(g, A(150, Color.Black), r, D(3));
        Draw.Stroke(g, A(hover ? 170 : 110, Color.White), RectangleF.Inflate(r, -1, -1), D(2));
    }
}

/// <summary>Windows 8: cor sólida, cantos retos, sem brilho, letras finas.</summary>
sealed class EightSkin : Skin
{
    public override string Name => "Windows 8";
    public override ColorBlend Wall => Blend((0x004650, 0), (0x00808C, 1));
    public override int Corner => 1;
    public override float Radius => 0;
    public override bool Border => false;
    public override bool DarkFrame => true;
    public override Color Fg => Color.White;
    public override Color Sub => A(205, Color.White);
    public override Color Hi => Color.White;
    public override Color TileFg(bool on) => on ? AccentBase : Color.White;
    public override Color WidgetFg => Color.White;
    public override Color WidgetSub => A(205, Color.White);
    protected override void NoArt(Graphics g, Color fg, Color hi)
    {
        using (var p = new Pen(fg, 2)) g.DrawRectangle(p, 16, 16, 32, 32);
        Note(g, fg, 0.7f);
    }
    public override Font Title(float pt) => F("Segoe UI", pt);
    public override Font Big(float pt) => F("Segoe UI Light", pt + 2);
    public override Font Body(float pt) => F("Segoe UI", pt);
    public override float ArtRadius => 0;

    public override void Background(Graphics g, RectangleF r, bool opaque)
    {
        using var b = new SolidBrush(A(opaque ? 255 : 185, AccentBase));
        g.FillRectangle(b, r);
    }

    public override void Tile(Graphics g, RectangleF r, bool on)
    {
        using var b = new SolidBrush(on ? Color.White : A(40, Color.White));
        g.FillRectangle(b, r);
        if (!on) { using var p = new Pen(Color.White, D(2)); g.DrawRectangle(p, r.X + D(1), r.Y + D(1), r.Width - D(2), r.Height - D(2)); }
    }

    protected override void ArtFrame(Graphics g, RectangleF r) { }

    public override void Switch(Graphics g, RectangleF r, float knob)
    {
        // interruptor do Win8: trilho retangular e polegar estreito
        using (var p = new Pen(Color.White, D(2))) g.DrawRectangle(p, r.X + D(1), r.Y + D(1), r.Width - D(2), r.Height - D(2));
        float inset = D(4), w = D(10), tx = r.X + (r.Width - w) * knob;
        float fill = tx - inset - (r.X + inset); // preenchimento até um respiro antes do polegar
        if (fill > 0) using (var b = new SolidBrush(A((int)(255 * knob), Color.White))) g.FillRectangle(b, r.X + inset, r.Y + inset, fill, r.Height - 2 * inset);
        using var t = new SolidBrush(Lerp(Color.White, H(0x1D1D1D), knob));
        g.FillRectangle(t, tx, r.Y, w, r.Height);
    }

    public override void Button(Graphics g, RectangleF r, bool hover, bool down)
    {
        if (!hover && !down) return;
        using var b = new SolidBrush(A(down ? 70 : 40, Color.White));
        g.FillRectangle(b, r);
    }

    public override void Bar(Graphics g, RectangleF r, float frac)
    {
        using (var b = new SolidBrush(A(70, Color.White))) g.FillRectangle(b, r);
        using var f = new SolidBrush(Color.White);
        g.FillRectangle(f, r.X, r.Y, r.Width * frac, r.Height);
    }

    public override void WidgetBack(Graphics g, RectangleF r, bool hover)
    {
        using var b = new SolidBrush(hover ? ControlPaint.Light(AccentBase, 0.15f) : AccentBase);
        g.FillRectangle(b, r);
    }
}

/// <summary>Windows XP (Luna): azul da barra de título, botões prateados, progresso verde em blocos.</summary>
sealed class XpSkin : Skin
{
    static readonly Color Navy = H(0x003C74), Shadow = H(0x0A246A), Green1 = H(0xA6EB9B), Green2 = H(0x2DB51F);
    public override string Name => "Windows XP";
    public override ColorBlend Wall => Blend((0x2F6FD0, 0), (0x9FD0FF, 0.58f), (0x6DB33F, 0.6f), (0x2F7417, 1));
    public override int Corner => 3;
    public override float Radius => D(4);
    public override bool Border => false;
    public override bool DarkFrame => false;
    public override Color Fg => Color.White;
    public override Color Sub => H(0xD6E4FF);
    public override Color Hi => H(0xC4F5B4);
    public override Color ButtonFg => H(0x1B2F6B);
    public override Color TileFg(bool on) => on ? Color.White : H(0x1B2F6B);
    public override Color WidgetFg => Color.White;
    public override Color WidgetSub => H(0xD6E4FF);
    protected override void NoArt(Graphics g, Color fg, Color hi) => Cd(g, fg, H(0x3A6EA5));
    public override Font Title(float pt) => F("Trebuchet MS", pt, FontStyle.Bold);
    public override Font Big(float pt) => F("Trebuchet MS", pt, FontStyle.Bold);
    public override Font Body(float pt) => F("Tahoma", pt - 0.5f);
    public override float ArtRadius => D(2);

    public override void Background(Graphics g, RectangleF r, bool opaque)
    {
        int a = opaque ? 255 : 195;
        using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), Color.Black, Color.Black, LinearGradientMode.Vertical))
        {
            // degradê da barra de título do Luna: claro em cima, azul forte no meio, mais escuro embaixo
            b.InterpolationColors = new ColorBlend
            {
                Colors = new[] { A(a, H(0x3D95FF)), A(a, H(0x0A61E9)), A(a, H(0x0055E5)), A(a, H(0x0046CF)) },
                Positions = new[] { 0f, 0.12f, 0.6f, 1f },
            };
            g.FillRectangle(b, r);
        }
        using (var hl = new Pen(A(150, Color.White))) g.DrawLine(hl, r.X + D(3), r.Y + 1, r.Right - D(3), r.Y + 1);
        using var edge = new Pen(H(0x0831D9));
        g.DrawRectangle(edge, r.X, r.Y, r.Width - 1, r.Height - 1);
    }

    public override void Text(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment h, StringAlignment v)
    {
        if (c.R > 200 && c.B > 200) // texto claro sobre o azul ganha a sombra do título do XP
        {
            var sh = r; sh.Offset(Math.Max(1, D(1)), Math.Max(1, D(1)));
            Draw.Text(g, s, f, A(c.A * 3 / 4, Shadow), sh, h, v);
        }
        Draw.Text(g, s, f, c, r, h, v);
    }

    /// <summary>Botão prateado do XP; no hover ganha a borda laranja por dentro.</summary>
    static void Silver(Graphics g, RectangleF r, float rad, bool hover, bool down)
    {
        Gradient(g, r, rad, down ? H(0xE3E2DA) : Color.White, down ? H(0xF4F3EE) : H(0xE3E0D6));
        Draw.Stroke(g, Navy, r, rad);
        if (hover && !down) Draw.Stroke(g, H(0xF8B636), RectangleF.Inflate(r, -D(1.5f), -D(1.5f)), Math.Max(1, rad - 1), D(2));
    }

    public override void Tile(Graphics g, RectangleF r, bool on)
    {
        if (!on) { Silver(g, r, D(4), false, false); return; }
        // verde do botão Iniciar
        Gradient(g, r, D(6), H(0x5EC65E), H(0x2C8E2C));
        Gloss(g, r, D(6), 90, 10);
        Draw.Stroke(g, H(0x1E6B1E), r, D(6));
    }

    static void Blocks(Graphics g, RectangleF r, float frac)
    {
        float bw = D(6), gap = D(2), x = r.X + D(2), end = r.X + D(2) + (r.Width - D(4)) * frac;
        var row = new RectangleF(0, r.Y + D(2), 0, r.Height - D(4));
        if (row.Height < 1) return;
        using var b = new LinearGradientBrush(new RectangleF(row.X, row.Y - 1, 1, row.Height + 2), Green1, Green2, LinearGradientMode.Vertical);
        for (; x < end; x += bw + gap) g.FillRectangle(b, x, row.Y, Math.Min(bw, end - x), row.Height);
    }

    public override void Switch(Graphics g, RectangleF r, float knob)
    {
        Gradient(g, r, D(3), H(0xF4F3EE), H(0xDCD9CF));
        float w = D(14), tx = r.X + (r.Width - w) * knob;
        if (knob > 0) Blocks(g, new RectangleF(r.X, r.Y, tx - r.X + D(1), r.Height), 1);
        Draw.Stroke(g, Navy, r, D(3));
        // polegar azul da barra de rolagem do XP
        var t = new RectangleF(tx, r.Y, w, r.Height);
        Gradient(g, t, D(2), H(0xC9DAFD), H(0x9DBBF5));
        Draw.Stroke(g, H(0x7D9DE6), t, D(2));
        Draw.Stroke(g, A(200, Color.White), RectangleF.Inflate(t, -1, -1), D(1));
    }

    public override void Button(Graphics g, RectangleF r, bool hover, bool down) =>
        Silver(g, RectangleF.Inflate(r, -D(2), -D(1)), D(3), hover, down);

    public override void Bar(Graphics g, RectangleF r, float frac)
    {
        var t = RectangleF.Inflate(r, 0, D(3));
        Draw.Fill(g, Color.White, t, D(2));
        Blocks(g, t, frac);
        Draw.Stroke(g, H(0x686868), t, D(2));
    }

    public override void WidgetBack(Graphics g, RectangleF r, bool hover)
    {
        // botão da barra de tarefas do XP
        Gradient(g, r, D(3), hover ? H(0x6AAEFF) : H(0x4D9BFF), hover ? H(0x3A80F0) : H(0x2463DB));
        Gloss(g, r, D(3), 70, 5);
        Draw.Stroke(g, A(200, H(0x0E3AA0)), r, D(3));
    }
}

/// <summary>Clássico 98: cinza com bordas em relevo de 1 px, azul-marinho nos destaques.</summary>
sealed class ClassicSkin : Skin
{
    static readonly Color Face = H(0xC0C0C0), Shade = H(0x808080), Darkest = H(0x404040), Navy = H(0x000080);
    public override string Name => "Clássico 98";
    public override ColorBlend Wall => Blend((0x008080, 0), (0x008080, 1));
    public override int Corner => 1;
    public override float Radius => 0;
    public override bool Border => false;
    public override bool DarkFrame => false;
    public override Color Fg => Color.Black;
    public override Color Sub => Darkest;
    public override Color Hi => Navy;
    public override Color ButtonFg => Color.Black;
    public override Color TileFg(bool on) => on ? Color.White : Color.Black;
    public override Color WidgetFg => Color.Black;
    public override Color WidgetSub => Darkest;
    protected override void NoArt(Graphics g, Color fg, Color hi)
    {
        // nota em pixels grandes, como os ícones de 16 cores
        using var b = new SolidBrush(Navy);
        g.TranslateTransform(0, (Frame / 2 & 1) * -4); // pula de bloco em bloco
        g.FillRectangle(b, 20, 38, 12, 8); g.FillRectangle(b, 22, 36, 8, 12); g.FillRectangle(b, 28, 16, 4, 26);
        g.FillRectangle(b, 32, 18, 6, 4); g.FillRectangle(b, 36, 22, 4, 10);
    }
    public override Font Title(float pt) => F("Tahoma", pt, FontStyle.Bold);
    public override Font Big(float pt) => F("Tahoma", pt, FontStyle.Bold);
    public override Font Body(float pt) => F("Tahoma", pt - 0.5f);
    public override float ArtRadius => 0;

    /// <summary>Relevo de duas linhas: claro em cima e à esquerda, escuro embaixo e à direita (invertido quando afundado).</summary>
    static void Bevel(Graphics g, RectangleF r, bool sunken, Color? fill)
    {
        if (fill is Color c) using (var b = new SolidBrush(c)) g.FillRectangle(b, r);
        var old = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.None; // linhas de 1 px nítidas
        float w = Math.Max(1, (int)D(1));
        Edge(g, sunken ? Shade : Color.White, sunken ? Color.White : Darkest, r, w);
        Edge(g, sunken ? Darkest : Face, sunken ? Face : Shade, RectangleF.Inflate(r, -w, -w), w);
        g.SmoothingMode = old;
    }

    static void Edge(Graphics g, Color tl, Color br, RectangleF r, float w)
    {
        using var a = new SolidBrush(tl);
        using var b = new SolidBrush(br);
        g.FillRectangle(a, r.X, r.Y, r.Width, w);
        g.FillRectangle(a, r.X, r.Y, w, r.Height);
        g.FillRectangle(b, r.X, r.Bottom - w, r.Width, w);
        g.FillRectangle(b, r.Right - w, r.Y, w, r.Height);
    }

    public override void Background(Graphics g, RectangleF r, bool opaque) => Bevel(g, r, false, Face);

    public override void Tile(Graphics g, RectangleF r, bool on)
    {
        if (on) { using var b = new SolidBrush(Navy); g.FillRectangle(b, r); }
        else Bevel(g, r, false, Face);
    }

    public override void Switch(Graphics g, RectangleF r, float knob)
    {
        Bevel(g, r, true, Color.White);
        float w = D(12), tx = r.X + D(2) + (r.Width - D(4) - w) * knob;
        if (knob > 0) using (var b = new SolidBrush(Navy)) g.FillRectangle(b, r.X + D(2), r.Y + D(2), tx - r.X - D(2), r.Height - D(4));
        Bevel(g, new RectangleF(tx, r.Y + D(1), w, r.Height - D(2)), false, Face);
    }

    public override void Button(Graphics g, RectangleF r, bool hover, bool down) =>
        Bevel(g, RectangleF.Inflate(r, -D(2), -D(1)), down, hover && !down ? H(0xD4D4D4) : Face);

    public override void Bar(Graphics g, RectangleF r, float frac)
    {
        var t = RectangleF.Inflate(r, 0, D(3));
        Bevel(g, t, true, Color.White);
        float bw = D(6), gap = D(2), x = t.X + D(3), end = t.X + D(3) + (t.Width - D(6)) * frac;
        using var b = new SolidBrush(Navy);
        for (; x < end; x += bw + gap) g.FillRectangle(b, x, t.Y + D(3), Math.Min(bw, end - x), t.Height - D(6));
    }

    public override void WidgetBack(Graphics g, RectangleF r, bool hover) => Bevel(g, r, hover, Face);

    protected override void ArtFrame(Graphics g, RectangleF r) => Bevel(g, r, true, null);
}

/// <summary>Vidro escuro: preto brilhante de aparelho de som, ciano nos destaques e botões redondos.</summary>
sealed class DarkGlassSkin : Skin
{
    static readonly Color Ink = H(0x0D0F12), Coal = H(0x1B1F25), Steel = H(0x2A3038), Cyan = H(0x4FC3F7), Deep = H(0x1E5F8A);
    public override string Name => "Vidro escuro";
    public override ColorBlend Wall => Blend((0x1A1030, 0), (0x55288A, 1));
    public override float Radius => D(8);
    public override bool DarkFrame => true;
    public override Color Fg => H(0xE8EEF5);
    public override Color Sub => H(0x8B96A3);
    public override Color Hi => Cyan;
    public override Color ButtonFg => H(0xE8EEF5);
    public override Color TileFg(bool on) => on ? Color.White : H(0x8B96A3);
    public override Color WidgetFg => Color.White;
    public override Color WidgetSub => H(0xA8B3BF);
    protected override void NoArt(Graphics g, Color fg, Color hi)
    {
        using var p = new Pen(Cyan, 2.4f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        // a onda muda de altura a cada quadro, como um medidor de áudio
        float k = new[] { 1f, 0.55f, 0.8f, 0.35f, 0.9f, 0.6f }[Frame % 6], j = new[] { 1f, 0.7f, 0.4f, 0.9f, 0.5f, 0.8f }[Frame % 6];
        g.DrawLines(p, new[] { new PointF(14, 32), new PointF(20, 32), new PointF(24, 32 - 10 * k), new PointF(30, 32 + 12 * j), new PointF(35, 32 - 4 * j), new PointF(39, 32 + 4 * k), new PointF(42, 32), new PointF(50, 32) });
    }

    public override void Background(Graphics g, RectangleF r, bool opaque)
    {
        Gradient(g, r, 0, A(opaque ? 255 : 220, Coal), A(opaque ? 255 : 235, Ink));
        Gloss(g, new RectangleF(r.X, r.Y, r.Width, Math.Min(r.Height, D(128))), 0, 26, 0);
        Draw.Stroke(g, A(140, H(0x3A4048)), RectangleF.Inflate(r, -0.5f, -0.5f), D(8));
    }

    public override void Tile(Graphics g, RectangleF r, bool on)
    {
        float rad = D(8);
        if (on) Gradient(g, r, rad, Cyan, Deep);
        else Gradient(g, r, rad, Steel, Coal);
        Gloss(g, r, rad, on ? 110 : 40, 0);
        Draw.Stroke(g, on ? A(200, Cyan) : A(160, H(0x3A4048)), r, rad);
    }

    public override void Switch(Graphics g, RectangleF r, float knob)
    {
        float h = r.Height;
        Gradient(g, r, h / 2, Lerp(Ink, Deep, knob), Lerp(Coal, H(0x164A6C), knob));
        Draw.Stroke(g, Lerp(H(0x3A4048), Cyan, knob), r, h / 2);
        float d = h - D(4), cx = r.X + h / 2 + (r.Width - h) * knob, cy = r.Y + h / 2;
        var orb = new RectangleF(cx - d / 2, cy - d / 2, d, d);
        Gradient(g, orb, d / 2, H(0xF2F6FA), H(0xA9B4C0));
    }

    public override void Button(Graphics g, RectangleF r, bool hover, bool down)
    {
        if (!hover && !down) return;
        var c = RectangleF.Inflate(r, -D(2), -D(2));
        float d = Math.Min(c.Width, c.Height);
        c = new RectangleF(c.X + (c.Width - d) / 2, c.Y + (c.Height - d) / 2, d, d);
        Gradient(g, c, d / 2, down ? Coal : H(0x353C46), down ? Ink : Coal);
        Gloss(g, c, d / 2, down ? 10 : 50, 0);
        Draw.Stroke(g, A(down ? 120 : 200, Cyan), c, d / 2);
    }

    public override void Bar(Graphics g, RectangleF r, float frac)
    {
        Draw.Fill(g, Steel, r, r.Height / 2);
        if (frac > 0) Gradient(g, new RectangleF(r.X, r.Y, Math.Max(r.Height, r.Width * frac), r.Height), r.Height / 2, H(0x8FDcFb), Cyan);
    }

    public override void WidgetBack(Graphics g, RectangleF r, bool hover)
    {
        Gradient(g, r, D(4), hover ? H(0x353C46) : Steel, hover ? Coal : Ink);
        Gloss(g, r, D(4), 40, 0);
        Draw.Stroke(g, A(hover ? 200 : 110, hover ? Cyan : H(0x4A525C)), r, D(4));
    }
}

/// <summary>Material: superfície lilás clara, tudo arredondado, roxo nos destaques.</summary>
sealed class MaterialSkin : Skin
{
    static readonly Color Surf = H(0xF3EDF7), Prim = H(0x6750A4), Cont = H(0xE8DEF8), OnSurf = H(0x1D1B20), Var = H(0x625B71);
    public override string Name => "Material";
    public override ColorBlend Wall => Blend((0x283593, 0), (0x00897B, 1));
    public override float Radius => D(8);
    public override bool Border => false;
    public override bool DarkFrame => false;
    public override Color Fg => OnSurf;
    public override Color Sub => Var;
    public override Color Hi => Prim;
    public override Color ButtonFg => OnSurf;
    public override Color TileFg(bool on) => on ? Color.White : Prim;
    public override Color WidgetFg => OnSurf;
    public override Color WidgetSub => Var;
    protected override void NoArt(Graphics g, Color fg, Color hi)
    {
        using (var b = new SolidBrush(Prim)) g.FillEllipse(b, 14, 14, 36, 36);
        Note(g, Color.White, 0.68f);
    }
    public override float ArtRadius => D(12);

    public override void Background(Graphics g, RectangleF r, bool opaque)
    {
        using var b = new SolidBrush(A(opaque ? 255 : 240, Surf));
        g.FillRectangle(b, r);
    }

    public override void Tile(Graphics g, RectangleF r, bool on) => Draw.Fill(g, on ? Prim : Cont, r, r.Height / 3);

    public override void Switch(Graphics g, RectangleF r, float knob)
    {
        float h = r.Height;
        Draw.Fill(g, Lerp(Cont, Prim, knob), r, h / 2);
        if (knob < 1) Draw.Stroke(g, A((int)(255 * (1 - knob)), H(0x79747E)), r, h / 2, D(1.5f));
        float d = D(8) + D(8) * knob, cx = r.X + h / 2 + (r.Width - h) * knob, cy = r.Y + h / 2;
        using var b = new SolidBrush(Lerp(H(0x79747E), Color.White, knob));
        g.FillEllipse(b, cx - d / 2, cy - d / 2, d, d);
    }

    public override void Button(Graphics g, RectangleF r, bool hover, bool down)
    {
        if (hover || down) Draw.Fill(g, A(down ? 46 : 26, Prim), r, Math.Min(r.Width, r.Height) / 2);
    }

    public override void Bar(Graphics g, RectangleF r, float frac)
    {
        var t = RectangleF.Inflate(r, 0, D(0.5f));
        Draw.Fill(g, Cont, t, t.Height / 2);
        if (frac > 0) Draw.Fill(g, Prim, new RectangleF(t.X, t.Y, Math.Max(t.Height, t.Width * frac), t.Height), t.Height / 2);
    }

    public override void WidgetBack(Graphics g, RectangleF r, bool hover) => Draw.Fill(g, hover ? Cont : Surf, r, r.Height / 2);

    protected override void ArtFrame(Graphics g, RectangleF r) { }
}

/// <summary>Terminal: fósforo verde sobre preto, letra monoespaçada e linhas de varredura.</summary>
sealed class TerminalSkin : Skin
{
    static readonly Color Phos = H(0x33FF66), Dim = H(0x1FA83F), Black = H(0x050A05), Line = H(0x1F5F1F);
    public override string Name => "Terminal";
    public override ColorBlend Wall => Blend((0x041A0A, 0), (0x0F4A1E, 1));
    public override int Corner => 1;
    public override float Radius => 0;
    public override bool Border => false;
    public override bool DarkFrame => true;
    public override Color Fg => Phos;
    public override Color Sub => Dim;
    public override Color Hi => Phos;
    public override Color ButtonFg => Phos;
    public override Color TileFg(bool on) => on ? Black : Phos;
    public override Color WidgetFg => Phos;
    public override Color WidgetSub => Dim;
    protected override void NoArt(Graphics g, Color fg, Color hi)
    {
        using var f = new Font("Consolas", 16, GraphicsUnit.Pixel);
        Draw.Text(g, "[ ♪ ]", f, Phos, new RectangleF(0, 20, 64, 22), StringAlignment.Center);
        using var b = new SolidBrush(Phos);
        if ((Frame / 4 & 1) == 0) g.FillRectangle(b, 20, 44, 9, 3); // cursor piscando
    }
    public override Font Title(float pt) => F("Consolas", pt, FontStyle.Bold);
    public override Font Big(float pt) => F("Consolas", pt, FontStyle.Bold);
    public override Font Body(float pt) => F("Consolas", pt);
    public override float ArtRadius => 0;

    public override void Background(Graphics g, RectangleF r, bool opaque)
    {
        using (var b = new SolidBrush(A(opaque ? 255 : 240, Black))) g.FillRectangle(b, r);
        using (var scan = new SolidBrush(A(12, Phos)))
            for (float y = r.Y; y < r.Bottom; y += D(3)) g.FillRectangle(scan, r.X, y, r.Width, Math.Max(1, (int)D(1)));
        using var p = new Pen(Line, Math.Max(1, (int)D(1)));
        g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1);
    }

    static void Box(Graphics g, RectangleF r, Color c)
    {
        using var p = new Pen(c, Math.Max(1, (int)D(1)));
        g.DrawRectangle(p, r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1);
    }

    public override void Tile(Graphics g, RectangleF r, bool on)
    {
        if (on) { using var b = new SolidBrush(Phos); g.FillRectangle(b, r); }
        else Box(g, r, Phos);
    }

    static void Blocks(Graphics g, RectangleF r, float frac, Color c)
    {
        float bw = D(5), gap = D(2), x = r.X + D(2), end = r.X + D(2) + (r.Width - D(4)) * frac;
        using var b = new SolidBrush(c);
        for (; x < end; x += bw + gap) g.FillRectangle(b, x, r.Y + D(2), Math.Min(bw, end - x), r.Height - D(4));
    }

    public override void Switch(Graphics g, RectangleF r, float knob)
    {
        Box(g, r, Phos);
        float w = D(10), tx = r.X + D(2) + (r.Width - D(4) - w) * knob;
        if (knob > 0) Blocks(g, new RectangleF(r.X, r.Y, tx - r.X, r.Height), 1, Dim);
        using var b = new SolidBrush(Phos);
        g.FillRectangle(b, tx, r.Y + D(2), w, r.Height - D(4));
    }

    public override void Button(Graphics g, RectangleF r, bool hover, bool down)
    {
        if (!hover && !down) return;
        var c = RectangleF.Inflate(r, -D(2), -D(2));
        if (down) { using var b = new SolidBrush(A(60, Phos)); g.FillRectangle(b, c); }
        Box(g, c, Phos);
    }

    public override void Bar(Graphics g, RectangleF r, float frac)
    {
        var t = RectangleF.Inflate(r, 0, D(3));
        Box(g, t, Dim);
        Blocks(g, t, frac, Phos);
    }

    public override void WidgetBack(Graphics g, RectangleF r, bool hover)
    {
        using (var b = new SolidBrush(Black)) g.FillRectangle(b, r);
        Box(g, r, hover ? Phos : Line);
    }

    protected override void ArtFrame(Graphics g, RectangleF r) => Box(g, r, Dim);
}

/// <summary>Vinil: papel creme, madeira e vermelho-tijolo, letra com serifa, como uma vitrola antiga.</summary>
sealed class VinylSkin : Skin
{
    static readonly Color Cream = H(0xF2E6CF), Wood = H(0x7A4E2D), Brick = H(0xC8553D), Ink = H(0x3B2414), Sand = H(0xD9C4A0);
    public override string Name => "Vinil";
    public override ColorBlend Wall => Blend((0x2B1608, 0), (0x8A4B1C, 1));
    public override int Corner => 3;
    public override float Radius => D(4);
    public override bool Border => false;
    public override bool DarkFrame => false;
    public override Color Fg => Ink;
    public override Color Sub => Wood;
    public override Color Hi => Brick;
    public override Color ButtonFg => Cream;
    public override Color TileFg(bool on) => Cream;
    public override Color WidgetFg => Cream;
    public override Color WidgetSub => Sand;
    protected override void NoArt(Graphics g, Color fg, Color hi)
    {
        using (var b = new SolidBrush(H(0x1D1712))) g.FillEllipse(b, 13, 13, 38, 38);
        using (var p = new Pen(H(0x3A2E24))) { g.DrawEllipse(p, 17, 17, 30, 30); g.DrawEllipse(p, 20.5f, 20.5f, 23, 23); }
        g.TranslateTransform(32, 32);
        g.RotateTransform(Frame % 12 * 30); // o LP roda: o brilho e a marca do selo giram juntos
        using (var p = new Pen(A(110, Cream), 1.6f)) g.DrawArc(p, -15, -15, 30, 30, -60, 40);
        using (var b = new SolidBrush(Brick)) g.FillEllipse(b, -7, -7, 14, 14);
        using (var b = new SolidBrush(Cream)) { g.FillEllipse(b, -1.5f, -1.5f, 3, 3); g.FillRectangle(b, -1, -6, 2, 3); }
    }
    public override Font Title(float pt) => F("Georgia", pt, FontStyle.Bold);
    public override Font Big(float pt) => F("Georgia", pt);
    public override Font Body(float pt) => F("Segoe UI", pt); // os números da Georgia descem da linha e o 0:04 parecia 0104
    public override float ArtRadius => D(2);

    public override void Background(Graphics g, RectangleF r, bool opaque)
    {
        using (var b = new SolidBrush(A(opaque ? 255 : 245, Cream))) g.FillRectangle(b, r);
        Draw.Stroke(g, Wood, RectangleF.Inflate(r, -D(1), -D(1)), D(4), D(2));
    }

    public override void Tile(Graphics g, RectangleF r, bool on) => Draw.Fill(g, on ? Brick : Wood, r, D(4));

    public override void Switch(Graphics g, RectangleF r, float knob)
    {
        float h = r.Height;
        Draw.Fill(g, Lerp(Sand, Brick, knob), r, h / 2);
        // o polegar é um disquinho: preto com o selo no meio
        float d = h - D(2), cx = r.X + h / 2 + (r.Width - h) * knob, cy = r.Y + h / 2;
        using (var b = new SolidBrush(H(0x1A1A1A))) g.FillEllipse(b, cx - d / 2, cy - d / 2, d, d);
        using (var l = new SolidBrush(Cream)) g.FillEllipse(l, cx - d / 6, cy - d / 6, d / 3, d / 3);
    }

    public override void Button(Graphics g, RectangleF r, bool hover, bool down) =>
        Draw.Fill(g, down ? Ink : hover ? Brick : Wood, RectangleF.Inflate(r, -D(2), -D(1)), D(4));

    public override void Bar(Graphics g, RectangleF r, float frac)
    {
        var t = RectangleF.Inflate(r, 0, D(1));
        Draw.Fill(g, Sand, t, D(2));
        if (frac > 0) Draw.Fill(g, Brick, new RectangleF(t.X, t.Y, Math.Max(D(2), t.Width * frac), t.Height), D(2));
    }

    public override void WidgetBack(Graphics g, RectangleF r, bool hover)
    {
        Draw.Fill(g, hover ? H(0x8C5D38) : Wood, r, D(4));
        Draw.Stroke(g, H(0x4A2E18), r, D(4));
    }

    protected override void ArtFrame(Graphics g, RectangleF r) => Draw.Stroke(g, Wood, r, D(2), D(2));
}

/// <summary>
/// Windows Update: o azul da tela "Trabalhando nas atualizações", letra fina e branca, e tudo meio bugado:
/// texto com sombras ciano e magenta desalinhadas e faixas da tela deslocadas, que mudam a cada redesenho.
/// </summary>
sealed class UpdateSkin : Skin
{
    static readonly Color Blue = H(0x0067B8), Deep = H(0x00508F), Cyan = H(0x00F0FF), Pink = H(0xFF2BD6);
    public override string Name => "Windows Update";
    public override ColorBlend Wall => Blend((0x0A1A33, 0), (0x1B3D73, 1));
    public override int Corner => 1;
    public override float Radius => 0;
    public override bool Border => false;
    public override bool DarkFrame => true;
    public override Color Fg => Color.White;
    public override Color Sub => H(0xC9DDF0);
    public override Color Hi => Color.White;
    public override Color ButtonFg => Color.White;
    public override Color TileFg(bool on) => on ? Blue : Color.White;
    public override Color WidgetFg => Color.White;
    public override Color WidgetSub => H(0xC9DDF0);
    public override float ArtRadius => 0;
    public override Font Title(float pt) => F("Segoe UI Light", pt + 1);
    public override Font Big(float pt) => F("Segoe UI Light", pt);

    /// <summary>Sorteio do glitch: muda a cada 0,6 s, mas é o mesmo para tudo desenhado no mesmo quadro.</summary>
    static Random Noise(RectangleF r) => new(Environment.TickCount / 600 ^ (int)r.Width * 7919 ^ (int)r.Height * 104729);

    /// <summary>Faixas finas da tela "fora do lugar", em ciano, magenta e azul claro.</summary>
    static void Bands(Graphics g, RectangleF r, int n, float alpha = 1)
    {
        var rnd = Noise(r);
        for (int i = 0; i < n; i++)
        {
            float y = r.Y + (float)rnd.NextDouble() * r.Height, h = D(1 + rnd.Next(3));
            float x = r.X + (float)rnd.NextDouble() * r.Width * 0.6f, w = r.Width * (0.1f + (float)rnd.NextDouble() * 0.4f);
            var c = (i % 3) switch { 0 => A((int)(70 * alpha), Cyan), 1 => A((int)(60 * alpha), Pink), _ => A((int)(90 * alpha), H(0x4FA3E3)) };
            using var b = new SolidBrush(c);
            g.FillRectangle(b, x, y, Math.Min(w, r.Right - x), Math.Min(h, r.Bottom - y));
        }
    }

    public override void Text(Graphics g, string s, Font f, Color c, RectangleF r,
        StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center)
    {
        // aberração cromática: cópias ciano e magenta um pouco para os lados
        float k = Math.Max(1, D(1));
        Draw.Text(g, s, f, A(c.A * 150 / 255, Cyan), new RectangleF(r.X - k, r.Y, r.Width, r.Height), h, v);
        Draw.Text(g, s, f, A(c.A * 150 / 255, Pink), new RectangleF(r.X + k, r.Y, r.Width, r.Height), h, v);
        Draw.Text(g, s, f, c, r, h, v);
    }

    protected override void NoArt(Graphics g, Color fg, Color hi)
    {
        // o círculo de bolinhas da tela de atualização, com um fantasma desalinhado
        float a0 = Frame % 12 * 30;
        void Dots(Color c, float dx)
        {
            using var b = new SolidBrush(c);
            for (int i = 0; i < 5; i++)
            {
                double a = (a0 + i * 22) * Math.PI / 180;
                g.FillEllipse(b, 32 + dx + 14 * (float)Math.Cos(a) - 2.5f, 32 + 14 * (float)Math.Sin(a) - 2.5f, 5, 5);
            }
        }
        Dots(A(150, Pink), 2);
        Dots(A(150, Cyan), -2);
        Dots(Color.White, 0);
    }

    public override void Background(Graphics g, RectangleF r, bool opaque)
    {
        using (var b = new SolidBrush(A(opaque ? 255 : 245, Blue))) g.FillRectangle(b, r);
        Bands(g, r, 6, 0.4f); // passam por trás do texto: fortes demais, apagavam "Volume" e "Caps Lock"
    }

    public override void Tile(Graphics g, RectangleF r, bool on)
    {
        if (on) { using var b = new SolidBrush(Color.White); g.FillRectangle(b, r); }
        else { using var b = new SolidBrush(Deep); g.FillRectangle(b, r); }
        Bands(g, r, 2);
    }

    public override void Switch(Graphics g, RectangleF r, float knob)
    {
        using (var b = new SolidBrush(knob > 0.5f ? A(110, Color.White) : Deep)) g.FillRectangle(b, r);
        using (var p = new Pen(Color.White, Math.Max(1, D(1)))) g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1);
        float w = r.Height - D(6), x = r.X + D(3) + (r.Width - D(6) - w) * knob;
        using (var b = new SolidBrush(Color.White)) g.FillRectangle(b, x, r.Y + D(3), w, w);
    }

    public override void Button(Graphics g, RectangleF r, bool hover, bool down)
    {
        if (!hover && !down) return;
        using var b = new SolidBrush(A(down ? 80 : 40, Color.White));
        g.FillRectangle(b, r);
    }

    public override void Bar(Graphics g, RectangleF r, float frac)
    {
        using (var b = new SolidBrush(A(70, Color.White))) g.FillRectangle(b, r);
        using (var b = new SolidBrush(Color.White)) g.FillRectangle(b, r.X, r.Y, r.Width * frac, r.Height);
        // um pedaço da barra "pulou" para o lado
        var rnd = Noise(r);
        float x = r.X + (float)rnd.NextDouble() * r.Width * 0.9f;
        using (var b = new SolidBrush(A(200, rnd.Next(2) == 0 ? Cyan : Pink))) g.FillRectangle(b, x, r.Y - D(1), r.Width * 0.06f, r.Height + D(2));
    }

    public override void WidgetBack(Graphics g, RectangleF r, bool hover)
    {
        using (var b = new SolidBrush(Blue)) g.FillRectangle(b, r);
        Bands(g, r, 3);
        if (hover) { using var p = new Pen(A(150, Color.White)); g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1); }
    }

    protected override void ArtFrame(Graphics g, RectangleF r) { using var p = new Pen(A(80, Color.White)); g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1); }
}