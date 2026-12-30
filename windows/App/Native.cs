using System.Runtime.InteropServices;

namespace EitoRgb.App;

static class Native
{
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
}
