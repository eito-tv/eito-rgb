using System.Runtime.InteropServices;

namespace EitoRgb.App;

static class Native
{
    public const int Input = 0x00FF;
    public const int DeviceChange = 0x0219, DeviceArrival = 0x8000, DeviceRemoved = 0x8004;
    public const uint AnyProcess = uint.MaxValue;
    public const nint Broadcast = 0xFFFF;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DeviceInterface
    {
        public int Size, Type, Reserved;
        public Guid Class;
        public char Name;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern nint RegisterDeviceNotification(nint window, ref DeviceInterface filter, int flags);
    [DllImport("user32.dll")] public static extern bool UnregisterDeviceNotification(nint handle);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll")] public static extern bool PostMessage(nint window, int message, nint w, nint l);
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(uint process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool ShutdownBlockReasonCreate(nint window, string reason);
    [DllImport("user32.dll")] public static extern bool ShutdownBlockReasonDestroy(nint window);
    [DllImport("user32.dll")] static extern nint MonitorFromPoint(Point point, uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);

    /// <summary>Windows avisa cuando se conecta o desconecta un HID. Así no hace falta sondear.</summary>
    public static nint WatchHid(nint window, Guid hidClass)
    {
        var filter = new DeviceInterface { Size = Marshal.SizeOf<DeviceInterface>(), Type = 5, Class = hidClass };
        return RegisterDeviceNotification(window, ref filter, 0);
    }

    public static string DevicePath(nint data) =>
        Marshal.ReadInt32(data, 4) == 5 ? Marshal.PtrToStringUni(data + (int)Marshal.OffsetOf<DeviceInterface>(nameof(DeviceInterface.Name))) ?? "" : "";

    /// <summary>Escala del monitor que contiene el punto. 96 equivale al 100 %.</summary>
    public static int DpiAt(Point point) =>
        GetDpiForMonitor(MonitorFromPoint(point, 2), 0, out var dpi, out _) == 0 ? (int)dpi : 96;

    public static void DarkTitleBar(nint window, Color caption, Color text)
    {
        Set(20, 1);
        Set(35, ColorTranslator.ToWin32(caption));
        Set(36, ColorTranslator.ToWin32(text));
        void Set(int attribute, int value) => _ = DwmSetWindowAttribute(window, attribute, ref value, sizeof(int));
    }

    [StructLayout(LayoutKind.Sequential)]
    struct RawDevice { public ushort Page, Usage; public int Flags; public nint Window; }

    /// <summary>La cabecera y los datos de una tecla, como los entrega Windows en 64 bits.</summary>
    [StructLayout(LayoutKind.Sequential)]
    struct RawKey { public int Type, Size; public nint Device, Extra; public ushort Code, Flags, Reserved, Virtual; public uint Message, More; }

    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(RawDevice[] devices, int count, int size);
    [DllImport("user32.dll")] static extern int GetRawInputData(nint input, uint command, out RawKey data, ref int size, int header);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetRawInputDeviceInfo(nint device, uint command, char[]? data, ref int size);

    /// <summary>Pide, o deja de pedir, que Windows avise de las teclas aunque la ventana no esté delante. No las bloquea ni las cambia.</summary>
    public static bool WatchKeys(nint window, bool on) =>
        RegisterRawInputDevices([new RawDevice { Page = 1, Usage = 6, Flags = on ? 0x100 : 1, Window = on ? window : 0 }], 1, Marshal.SizeOf<RawDevice>());

    /// <summary>De qué teclado viene, qué posición y si se pulsó. Null si no es una tecla.</summary>
    public static (nint Device, int Code, bool Extended, bool Down)? ReadKey(nint input)
    {
        var size = Marshal.SizeOf<RawKey>();
        if (GetRawInputData(input, 0x10000003, out var key, ref size, 8 + 2 * nint.Size) <= 0 || key.Type != 1) return null;
        return (key.Device, key.Code, (key.Flags & 2) != 0, (key.Flags & 1) == 0);
    }

    public static string RawDeviceName(nint device)
    {
        var size = 0;
        if (device == 0 || GetRawInputDeviceInfo(device, 0x20000007, null, ref size) != 0 || size is <= 0 or > 2000) return "";
        var name = new char[size];
        return GetRawInputDeviceInfo(device, 0x20000007, name, ref size) > 0 ? new string(name).TrimEnd('\0') : "";
    }
}
