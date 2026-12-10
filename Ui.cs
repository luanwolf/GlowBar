using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;
using static GlowBar.Theme;
using Timer = System.Windows.Forms.Timer;

namespace GlowBar;

sealed class MenuRenderer : ToolStripProfessionalRenderer
{
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Surface);

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var p = new Pen(Edge);
        e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected) return;
        Draw.Fill(Draw.Hq(e.Graphics), MenuHover, new RectangleF(D(4), 1, e.Item.Width - D(8), e.Item.Height - 2), D(4));
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = Fg;
        // o glifo vai na coluna de imagem que o menu já reserva, assim a largura sai certa
        if (e.Item.Tag is string glyph)
            Draw.Text(Draw.Hq(e.Graphics), glyph, F(IconFamily, 11f), Fg, new RectangleF(D(4), 0, e.TextRectangle.X - D(4), e.Item.Height), StringAlignment.Center, StringAlignment.Center);
        base.OnRenderItemText(e);
    }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { } // sem a faixa cinza

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using var p = new Pen(Edge);
        int y = e.Item.Height / 2;
        e.Graphics.DrawLine(p, D(8), y, e.Item.Width - D(8), y);
    }
}

/// <summary>Cartão arredondado do app Configurações do Win11.</summary>
sealed class Card : Panel
{
    public Card() { DoubleBuffered = true; ResizeRedraw = true; }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = Draw.Hq(e.Graphics);
        g.Clear(Parent?.BackColor ?? Bg);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Draw.Fill(g, CardBg, r, D(6));
        Draw.Stroke(g, Border, r, D(6));
    }
}

abstract class FluentControl : Control
{
    protected bool hover, down;

    protected FluentControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        Font = UiFont(9.5f);
    }

    protected Color Back => Parent is Card ? CardBg : Parent?.BackColor ?? CardBg;
    protected bool KeyboardFocus => Focused && ShowFocusCues;
    protected Graphics Begin(PaintEventArgs e) { var g = Draw.Hq(e.Graphics); g.Clear(Back); return g; }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Focus(); Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    /// <summary>Leitores de tela tratam o controle como caixa de seleção.</summary>
    protected sealed class CheckAcc : ControlAccessibleObject
    {
        readonly Func<bool> get; readonly Action toggle;
        public CheckAcc(Control c, Func<bool> get, Action toggle) : base(c) { this.get = get; this.toggle = toggle; }
        public override AccessibleRole Role => AccessibleRole.CheckButton;
        public override AccessibleStates State => base.State | (get() ? AccessibleStates.Checked : 0);
        public override string DefaultAction => "Alternar";
        public override void DoDefaultAction() => toggle();
    }
}

sealed class ToggleSwitch : FluentControl
{
    bool on;
    public event EventHandler Changed;

    public ToggleSwitch(bool value)
    {
        on = value;
        Size = new Size(TextRenderer.MeasureText("Desativado", Font).Width + D(62), D(28));
    }

    public bool Checked
    {
        get => on;
        set
        {
            if (on == value) return;
            on = value;
            Invalidate();
            AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }
    protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Space) Checked = !Checked; base.OnKeyUp(e); }
    protected override AccessibleObject CreateAccessibilityInstance() => new CheckAcc(this, () => on, () => Checked = !Checked);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        float w = D(40), h = D(20);
        var r = new RectangleF(Width - w - D(3), (Height - h) / 2, w, h);
        var a = Accent;
        if (on) Draw.Fill(g, hover ? Color.FromArgb(225, a) : a, r, h / 2);
        else { Draw.Fill(g, hover ? CtrlHover : Ctrl, r, h / 2); Draw.Stroke(g, FgSub, r, h / 2); }

        float d = down ? D(14) : hover ? D(13) : D(11);
        float cx = on ? r.Right - h / 2 : r.X + h / 2, cy = r.Y + h / 2;
        using (var b = new SolidBrush(on ? OnAccent : FgSub)) g.FillEllipse(b, cx - d / 2, cy - d / 2, d, d);

        Draw.Text(g, on ? "Ativado" : "Desativado", Font, Fg, new RectangleF(0, 0, r.X - D(12), Height), StringAlignment.Far, StringAlignment.Center);
        if (KeyboardFocus) Draw.Stroke(g, Fg, RectangleF.Inflate(r, D(3), D(3)), h / 2 + D(3), 1.5f);
    }
}

