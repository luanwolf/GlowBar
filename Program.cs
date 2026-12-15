using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using static GlowBar.Theme;
using Timer = System.Windows.Forms.Timer;

namespace GlowBar;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        bool uninstall = Array.IndexOf(args, "--uninstall") >= 0;
        var mutex = new Mutex(true, @"Local\GlowBar.Instance", out bool first);
        if (!first && Array.IndexOf(args, "--updated") >= 0)
        {
            // aberto pela versão anterior logo depois de se atualizar: espera ela fechar
            try { first = mutex.WaitOne(15000); } catch (AbandonedMutexException) { first = true; }
        }
        using var showEvt = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\GlowBar.Show");
        using var removeEvt = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\GlowBar.Uninstall");
        if (!first)
        {
            // Já está rodando: pede para a instância aberta mostrar as configurações (útil com o ícone da bandeja oculto)
            // ou, vindo de Aplicativos instalados, para ela mesma se remover
            Native.AllowSetForegroundWindow(-1);
            (uninstall ? removeEvt : showEvt).Set();
            return;
        }
        if (!uninstall && !Installer.IsInstalledCopy && Installer.Install())
        {
            // abriu de outro lugar (download, pasta do projeto): copia para a pasta do app e abre de lá
            mutex.ReleaseMutex(); mutex.Dispose(); // a cópia instalada precisa ser a primeira instância
            Process.Start(Installer.Exe, "--welcome");
            return;
        }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new App(showEvt, removeEvt, uninstall, Array.IndexOf(args, "--welcome") >= 0));
        GC.KeepAlive(mutex);
    }
}

static class Native
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    public static void Dwm(IntPtr hwnd, int attr, int value) { try { DwmSetWindowAttribute(hwnd, attr, ref value, 4); } catch { } }
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] public static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);
    [DllImport("user32.dll")] public static extern short GetKeyState(int vk);
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);
    public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr mod, uint thread);
    [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);

    public struct MARGINS { public int L, R, T, B; }
    [DllImport("dwmapi.dll")] public static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS m);
    [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, int key, byte alpha, int flags);

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFOHEADER
    {
        public uint biSize; public int biWidth, biHeight; public ushort biPlanes, biBitCount;
        public uint biCompression, biSizeImage; public int biXPelsPerMeter, biYPelsPerMeter; public uint biClrUsed, biClrImportant;
    }
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bi, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] public static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, int rop);

    // janela com transparência por pixel (widget sobre a barra de tarefas)
    public struct POINT { public int X, Y; }
    public struct SIZE { public int W, H; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
    [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref POINT pos, ref SIZE size, IntPtr src, ref POINT srcPos, int key, ref BLEND blend, int flags);

    // barra de tarefas
    public struct RECT { public int L, T, R, B; public Rectangle ToRect() => Rectangle.FromLTRB(L, T, R, B); }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string name);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, System.Text.StringBuilder name, int max);
    [StructLayout(LayoutKind.Sequential)] public struct APPBARDATA { public int cbSize; public IntPtr hWnd; public uint msg, edge; public RECT rc; public IntPtr lParam; }
    [DllImport("shell32.dll")] public static extern IntPtr SHAppBarMessage(uint msg, ref APPBARDATA data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string name);
    public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

    /// <summary>
    /// Jogo, vídeo ou apresentação em tela cheia na frente: os avisos e o widget não aparecem por cima.
    /// Vale o que o Windows chama de tela cheia exclusiva e também a janela da frente cobrindo o monitor inteiro
    /// sem estar só maximizada (jogo em janela sem borda, vídeo em F11).
    /// </summary>
    public static bool FullscreenApp()
    {
        return SHQueryUserNotificationState(out int st) == 0 && st is 2 or 3 or 4 // ocupado (app em tela cheia), D3D exclusivo, apresentação
            || CoversScreen(GetForegroundWindow());
    }

    /// <summary>A janela cobre o monitor inteiro sem ser só maximizada, e não é a área de trabalho, a barra ou o Alt+Tab.</summary>
    public static bool CoversScreen(IntPtr h)
    {
        if (h == IntPtr.Zero || IsZoomed(h) || !GetWindowRect(h, out var r)) return false;
        GetWindowThreadProcessId(h, out uint pid);
        if (pid == (uint)Process.GetCurrentProcess().Id) return false;
        var cls = new System.Text.StringBuilder(64);
        GetClassName(h, cls, cls.Capacity);
        // área de trabalho, barra e o Alt+Tab ocupam a tela toda sem ser tela cheia
        if (cls.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "XamlExplorerHostIslandWindow" or "MultitaskingViewFrame" or "ForegroundStaging" or "TaskSwitcherWnd")
            return false;
        return r.ToRect().Contains(Screen.FromHandle(h).Bounds);
    }

    /// <summary>Barra de título da mesma cor do conteúdo, como nos apps do Win11.</summary>
    public static void Caption(IntPtr h, Color bg)
    {
        Dwm(h, 20, Theme.Dark ? 1 : 0);  // modo escuro
        Dwm(h, 35, ColorRef(bg));         // DWMWA_CAPTION_COLOR
        Dwm(h, 36, ColorRef(Theme.Fg));   // DWMWA_TEXT_COLOR
    }

    public static bool IsOn(int vk) => (GetKeyState(vk) & 1) != 0;
    public static void Trim() => SetProcessWorkingSetSize(GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1));
    public static int ColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);
}

