using System;
using System.Runtime.InteropServices;

namespace GlowBar;

/// <summary>Volume principal do Windows (o mesmo do ícone de som), pela API de áudio do sistema.</summary>
static class Volume
{
    /// <summary>A API respondeu na inicialização. Sem ela o app não intercepta as teclas de volume.</summary>
    public static readonly bool Ok = Read(out _, out _);

    static IAudioEndpointVolume Endpoint()
    {
        var e = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        try
        {
            e.GetDefaultAudioEndpoint(0 /*eRender*/, 1 /*eMultimedia*/, out var dev); // dispositivo padrão de agora: pode ter mudado
            var iid = typeof(IAudioEndpointVolume).GUID;
            dev.Activate(ref iid, 23 /*CLSCTX_ALL*/, IntPtr.Zero, out var o);
            Marshal.ReleaseComObject(dev);
            return (IAudioEndpointVolume)o;
        }
        finally { Marshal.ReleaseComObject(e); }
    }

    public static bool Read(out float level, out bool mute)
    {
        level = 0; mute = false;
        try
        {
            var v = Endpoint();
            v.GetMasterVolumeLevelScalar(out level);
            v.GetMute(out mute);
            Marshal.ReleaseComObject(v);
            return true;
        }
        catch { return false; } // sem dispositivo de som
    }

    /// <summary>Sobe ou desce em passos de 2%, como as teclas do Windows; mexer no volume tira o mudo.</summary>
    public static bool Change(float delta, out float level, out bool mute)
    {
        level = 0; mute = false;
        try
        {
            var v = Endpoint();
            var ctx = Guid.Empty;
            v.GetMasterVolumeLevelScalar(out level);
            level = (float)Math.Max(0, Math.Min(1, Math.Round((level + delta) * 50) / 50));
            v.SetMasterVolumeLevelScalar(level, ref ctx);
            v.SetMute(false, ref ctx);
            Marshal.ReleaseComObject(v);
            return true;
        }
        catch { return false; }
    }

    public static bool ToggleMute(out float level, out bool mute)
    {
        level = 0; mute = false;
        try
        {
            var v = Endpoint();
            var ctx = Guid.Empty;
            v.GetMasterVolumeLevelScalar(out level);
            v.GetMute(out mute);
            mute = !mute;
            v.SetMute(mute, ref ctx);
            Marshal.ReleaseComObject(v);
            return true;
        }
        catch { return false; }
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, int mask, out IntPtr devices); // não usado; só ocupa a posição na tabela
        void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        void Activate(ref Guid iid, int ctx, IntPtr par, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
    }

    // a ordem dos métodos tem que bater com a interface nativa
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(IntPtr notify);
        void UnregisterControlChangeNotify(IntPtr notify);
        void GetChannelCount(out uint count);
        void SetMasterVolumeLevel(float db, ref Guid ctx);
        void SetMasterVolumeLevelScalar(float level, ref Guid ctx);
        void GetMasterVolumeLevel(out float db);
        void GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel(uint ch, float db, ref Guid ctx);
        void SetChannelVolumeLevelScalar(uint ch, float level, ref Guid ctx);
        void GetChannelVolumeLevel(uint ch, out float db);
        void GetChannelVolumeLevelScalar(uint ch, out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
}