/// <summary>Botão em pílula que liga/desliga, com marca de seleção (usado para escolher as teclas).</summary>
/// <summary>Luz de status com texto: verde conectado, amarela atenção, cinza desligado.</summary>
sealed class StatusLight : Control
{
    public enum State { Off, On, Warn }
    State state;

    public StatusLight()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Font = UiFont(9.5f);
        Size = new Size(D(130), D(28)); // largura fixa: os botões ao lado não pulam quando o texto muda
        AccessibleRole = AccessibleRole.StaticText;
    }

    public void Set(State s, string text) { state = s; Text = text; AccessibleName = text; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(CardBg);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var dot = state switch
        {
            State.On => Dark ? H(0x6CCB5F) : H(0x0F7B0F),   // verde de "sucesso" do Windows 11
            State.Warn => Dark ? H(0xFCE100) : H(0x9D5D00), // amarelo de "atenção"
            _ => FgSub,
        };
        float d = D(10);
        using (var b = new SolidBrush(dot)) g.FillEllipse(b, D(2), (Height - d) / 2f, d, d);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(D(18), 0, Width - D(18), Height), state == State.Off ? FgSub : Fg,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }
}

sealed class Chip : FluentControl
{
    bool on;
    public event EventHandler Changed;
    public bool Checked => on;

    public Chip(string text, bool value)
    {
        Text = text; on = value;
        Size = new Size(TextRenderer.MeasureText(text, Font).Width + D(46), D(32));
    }

    void Toggle()
    {
        on = !on;
        Invalidate();
        AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnClick(EventArgs e) { Toggle(); base.OnClick(e); }
    protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Space) Toggle(); base.OnKeyUp(e); }
    protected override AccessibleObject CreateAccessibilityInstance() => new CheckAcc(this, () => on, Toggle);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        float rad = r.Height / 2;
        if (on)
        {
            Draw.Fill(g, hover ? Color.FromArgb(225, Accent) : Accent, r, rad);
            Draw.Text(g, "", F(IconFamily, 9f), OnAccent, new RectangleF(D(12), 0, D(16), Height), StringAlignment.Near, StringAlignment.Center);
            Draw.Text(g, Text, Font, OnAccent, new RectangleF(D(30), 0, Width - D(38), Height), StringAlignment.Near, StringAlignment.Center);
        }
        else
        {
            Draw.Fill(g, hover ? CtrlHover : Ctrl, r, rad);
            Draw.Stroke(g, CtrlBorder, r, rad);
            Draw.Text(g, Text, Font, Fg, r, StringAlignment.Center, StringAlignment.Center);
        }
        if (KeyboardFocus) Draw.Stroke(g, Fg, RectangleF.Inflate(r, -D(2), -D(2)), rad - D(2), 1.5f);
    }
}

/// <summary>Seletor segmentado (substitui as caixas de seleção antigas).</summary>
sealed class Segmented : FluentControl
{
    readonly string[] items;
    readonly float[] widths;
    int sel, hot = -1;
    public event EventHandler Changed;
    public int Value => sel;

    public Segmented(string[] items, int value)
    {
        this.items = items; sel = value;
        widths = Array.ConvertAll(items, s => (float)TextRenderer.MeasureText(s, Font).Width + D(26));
        float total = 0; foreach (var w in widths) total += w;
        Size = new Size((int)total + D(8), D(34));
        AccessibleRole = AccessibleRole.List;
        AccessibleDescription = items[sel];
    }

    RectangleF Item(int i)
    {
        float x = D(4);
        for (int j = 0; j < i; j++) x += widths[j];
        return new RectangleF(x, D(4), widths[i], Height - D(8));
    }

    int Hit(Point p) { for (int i = 0; i < items.Length; i++) if (Item(i).Contains(p)) return i; return -1; }

    void Pick(int i)
    {
        if (i < 0 || i == sel) return;
        sel = i;
        AccessibleDescription = items[i];
        AccessibilityNotifyClients(AccessibleEvents.DescriptionChange, -1);
        Invalidate();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.Location); if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = -1; base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Pick(Hit(e.Location)); }
    protected override bool IsInputKey(Keys k) => k is Keys.Left or Keys.Right || base.IsInputKey(k);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Left) Pick(Math.Max(0, sel - 1));
        if (e.KeyCode == Keys.Right) Pick(Math.Min(items.Length - 1, sel + 1));
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Draw.Fill(g, Track, r, D(6));
        Draw.Stroke(g, KeyboardFocus ? Fg : CtrlBorder, r, D(6), KeyboardFocus ? 1.5f : 1f);
        for (int i = 0; i < items.Length; i++)
        {
            var ir = Item(i);
            if (i == sel) Draw.Fill(g, Accent, ir, D(4));
            else if (i == hot) Draw.Fill(g, CtrlHover, ir, D(4));
            Draw.Text(g, items[i], Font, i == sel ? OnAccent : Fg, ir, StringAlignment.Center, StringAlignment.Center);
        }
    }
}

