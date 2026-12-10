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
    public static readonly Skin[] All = { new FluentSkin(), new AeroSkin(), new SevenSkin(), new EightSkin(), new XpSkin() };
    public static Skin Current => All[App.I.S.Skin];
    public static readonly bool AcrylicOk = Environment.OSVersion.Version.Build >= 22621; // backdrop do sistema: Win11 22H2+

    public abstract string Name { get; }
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

    public virtual float ArtRadius => D(6);

    public void Art(Graphics g, Image art, RectangleF r)
    {
        if (art == null)
        {
            Tile(g, r, false);
            Glyph(g, "", r.Height * 0.28f / DpiScale, TileFg(false), r);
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
    static readonly Color Sky = H(0x5CCBF7), Sea = H(0x1A8BD6), Lime = H(0x8DE23B), Leaf = H(0x2FA414);
    public override string Name => "Frutiger Aero";
    public override float Radius => D(8);
    public override bool DarkFrame => false;
    public override Color Fg => Color.White;
    public override Color Sub => A(225, Color.White);
    public override Color Hi => H(0xD8FFB0);
    public override Color TileFg(bool on) => Color.White;
    public override Color WidgetFg => Color.White;
    public override Color WidgetSub => A(225, Color.White);
    public override Font Title(float pt) => F("Segoe UI Semibold", pt);
    public override Font Big(float pt) => F("Segoe UI Semibold", pt);
    public override Font Body(float pt) => F("Segoe UI", pt);
    public override float ArtRadius => D(8);

    public override void Background(Graphics g, RectangleF r, bool opaque)
    {
        Gradient(g, r, 0, A(opaque ? 255 : 170, Sky), A(opaque ? 255 : 195, Sea));
        // faixa de luz e bolhas, a marca do estilo
        Gradient(g, new RectangleF(r.X, r.Y, r.Width, r.Height * 0.45f), 0, A(120, Color.White), A(15, Color.White));
        Bubble(g, r.Right - r.Height * 0.55f, r.Bottom - r.Height * 0.35f, r.Height * 0.42f);
        Bubble(g, r.Right - r.Height * 0.95f, r.Bottom - r.Height * 0.18f, r.Height * 0.2f);
        Bubble(g, r.Right - r.Height * 0.2f, r.Y + r.Height * 0.25f, r.Height * 0.16f);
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
        Draw.Text(g, s, f, A(c.A / 2, H(0x0A3D6B)), shadow, h, v);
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
    public override int Corner => 3;
    public override float Radius => D(4);
    public override bool DarkFrame => false;
    public override Color Fg => Ink;
    public override Color Sub => Gray;
    public override Color Hi => H(0x16812A);
    public override Color TileFg(bool on) => on ? H(0x1C4C74) : H(0x444444);
    public override Color WidgetFg => Color.White;
    public override Color WidgetSub => A(215, Color.White);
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