/// <summary>Hook de teclado global: só acorda o app nas teclas de bloqueio, mídia e volume (sem polling).</summary>
sealed class KeyboardHook : IDisposable
{
    readonly Native.HookProc proc; // mantém referência para o GC não coletar o callback
    readonly Action<int> onKey;
    readonly Func<int, bool> take;
    IntPtr hook;

    /// <param name="take">Devolve true para a tecla de volume não chegar no Windows (o app mostra o próprio aviso).</param>
    public KeyboardHook(Action<int> onKey, Func<int, bool> take)
    {
        this.onKey = onKey;
        this.take = take;
        proc = Callback;
        hook = Native.SetWindowsHookEx(13 /*WH_KEYBOARD_LL*/, proc, Native.GetModuleHandle(null), 0);
    }

    IntPtr Callback(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0)
        {
            int vk = Marshal.ReadInt32(l);
            if (vk is 0xAD or 0xAE or 0xAF && take(vk)) // mudo, volume -, volume +
            {
                if (w == (IntPtr)0x100 || w == (IntPtr)0x104) onKey(vk); // ao apertar (e na repetição de tecla segurada)
                return (IntPtr)1; // o Windows não vê a tecla, então não mostra o aviso dele
            }
        }
        if (code >= 0 && (w == (IntPtr)0x101 || w == (IntPtr)0x105)) // WM_KEYUP / WM_SYSKEYUP
        {
            int vk = Marshal.ReadInt32(l);
            if (vk is 0x14 or 0x90 or 0x91 or (>= 0xB0 and <= 0xB3)) onKey(vk); // bloqueio + avançar/voltar/parar/play
        }
        return Native.CallNextHookEx(hook, code, w, l);
    }

    public void Dispose() { if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
}

sealed class Settings
{
    const string KeyPath = @"Software\GlowBar";
    const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public int Theme;          // 0 = sistema, 1 = claro, 2 = escuro
    public bool ShowTray = true;
    public int Position = 7;   // grade 3x3 (0 = sup. esquerdo ... 8 = inf. direito); 7 = inferior centro
    public int Duration = 1500;
    public bool Caps = true, Num = true, Scroll = true;
    public int Skin;           // posição em Skin.All; no registro vai o nome da classe, que não muda quando entra estilo novo
    public bool Acrylic = true;
    public bool Widget = true, MediaKeys = true, ShuffleRepeat = true, VolumeOsd = true, Airplane = true, Brightness = true;
    public int WidgetSide;     // 0 esquerda, 1 direita (perto do relógio)
    public bool FirstRun;