/// <summary>Mini tela 3x3 para escolher onde o aviso aparece. Setas do teclado também funcionam.</summary>
sealed class PositionPicker : FluentControl
{
    static readonly string[] Names =
    {
        "Superior esquerdo", "Superior centro", "Superior direito",
        "Centro esquerdo", "Centro", "Centro direito",
        "Inferior esquerdo", "Inferior centro", "Inferior direito",
    };
    int sel, hot = -1;
    public event EventHandler Changed;
    public int Value => sel;

    public PositionPicker(int value)
    {
        sel = value;
        Size = new Size(D(150), D(92));
        AccessibleRole = AccessibleRole.List;
        AccessibleDescription = Names[sel];
    }

    void Pick(int v)
    {
        if (v == sel) return;
        sel = v;
        AccessibleDescription = Names[v];
        AccessibilityNotifyClients(AccessibleEvents.DescriptionChange, -1);
        Invalidate();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    RectangleF Area => new(0.5f, 0.5f, Width - 1, Height - 1 - D(12)); // tela menos a barra de tarefas

    RectangleF Cell(int i)
    {
        var a = Area;
        float w = D(30), h = D(11), p = D(9);
        int c = i % 3, r = i / 3;
        float x = c == 0 ? a.X + p : c == 1 ? a.X + (a.Width - w) / 2 : a.Right - p - w;
        float y = r == 0 ? a.Y + p : r == 1 ? a.Y + (a.Height - h) / 2 : a.Bottom - p - h;
        return new RectangleF(x, y, w, h);
    }

    int Hit(Point pt)
    {
        var a = Area;
        int c = Math.Min(2, Math.Max(0, (int)((pt.X - a.X) * 3 / a.Width)));
        int r = Math.Min(2, Math.Max(0, (int)((pt.Y - a.Y) * 3 / a.Height)));
        return r * 3 + c;
    }

    protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.Location); if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = -1; base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Pick(Hit(e.Location)); }
    protected override bool IsInputKey(Keys k) => k is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(k);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        int c = sel % 3, r = sel / 3;
        switch (e.KeyCode)
        {
            case Keys.Left: c = Math.Max(0, c - 1); break;
            case Keys.Right: c = Math.Min(2, c + 1); break;
            case Keys.Up: r = Math.Max(0, r - 1); break;
            case Keys.Down: r = Math.Min(2, r + 1); break;
        }
        Pick(r * 3 + c);
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var s = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Draw.Fill(g, Track, s, D(8));
        // barra de tarefas com o botão Iniciar e alguns apps
        float ty = s.Bottom - D(10);
        for (int i = -2; i <= 2; i++)
            Draw.Fill(g, i == 0 ? Accent : CtrlBorder, new RectangleF(s.X + s.Width / 2 + i * D(9) - D(3), ty, D(6), D(6)), D(1.5f));
        Draw.Stroke(g, KeyboardFocus ? Fg : CtrlBorder, s, D(8), KeyboardFocus ? 1.5f : 1f);
        for (int i = 0; i < 9; i++)
            Draw.Fill(g, i == sel ? Accent : i == hot ? FgSub : CtrlBorder, Cell(i), D(3));
    }
}

sealed class RoundButton : FluentControl
{
    public enum Kind { Normal, Primary, Danger, Link }
    readonly Kind kind;
    readonly string glyph;

    public RoundButton(string text, Kind kind = Kind.Normal, string glyph = null)
    {
        Text = text; this.kind = kind; this.glyph = glyph;
        AccessibleRole = kind == Kind.Link ? AccessibleRole.Link : AccessibleRole.PushButton;
        int tw = TextRenderer.MeasureText(text, Font).Width + (glyph != null ? D(22) : 0);
        Size = kind == Kind.Link ? new Size(tw + D(16), D(28)) : new Size(Math.Max(D(110), tw + D(32)), D(32));
    }

