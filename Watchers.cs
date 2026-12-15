using System;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace GlowBar;

/// <summary>Modo avião: o Windows guarda o estado em SystemRadioState e o registro avisa quando muda (sem polling).</summary>
sealed class AirplaneWatch : IDisposable
{
    [DllImport("advapi32")] static extern int RegNotifyChangeKeyValue(SafeRegistryHandle key, bool subtree, int filter, SafeWaitHandle evt, bool async);

    readonly RegistryKey key;
    readonly AutoResetEvent evt = new(false);
    readonly RegisteredWaitHandle wait;
    bool last;

    public bool On => key?.GetValue(null) is int v && v != 0;

    public AirplaneWatch(Action<bool> changed)
    {
        try { key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\RadioManagement\SystemRadioState"); } catch { }
        if (key == null) return; // Windows sem gerenciamento de rádio: sem aviso
        last = On;
        Arm();
        wait = ThreadPool.RegisterWaitForSingleObject(evt, (o, t) =>
        {
            Arm(); // rearma antes de ler, para não perder uma troca rápida
            bool now = On;
            if (now != last) { last = now; changed(now); }
        }, null, -1, false);
    }

    // LAST_SET | THREAD_AGNOSTIC (a thread do pool pode sumir sem cancelar o aviso)
    void Arm() => RegNotifyChangeKeyValue(key.Handle, false, 0x4 | 0x10000000, evt.SafeWaitHandle, true);

    public void Dispose() { wait?.Unregister(null); key?.Dispose(); }
}

/// <summary>Brilho da tela do notebook (tecla, controle do Windows ou app), pelo evento do WMI.</summary>
sealed class BrightnessWatch : IDisposable
{
    readonly ManagementEventWatcher watcher;

    /// <summary>Brilho atual (0 a 100); 60 quando o Windows não controla o brilho desta tela.</summary>
    public int Level
    {
        get
        {
            try
            {
                using var q = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness");
                foreach (ManagementObject m in q.Get()) using (m) return Convert.ToInt32(m["CurrentBrightness"]);
            }
            catch { }
            return 60;
        }
    }

    public BrightnessWatch(Action<int> changed)
    {
        try
        {
            watcher = new ManagementEventWatcher(new ManagementScope(@"root\WMI"), new EventQuery("SELECT * FROM WmiMonitorBrightnessEvent"));
            watcher.EventArrived += (s, e) => changed(Convert.ToInt32(e.NewEvent["Brightness"]));
            watcher.Start();
        }
        catch { watcher?.Dispose(); watcher = null; } // PC de mesa com monitor externo: o Windows não controla o brilho
    }

    public void Dispose() { try { watcher?.Stop(); } catch { } watcher?.Dispose(); }
}