    public static Settings Load()
    {
        Migrate();
        var s = new Settings();
        using var k = Registry.CurrentUser.OpenSubKey(KeyPath);
        if (k == null) { s.FirstRun = true; return s; }
        int I(string n, int d) => k.GetValue(n) is int v ? v : d;
        s.Theme = Math.Min(2, Math.Max(0, I("Theme", 0)));
        s.ShowTray = I("ShowTray", 1) != 0;
        s.Position = Math.Min(8, Math.Max(0, I("Position", 7)));
        s.Duration = Math.Min(10000, Math.Max(500, I("Duration", 1500)));
        s.Caps = I("Caps", 1) != 0;
        s.Num = I("Num", 1) != 0;
        s.Scroll = I("Scroll", 1) != 0;
        int id = Array.FindIndex(GlowBar.Skin.All, x => x.GetType().Name == k.GetValue("SkinId") as string);
        int old = I("Skin", 0); // até a 2.2.3 só havia o número, na ordem antiga (sem o Windows Update na 2ª posição)
        s.Skin = id >= 0 ? id : Math.Min(GlowBar.Skin.All.Length - 1, Math.Max(0, old == 0 ? 0 : old + 1));
        s.Acrylic = I("Acrylic", 1) != 0;
        s.Widget = I("Widget", 1) != 0;
        s.MediaKeys = I("MediaKeys", 1) != 0;
        s.ShuffleRepeat = I("ShuffleRepeat", 1) != 0;
        s.VolumeOsd = I("VolumeOsd", 1) != 0;
        s.Airplane = I("Airplane", 1) != 0;
        s.Brightness = I("Brightness", 1) != 0;
        s.WidgetSide = Math.Min(1, Math.Max(0, I("WidgetSide", 0)));
        return s;
    }

    public void Save()
    {
        using var k = Registry.CurrentUser.CreateSubKey(KeyPath);
        k.SetValue("Theme", Theme);
        k.SetValue("ShowTray", ShowTray ? 1 : 0);
        k.SetValue("Position", Position);
        k.SetValue("Duration", Duration);
        k.SetValue("Caps", Caps ? 1 : 0);
        k.SetValue("Num", Num ? 1 : 0);
        k.SetValue("Scroll", Scroll ? 1 : 0);
        k.SetValue("SkinId", GlowBar.Skin.All[Skin].GetType().Name);
        k.SetValue("Skin", Skin <= 1 ? 0 : Skin - 1); // número na ordem antiga, para quem voltar a uma versão anterior
        k.SetValue("Acrylic", Acrylic ? 1 : 0);
        k.SetValue("Widget", Widget ? 1 : 0);
        k.SetValue("MediaKeys", MediaKeys ? 1 : 0);
        k.SetValue("ShuffleRepeat", ShuffleRepeat ? 1 : 0);
        k.SetValue("VolumeOsd", VolumeOsd ? 1 : 0);
        k.SetValue("Airplane", Airplane ? 1 : 0);
        k.SetValue("Brightness", Brightness ? 1 : 0);
        k.SetValue("WidgetSide", WidgetSide);
    }

    /// <summary>O app se chamava GlowBar: leva as configurações e a inicialização automática para o nome novo.</summary>
    static void Migrate()
    {
        const string old = "LockGlow";
        using (var o = Registry.CurrentUser.OpenSubKey(@"Software\" + old))
        {
            if (o == null) return;
            using var n = Registry.CurrentUser.OpenSubKey(KeyPath);
            if (n == null)
            {
                using var k = Registry.CurrentUser.CreateSubKey(KeyPath);
                foreach (var name in o.GetValueNames()) k.SetValue(name, o.GetValue(name));
            }
        }
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\" + old, false);
        using var run = Registry.CurrentUser.OpenSubKey(RunPath, true);
        if (run?.GetValue(old) == null) return;
        run.DeleteValue(old, false);
        AutoStart = true; // aponta para o exe novo
    }

    public static bool AutoStart
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(RunPath); return k?.GetValue("GlowBar") != null; }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunPath);
            if (value) k.SetValue("GlowBar", $"\"{Application.ExecutablePath}\"");
            else k.DeleteValue("GlowBar", false);
        }
    }

    public static void Erase()
    {
        AutoStart = false;
        Installer.Unregister();
        Registry.CurrentUser.DeleteSubKeyTree(KeyPath, false);
    }
}

static class Theme
{
    public static float DpiScale = 1f;
    public static int D(float v) => (int)Math.Round(v * DpiScale);

    public static bool Dark
    {
        get
        {
            int t = App.I.S.Theme;
            if (t != 0) return t == 2;
            return !(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is int v) || v == 0;
        }
    }