    protected override bool IsInputKey(Keys k) => k == Keys.Enter || base.IsInputKey(k);
    protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode is Keys.Space or Keys.Enter) OnClick(EventArgs.Empty); base.OnKeyUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Color fg;
        switch (kind)
        {
            case Kind.Link:
                if (hover) Draw.Fill(g, CtrlHover, r, D(4));
                fg = down ? FgSub : Accent;
                break;
            case Kind.Normal:
                Draw.Fill(g, down ? Back : hover ? CtrlHover : Ctrl, r, D(4));
                Draw.Stroke(g, CtrlBorder, r, D(4));
                fg = down ? FgSub : Fg;
                break;
            default:
                var bg = kind == Kind.Danger ? Danger : Accent;
                Draw.Fill(g, hover || down ? Color.FromArgb(down ? 200 : 228, bg) : bg, r, D(4));
                fg = kind == Kind.Danger ? Color.White : OnAccent;
                break;
        }
        if (glyph == null) Draw.Text(g, Text, Font, fg, r, StringAlignment.Center, StringAlignment.Center);
        else
        {
            float tw = TextRenderer.MeasureText(Text, Font).Width + D(22), x = (Width - tw) / 2;
            Draw.Text(g, glyph, F(IconFamily, 10f), fg, new RectangleF(x, 0, D(20), Height), StringAlignment.Near, StringAlignment.Center);
            Draw.Text(g, Text, Font, fg, new RectangleF(x + D(22), 0, Width, Height), StringAlignment.Near, StringAlignment.Center);
        }
        if (KeyboardFocus) Draw.Stroke(g, Fg, RectangleF.Inflate(r, -D(2), -D(2)), D(3), 1.5f);
    }
}

/// <summary>Caixa de confirmação no estilo ContentDialog do Win11 (no lugar do MessageBox antigo).</summary>
sealed class ConfirmDialog : Form
{
    public static bool Ask(IWin32Window owner, string title, string text, string action)
    {
        using var d = new ConfirmDialog(title, text, action);
        if (owner == null) { d.StartPosition = FormStartPosition.CenterScreen; d.ShowInTaskbar = true; } // aberto por Aplicativos instalados
        return d.ShowDialog(owner) == DialogResult.OK;
    }

    /// <summary>Só um aviso, com um botão "Entendi".</summary>
    public static void Info(IWin32Window owner, string title, string text)
    {
        using var d = new ConfirmDialog(title, text, null);
        d.ShowDialog(owner);
    }

    ConfirmDialog(string title, string text, string action)
    {
        Text = "GlowBar";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.None;
        KeyPreview = true;
        BackColor = CardBg;
        int W = D(460), p = D(24);

        var t = new Label { Text = title, Font = F(DisplayFamily, 15f), ForeColor = Fg, BackColor = CardBg, UseMnemonic = false, Location = new Point(p, p) };
        t.Size = t.PreferredSize;
        var body = new Label { Text = text, Font = UiFont(10f), ForeColor = Fg, BackColor = CardBg, UseMnemonic = false, Location = new Point(p, t.Bottom + D(12)) };
        body.Size = body.GetPreferredSize(new Size(W - 2 * p, 0));

        var footer = new Panel { BackColor = Bg, Bounds = new Rectangle(0, body.Bottom + p, W, D(80)) };
        int bw = (W - 2 * p - D(8)) / 2;
        var ok = new RoundButton(action ?? "Entendi", action == null ? RoundButton.Kind.Primary : RoundButton.Kind.Danger) { Bounds = new Rectangle(p, D(24), bw, D(32)) };
        var cancel = new RoundButton("Cancelar") { Bounds = new Rectangle(p + bw + D(8), D(24), bw, D(32)), Visible = action != null };
        if (action == null) ok.Bounds = new Rectangle(W - p - bw, D(24), bw, D(32)); // aviso: um botão só, à direita
        ok.Click += (s, e) => DialogResult = DialogResult.OK;
        cancel.Click += (s, e) => DialogResult = DialogResult.Cancel;
        footer.Controls.Add(ok);
        footer.Controls.Add(cancel);

        Controls.Add(t);
        Controls.Add(body);
        Controls.Add(footer);
        ClientSize = new Size(W, footer.Bottom);
        KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; };
        Shown += (s, e) => (action == null ? ok : cancel).Focus(); // padrão seguro: Enter cancela
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.Caption(Handle, CardBg); }
}

static class Ext
{
    public static T Also<T>(this T o, Action<T> a) { a(o); return o; }
}
