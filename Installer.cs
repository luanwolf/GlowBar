using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GlowBar;

/// <summary>
/// Instalação por usuário, sem pedir administrador: o exe vai para %LOCALAPPDATA%\Programs\GlowBar,
/// ganha atalho no Menu Iniciar e aparece em Configurações > Aplicativos instalados.
/// Rodar um exe novo de outro lugar (com o app fechado) atualiza a cópia instalada.
/// </summary>
static class Installer
{
    public static readonly string Version = typeof(Installer).Assembly.GetName().Version.ToString(3); // vem do <Version> do .csproj
    public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "GlowBar");
    public static readonly string Exe = Path.Combine(Dir, "GlowBar.exe");
    static readonly string Shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "GlowBar.lnk");
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\GlowBar";

    public static bool IsInstalledCopy => string.Equals(Path.GetFullPath(Application.ExecutablePath), Path.GetFullPath(Exe), StringComparison.OrdinalIgnoreCase);

    /// <summary>Copia o exe atual para a pasta do app e registra. False se não deu (o app roda de onde está).</summary>
    public static bool Install()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.Copy(Application.ExecutablePath, Exe, true);
            var config = Application.ExecutablePath + ".config";
            if (File.Exists(config)) File.Copy(config, Exe + ".config", true);
            Register();
            return true;
        }
        catch { return false; } // pasta bloqueada ou exe instalado em uso
    }

    public static void Register()
    {
        try
        {
            if (!File.Exists(Shortcut)) CreateShortcut();
            using var k = Registry.CurrentUser.CreateSubKey(UninstallKey);
            k.SetValue("DisplayName", "GlowBar");
            k.SetValue("DisplayVersion", Version);
            k.SetValue("Publisher", "Heyash Softwares"); // Aplicativos instalados
            k.SetValue("DisplayIcon", Exe);
            k.SetValue("InstallLocation", Dir);
            k.SetValue("UninstallString", $"\"{Exe}\" --uninstall");
            k.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024));
            k.SetValue("NoModify", 1);
            k.SetValue("NoRepair", 1);
        }
        catch { } // sem atalho ou sem entrada, o app funciona igual
    }

    public static void Unregister()
    {
        try { File.Delete(Shortcut); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
    }

    /// <summary>Atalho .lnk pelo WScript.Shell, que vem em todo Windows.</summary>
    static void CreateShortcut()
    {
        var t = Type.GetTypeFromProgID("WScript.Shell");
        object shell = Activator.CreateInstance(t), lnk = null;
        try
        {
            lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { Shortcut });
            var lt = lnk.GetType();
            void Set(string name, object value) => lt.InvokeMember(name, BindingFlags.SetProperty, null, lnk, new[] { value });
            Set("TargetPath", Exe);
            Set("WorkingDirectory", Dir);
            Set("Description", "Avisos de teclado, volume, brilho e modo avião, e player de música na barra de tarefas");
            lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
        }
        finally
        {
            if (lnk != null) System.Runtime.InteropServices.Marshal.ReleaseComObject(lnk);
            System.Runtime.InteropServices.Marshal.ReleaseComObject(shell);
        }
    }
}