    public static Color H(int rgb) => Color.FromArgb(255, Color.FromArgb(rgb));
    public static Color Bg => Dark ? H(0x202020) : H(0xF3F3F3);
    public static Color CardBg => Dark ? H(0x2B2B2B) : H(0xFBFBFB);
    public static Color Border => Dark ? H(0x1D1D1D) : H(0xE5E5E5);
    public static Color Edge => Dark ? H(0x454545) : H(0xD9D9D9);
    public static Color Surface => Dark ? H(0x2C2C2C) : H(0xF9F9F9);
    public static Color Fg => Dark ? Color.White : H(0x1B1B1B);
    public static Color FgSub => Dark ? H(0xC5C5C5) : H(0x5D5D5D);
    public static Color Ctrl => Dark ? H(0x373737) : Color.White;
    public static Color CtrlHover => Dark ? H(0x3E3E3E) : H(0xF5F5F5);
    public static Color CtrlBorder => Dark ? H(0x4D4D4D) : H(0xD0D0D0);
    public static Color MenuHover => Dark ? H(0x3D3D3D) : H(0xEAEAEA);
    public static Color Track => Dark ? H(0x242424) : H(0xF0F0F0);
    public static Color OnAccent => Dark ? Color.Black : Color.White;
    public static Color Danger => H(0xC42B1C);
    public static Color Lerp(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    /// <summary>Cor de destaque do Windows, no mesmo tom que o Win11 usa em cada tema.</summary>
    public static Color Accent
    {
        get
        {
            if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent", "AccentPalette", null) is byte[] p && p.Length >= 32)
            {
                int i = (Dark ? 1 : 4) * 4; // Light2 no escuro, Dark1 no claro
                return Color.FromArgb(p[i], p[i + 1], p[i + 2]);
            }
            return Dark ? H(0x60CDFF) : H(0x005FB8);
        }
    }

    /// <summary>Tom base da cor de destaque, sem clarear nem escurecer (usado no estilo Windows 8).</summary>
    public static Color AccentBase =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent", "AccentPalette", null) is byte[] p && p.Length >= 32
            ? Color.FromArgb(p[12], p[13], p[14]) : H(0x0078D4);

    /// <summary>A barra de tarefas tem tema próprio, separado do tema dos apps.</summary>
    public static bool TaskbarLight =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) is int v && v != 0;

    public static readonly string UiFamily = Pick("Segoe UI Variable Text", "Segoe UI");
    public static readonly string SemiFamily = Pick("Segoe UI Variable Text Semibold", "Segoe UI Semibold");
    public static readonly string DisplayFamily = Pick("Segoe UI Variable Display Semibold", SemiFamily);
    public static readonly string IconFamily = Pick("Segoe Fluent Icons", "Segoe MDL2 Assets");
    static string Pick(string a, string b) { using var f = new Font(a, 10); return f.Name == a ? a : b; }

    static readonly Dictionary<string, Font> fonts = new();
    public static Font F(string family, float pt, FontStyle st = FontStyle.Regular)
    {
        string key = family + pt + st;
        if (!fonts.TryGetValue(key, out var f)) fonts[key] = f = new Font(family, pt, st);
        return f;
    }
    public static Font UiFont(float pt) => F(UiFamily, pt);
    public static Font SemiFont(float pt) => F(SemiFamily, pt);
}

static class Draw
{
    public static Graphics Hq(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        return g;
    }

    public static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        float d = Math.Max(1, Math.Min(rad * 2, Math.Min(r.Width, r.Height)));
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static void Fill(Graphics g, Color c, RectangleF r, float rad)
    {
        using var b = new SolidBrush(c);
        using var p = Round(r, rad);
        g.FillPath(b, p);
    }

    public static void Stroke(Graphics g, Color c, RectangleF r, float rad, float w = 1)
    {
        using var pen = new Pen(c, w);
        using var p = Round(r, rad);
        g.DrawPath(pen, p);
    }

