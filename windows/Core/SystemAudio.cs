using System.Runtime.InteropServices;

namespace EitoRgb.Core;

/// <summary>De dónde sale el sonido que se dibuja.</summary>
public interface IAudioInput : IDisposable
{
    int SampleRate { get; }
    /// <summary>Entrega lo que haya sonado desde la última vez, en un solo canal de -1 a 1.</summary>
    void Read(Action<ReadOnlySpan<float>> receive);
}

/// <summary>
/// El sonido que sale por los altavoces o los audífonos, capturado con WASAPI. No usa el micrófono,
/// y solo se mira para dibujar: no se guarda ni sale de esta clase.
/// </summary>
public sealed class SystemAudio : IAudioInput
{
    const int Render = 0, Multimedia = 1, AllContexts = 23, Shared = 0, Loopback = 0x20000, Silent = 2;
    const long BufferTime = 2_000_000; // 200 ms, en unidades de 100 ns.

    readonly IAudioClient _client;
    readonly IAudioCaptureClient _capture;
    readonly string _device;
    readonly int _channels;
    float[] _mono = [];
    long _checked = Environment.TickCount64;

    public int SampleRate { get; }

    /// <exception cref="InvalidOperationException">No hay salida de sonido o Windows no deja escucharla.</exception>
    public SystemAudio()
    {
        try
        {
            var device = DefaultDevice();
            Check(device.GetId(out _device));
            Check(device.Activate(typeof(IAudioClient).GUID, AllContexts, 0, out var client));
            _client = (IAudioClient)client;
            Check(_client.GetMixFormat(out var format));
            try
            {
                // WAVEFORMATEX: canales en 2, frecuencia en 4 y bits en 14. Windows mezcla siempre en coma flotante de 32 bits.
                _channels = Marshal.ReadInt16(format, 2);
                SampleRate = Marshal.ReadInt32(format, 4);
                if (Marshal.ReadInt16(format, 14) != 32 || _channels < 1 || SampleRate < 8000) throw new InvalidOperationException(Unavailable);
                Check(_client.Initialize(Shared, Loopback, BufferTime, 0, format, 0));
            }
            finally { Marshal.FreeCoTaskMem(format); }
            Check(_client.GetService(typeof(IAudioCaptureClient).GUID, out var capture));
            _capture = (IAudioCaptureClient)capture;
            Check(_client.Start());
        }
        catch (COMException e) { throw new InvalidOperationException(Unavailable, e); }
    }

    const string Unavailable = "No hay una salida de sonido que se pueda usar. Conecta unos altavoces o audífonos.";

    static void Check(int result) => Marshal.ThrowExceptionForHR(result);

    static IMMDevice DefaultDevice()
    {
        Check(((IMMDeviceEnumerator)(object)new MMDeviceEnumerator()).GetDefaultAudioEndpoint(Render, Multimedia, out var device));
        return device;
    }

    /// <exception cref="InvalidOperationException">Cambió la salida de sonido. Hay que volver a abrirla.</exception>
    public unsafe void Read(Action<ReadOnlySpan<float>> receive)
    {
        try
        {
            if (Environment.TickCount64 - _checked > 1000)
            {
                _checked = Environment.TickCount64;
                Check(DefaultDevice().GetId(out var device));
                if (device != _device) throw new InvalidOperationException("Cambió la salida de sonido.");
            }
            while (true)
            {
                Check(_capture.GetNextPacketSize(out var frames));
                if (frames == 0) return;
                Check(_capture.GetBuffer(out var data, out frames, out var flags, out _, out _));
                if (_mono.Length < frames) _mono = new float[frames];
                var mono = _mono.AsSpan(0, (int)frames);
                if ((flags & Silent) != 0) mono.Clear();
                else Mix(new ReadOnlySpan<float>((void*)data, checked((int)frames * _channels)), mono);
                Check(_capture.ReleaseBuffer(frames));
                receive(mono);
            }
        }
        catch (COMException e) { throw new InvalidOperationException("Se perdió la salida de sonido.", e); }
    }

    void Mix(ReadOnlySpan<float> samples, Span<float> mono)
    {
        for (var frame = 0; frame < mono.Length; frame++)
        {
            var sum = 0f;
            for (var channel = 0; channel < _channels; channel++) sum += samples[frame * _channels + channel];
            mono[frame] = float.IsFinite(sum) ? sum / _channels : 0;
        }
    }

    public void Dispose()
    {
        _client?.Stop();
        if (_capture is not null) Marshal.ReleaseComObject(_capture);
        if (_client is not null) Marshal.ReleaseComObject(_client);
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] sealed class MMDeviceEnumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int state, out nint devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(in Guid type, int context, nint parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        [PreserveSig] int OpenPropertyStore(int access, out nint store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int shareMode, int flags, long buffer, long period, nint format, nint session);
        [PreserveSig] int GetBufferSize(out uint frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint frames);
        [PreserveSig] int IsFormatSupported(int shareMode, nint format, out nint closest);
        [PreserveSig] int GetMixFormat(out nint format);
        [PreserveSig] int GetDevicePeriod(out long period, out long minimum);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(nint handle);
        [PreserveSig] int GetService(in Guid type, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    }

    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out nint data, out uint frames, out int flags, out ulong position, out ulong time);
        [PreserveSig] int ReleaseBuffer(uint frames);
        [PreserveSig] int GetNextPacketSize(out uint frames);
    }
}