    public static void Text(Graphics g, string s, Font f, Color c, RectangleF r,
        StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center)
    {
        using var b = new SolidBrush(c);
        var runs = Runs(s);
        if (runs == null)
        {
            using var sf = new StringFormat { Alignment = h, LineAlignment = v, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            g.DrawString(s, f, b, r, sf);
            return;
        }
        // com emoji: cada pedaço na sua fonte, um depois do outro; o que não cabe termina em "…"
        var ef = EmojiFont(f);
        float pad = Pad(g, f), w = Width(g, runs, f, ef);
        if (w > r.Width - 2 * pad)
        {
            runs = Cut(g, runs, f, ef, r.Width - 2 * pad - g.MeasureString("…", f, PointF.Empty, Typo).Width);
            runs.Add(("…", false));
            w = Width(g, runs, f, ef);
            h = StringAlignment.Near;
        }
        float x = h == StringAlignment.Center ? r.X + (r.Width - w) / 2 : h == StringAlignment.Far ? r.Right - pad - w : r.X + pad;
        using var sf2 = (StringFormat)Typo.Clone();
        sf2.LineAlignment = v;
        foreach (var (t, emoji) in runs)
        {
            var rf = emoji ? ef : f;
            float rw = g.MeasureString(t, rf, PointF.Empty, Typo).Width;
            g.DrawString(t, rf, b, new RectangleF(x, r.Y, rw, r.Height), sf2);
            x += rw;
        }
    }

    /// <summary>Largura do texto como <see cref="Text"/> desenha (o letreiro precisa saber se cabe).</summary>
    public static float Measure(Graphics g, string s, Font f)
    {
        var runs = Runs(s);
        return runs == null ? g.MeasureString(s ?? "", f).Width : Width(g, runs, f, EmojiFont(f)) + 2 * Pad(g, f);
    }

    // O GDI+ não troca de fonte sozinho: emoji no Segoe UI vira um quadrado. A Segoe UI Emoji tem, além das
    // cores, o contorno de cada emoji, e é ele que o GDI+ desenha: o emoji sai em uma cor, a do texto.
    static readonly StringFormat Typo = new(StringFormat.GenericTypographic)
    {
        FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip | StringFormatFlags.MeasureTrailingSpaces,
    };

    static Font EmojiFont(Font f) => Theme.F("Segoe UI Emoji", f.SizeInPoints);

    /// <summary>Recuo que o DrawString comum deixa nas pontas; o texto com emoji usa o mesmo, para não pular de lugar.</summary>
    static float Pad(Graphics g, Font f) => (g.MeasureString("a", f).Width - g.MeasureString("a", f, PointF.Empty, Typo).Width) / 2;

    static bool IsEmoji(string s, int i) => char.IsSurrogate(s[i]) || s[i] is >= '\u2600' and <= '\u27BF' or '\u20E3';

    /// <summary>Pedaços de texto comum e de emoji, em ordem. Nulo se não há emoji (o caminho rápido de sempre).</summary>
    internal static List<(string t, bool emoji)> Runs(string s)
    {
        if (string.IsNullOrEmpty(s)) return null;
        int k = 0;
        while (k < s.Length && !IsEmoji(s, k) && s[k] != '\uFE0F' && s[k] != '\u200D') k++;
        if (k == s.Length) return null;
        var list = new List<(string, bool)>();
        var sb = new System.Text.StringBuilder();
        bool cur = false;
        for (int i = 0; i < s.Length; i++)
        {
            char ch = s[i];
            if (ch is '\uFE0F' or '\u200D') continue; // invisíveis: o GDI+ não junta sequências (👨‍👩‍👧 sai pessoa por pessoa)
            if (i + 1 < s.Length && char.IsSurrogatePair(ch, s[i + 1]) && char.ConvertToUtf32(ch, s[i + 1]) is >= 0x1F3FB and <= 0x1F3FF)
            { i++; continue; } // tom de pele: sozinho vira um quadradinho
            bool e = IsEmoji(s, i);
            if (e != cur && sb.Length > 0) { list.Add((sb.ToString(), cur)); sb.Clear(); }
            cur = e;
            sb.Append(ch);
        }
        if (sb.Length > 0) list.Add((sb.ToString(), cur));
        return list;
    }

    static float Width(Graphics g, List<(string t, bool emoji)> runs, Font f, Font ef)
    {
        float w = 0;
        foreach (var (t, e) in runs) w += g.MeasureString(t, e ? ef : f, PointF.Empty, Typo).Width;
        return w;
    }

    /// <summary>Tira do fim (um caractere ou um emoji por vez) até caber em <paramref name="max"/>.</summary>
    static List<(string t, bool emoji)> Cut(Graphics g, List<(string t, bool emoji)> runs, Font f, Font ef, float max)
    {
        var res = new List<(string t, bool emoji)>(runs);
        while (res.Count > 0 && Width(g, res, f, ef) > max)
        {
            var (t, e) = res[res.Count - 1];
            int n = t.Length - (t.Length >= 2 && char.IsLowSurrogate(t[t.Length - 1]) ? 2 : 1);
            string rest = n > 0 ? t.Substring(0, n).TrimEnd() : "";
            if (rest.Length == 0) res.RemoveAt(res.Count - 1); else res[res.Count - 1] = (rest, e);
        }
        return res;
    }
}

sealed class App : ApplicationContext
{
    public static App I;
    public readonly Settings S;
    readonly Control ui = new();
    readonly NotifyIcon tray;
    readonly LockOsd osd;
    public readonly Media Media;
    public readonly Spotify Spotify = new();
    public readonly Bridge Bridge;
    readonly MediaFlyout player;
    readonly TaskbarWidget widget;
    readonly VolumeFlyout volume;
    readonly KeyboardHook hook;
    readonly AirplaneWatch airplane;
    readonly BrightnessWatch brightness;
    readonly RegisteredWaitHandle wait, removeWait;
    SettingsForm form;
    bool caps, num, scroll;

    public App(EventWaitHandle showEvt, EventWaitHandle removeEvt, bool uninstall, bool welcome)
    {
        I = this;
        S = Settings.Load();
        _ = ui.Handle; // janela invisível só para enfileirar chamadas na thread da UI
        using (var g = ui.CreateGraphics()) DpiScale = g.DpiX / 96f;
        if (Settings.AutoStart) Settings.AutoStart = true; // corrige o caminho se o exe foi movido
        if (Installer.IsInstalledCopy) Installer.Register(); // atalho e entrada em Aplicativos instalados sempre em dia

        osd = new LockOsd();
        player = new MediaFlyout();
        widget = new TaskbarWidget();
        volume = new VolumeFlyout();
        Media = new Media(a => ui.BeginInvoke(a));
        Media.Changed += () => { widget.Sync(true); player.Refresh(); };
        Media.Start();
        Bridge = new Bridge(a => ui.BeginInvoke(a));
        Bridge.Changed += () => { player.ListChanged(); widget.Sync(true); };
        Bridge.Start();
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        menu = BuildMenu();
        tray = new NotifyIcon { Icon = AppIcon(SystemInformation.SmallIconSize.Width) };
        tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowSettings(); };
        tray.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) ShowMenu(); };
        tray.Visible = S.ShowTray;

        caps = Native.IsOn(0x14); num = Native.IsOn(0x90); scroll = Native.IsOn(0x91);
        UpdateTip();

        bool volumeOk = Volume.Ok; // testa a API de som aqui, e não dentro do hook
        hook = new KeyboardHook(vk => ui.BeginInvoke((Action)(() => OnKey(vk))), vk => volumeOk && S.VolumeOsd);
        airplane = new AirplaneWatch(on => ui.BeginInvoke((Action)(() => { if (S.Airplane) osd.Display(3, on); })));
        brightness = new BrightnessWatch(b => ui.BeginInvoke((Action)(() => { if (S.Brightness) volume.Display(b / 100f, false, true); })));
        wait = ThreadPool.RegisterWaitForSingleObject(showEvt, (o, t) => ui.BeginInvoke((Action)ShowSettings), null, -1, false);
        removeWait = ThreadPool.RegisterWaitForSingleObject(removeEvt, (o, t) => ui.BeginInvoke((Action)(() => Uninstall())), null, -1, false);
        if (uninstall) ui.BeginInvoke((Action)(() => Uninstall(quitIfCanceled: true)));
        SystemEvents.UserPreferenceChanged += PrefChanged;

        if (S.FirstRun || welcome) { S.Save(); ShowSettings(); }
        else Native.Trim();

        if (Updater.CleanUp() && S.ShowTray) tray.ShowBalloonTip(5000, "GlowBar atualizado", $"Agora na versão {Installer.Version}.", ToolTipIcon.None);
        if (Installer.IsInstalledCopy)
        {
            // procura versão nova 1 min depois de abrir e a cada 6 h
            updates = new Timer { Interval = 60_000 };
            updates.Tick += async (s, e) => { updates.Interval = 6 * 3600_000; await Update(); };
            updates.Start();
        }
    }

    public static Icon AppIcon(int size = 0)
    {
        using var s = typeof(App).Assembly.GetManifestResourceStream("app.ico");
        return size == 0 ? new Icon(s) : new Icon(s, size, size);
    }

    readonly ContextMenuStrip menu;
    Point menuAt;

    /// <summary>
    /// Abre o menu da bandeja com o canto de baixo no ponteiro, por cima da barra, como os menus do Windows.
    /// O menu do próprio NotifyIcon calculava a posição antes de medir os itens e abria solto, mais para cima.
    /// </summary>
    void ShowMenu()
    {
        menuAt = Cursor.Position;
        Native.SetForegroundWindow(ui.Handle); // sem isso o menu não fecha ao clicar fora
        menu.Show(menuAt, ToolStripDropDownDirection.AboveLeft);
    }

    void PlaceMenu()
    {
        var sc = Screen.FromPoint(menuAt).Bounds;
        int x = menuAt.X - menu.Width >= sc.Left ? menuAt.X - menu.Width : menuAt.X;
        int y = menuAt.Y - menu.Height >= sc.Top ? menuAt.Y - menu.Height : menuAt.Y;
        menu.Location = new Point(x, y);
    }

    ContextMenuStrip BuildMenu()
    {
        var m = new ContextMenuStrip { Renderer = new MenuRenderer(), ShowImageMargin = true, Font = UiFont(9.5f), Padding = new Padding(0, D(4), 0, D(4)) };
        m.Items.Add("Configurações", null, (s, e) => ShowSettings()).Tag = "";
        m.Items.Add("Player de mídia", null, (s, e) => ShowPlayer()).Tag = "";
        m.Items.Add("Testar aviso", null, (s, e) => Preview()).Tag = "";
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Sair", null, (s, e) => Quit()).Tag = "";
        foreach (ToolStripItem i in m.Items) i.Padding = new Padding(D(4), D(6), D(20), D(6));
        m.HandleCreated += (s, e) => Native.Dwm(m.Handle, 33, 2); // cantos arredondados do Win11
        m.Opened += (s, e) => PlaceMenu(); // já medido: encosta no ponteiro
        return m;
    }

    void OnKey(int vk)
    {
        float level; bool mute;
        if (vk == 0xAD) { if (Volume.ToggleMute(out level, out mute)) volume.Display(level, mute); return; }
        if (vk is 0xAE or 0xAF) { if (Volume.Change(vk == 0xAF ? 0.02f : -0.02f, out level, out mute)) volume.Display(level, mute); return; }
        if (vk >= 0xB0) { if (S.MediaKeys && Media.Current != null) player.Display(null); }
        else Check();
    }

    void OnDisplayChanged(object s, EventArgs e) => ui.BeginInvoke((Action)(() => widget.Sync(true)));

    /// <summary>Clique no widget: abre o player logo acima dele, ou fecha se já estiver aberto.</summary>
    public void TogglePlayer(Rectangle from)
    {
        if (player.Visible) { player.Dismiss(); return; }
        var wa = Screen.PrimaryScreen.WorkingArea;
        int x = Math.Max(wa.Left + D(8), Math.Min(from.Left, wa.Right - player.Width - D(8)));
        player.Display(new Point(x, wa.Bottom - player.Height - D(12)));
    }

    public void ShowPlayer() => player.Display(null);

    /// <summary>Botão da lista no widget: abre o player já com a lista (ou fecha a lista, se já estiver aberta).</summary>
    public void ShowList(Rectangle from)
    {
        if (!player.Visible) TogglePlayer(from);
        player.ToggleList();
    }

    /// <summary>Roda do mouse sobre o widget ou o player: 2% por "clique" da roda.</summary>
    public void WheelVolume(int delta)
    {
        if (S.VolumeOsd && Volume.Change(delta / 120f * 0.02f, out float level, out bool mute)) volume.Display(level, mute);
    }
    public void SyncWidget() => widget.Sync(true);

    void Check()
    {
        bool c = Native.IsOn(0x14), n = Native.IsOn(0x90), s = Native.IsOn(0x91);
        if (c != caps && S.Caps) osd.Display(0, c);
        if (n != num && S.Num) osd.Display(1, n);
        if (s != scroll && S.Scroll) osd.Display(2, s);
        caps = c; num = n; scroll = s;
        UpdateTip();
    }

    static string OnOff(bool v) => v ? "Ativado" : "Desativado";
    // NotifyIcon.Text aceita no máximo 63 caracteres no .NET Framework
    void UpdateTip() => tray.Text = $"GlowBar\nCaps: {OnOff(caps)}\nNum: {OnOff(num)}\nScroll: {OnOff(scroll)}";

    public void ShowSettings()
    {
        if (form == null || form.IsDisposed)
        {
            form = new SettingsForm();
            form.FormClosed += (s, e) => { form = null; Native.Trim(); };
            form.Show();
        }
        if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
        form.Activate();
    }

    Timer updates;
    bool updating;

    /// <summary>
    /// Baixa e instala a versão nova, se houver. Devolve a versão instalada ou null (nada novo).
    /// <paramref name="now"/>: pedido pelo botão das configurações, troca na hora, reabre as configurações e repassa erros.
    /// </summary>
    public async System.Threading.Tasks.Task<Version> Update(bool now = false)
    {
        if (updating) return null; // shortcut: a busca automática já está rodando, o botão diz "já é a mais nova"; raro, ela termina em segundos
        updating = true;
        try
        {
            var v = await System.Threading.Tasks.Task.Run(Updater.Download);
            if (v == null) return null;
            // espera um momento sem música aparecendo na tela e sem as configurações abertas
            if (!now) while (player.Visible || form != null) await System.Threading.Tasks.Task.Delay(30_000);
            if (!Updater.Swap()) throw new System.IO.IOException("não deu para trocar o exe");
            Process.Start(Installer.Exe, now ? "--updated --welcome" : "--updated");
            Quit();
            return v;
        }
        catch when (!now) { return null; } // sem internet, GitHub fora do ar ou limite da API: tenta de novo na próxima vez
        finally { updating = false; }
    }

    public void Preview() => osd.Display(0, Native.IsOn(0x14));
    public void PreviewAirplane() => osd.Display(3, !airplane.On); // mostra a troca que aconteceria
    public void PreviewBrightness() => volume.Display(brightness.Level / 100f, false, true);
    public void SetTray(bool v) { S.ShowTray = v; S.Save(); tray.Visible = v; }
    public void RefreshTheme() { form?.ApplyTheme(); osd.Invalidate(); volume.Invalidate(); player.Invalidate(); widget.Sync(true); }

    void PrefChanged(object s, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
            ui.BeginInvoke((Action)RefreshTheme);
    }

    public void Uninstall(bool quitIfCanceled = false)
    {
        if (!ConfirmDialog.Ask(form, "Remover o GlowBar?",
            "O GlowBar vai fechar e será removido do PC, junto com o atalho no Menu Iniciar e as suas configurações.",
            "Remover"))
        {
            if (quitIfCanceled) Quit();
            return;
        }
        Settings.Erase();
        // o exe não pode apagar a si mesmo enquanto roda: um cmd oculto espera o app fechar e apaga a pasta (ou só o exe, se não estiver instalado)
        string del = Installer.IsInstalledCopy ? $"rmdir /s /q \"{Installer.Dir}\"" : $"del /f /q \"{Application.ExecutablePath}\"";
        Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping 127.0.0.1 -n 3 >nul & {del}")
        { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
        Quit();
    }

    public void Quit()
    {
        SystemEvents.UserPreferenceChanged -= PrefChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        wait.Unregister(null);
        removeWait.Unregister(null);
        hook.Dispose();
        airplane.Dispose();
        brightness.Dispose();
        updates?.Stop();
        tray.Visible = false;
        tray.Dispose();
        form?.Close();
        osd.Close();
        player.Close();
        volume.Close();
        widget.Close();
        ExitThread();
    }
}

