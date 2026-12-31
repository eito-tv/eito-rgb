using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace EitoRgb.Core;

/// <summary>
/// HID de Windows para la interfaz de configuración del R82 HE. No abre la interfaz de teclas
/// ni conserva rutas USB o números de serie.
/// </summary>
public sealed class HidTransport : IKeyboardTransport
{
    const string Board = "vid_3151&pid_502d", Hardware = Board + "&mi_02";
    const uint GenericReadWrite = 0xC0000000, ShareAll = 3, OpenExisting = 3;
    const int SharingViolation = 32, AccessDenied = 5;

    /// <summary>Clase de interfaz HID, para los avisos de conexión de Windows.</summary>
    public static Guid InterfaceClass
    {
        get { HidD_GetHidGuid(out var guid); return guid; }
    }

    /// <summary>Cualquier parte del R82 HE, también las que envían las teclas a Windows, que no son la de los ajustes.</summary>
    public static bool IsBoard(string interfacePath) => interfacePath.Contains(Board, StringComparison.OrdinalIgnoreCase);

    /// <summary>Indica si un aviso de Windows se refiere a un teclado compatible.</summary>
    public static bool Concerns(string interfacePath) => interfacePath.Contains(Hardware, StringComparison.OrdinalIgnoreCase);

    public Discovery Discover() => Find().Result;

    static (Discovery Result, string? Path) Find()
    {
        var matches = new List<string>();
        var similar = false;
        foreach (var path in Interfaces())
        {
            if (!Concerns(path)) continue;
            // Sin permiso de lectura ni escritura: Windows solo da los descriptores.
            using var handle = CreateFile(path, 0, ShareAll, 0, OpenExisting, 0, 0);
            if (handle.IsInvalid) continue;
            similar = true;
            if (IsR82(handle)) matches.Add(path);
        }
        return matches.Count switch
        {
            1 => (Discovery.Single, matches[0]),
            > 1 => (Discovery.Multiple, null),
            _ => (similar ? Discovery.Incompatible : Discovery.Absent, null),
        };
    }

    static bool IsR82(SafeFileHandle handle)
    {
        var attributes = new HidAttributes { Size = Marshal.SizeOf<HidAttributes>() };
        if (!HidD_GetAttributes(handle, ref attributes)
            || attributes is not { VendorId: 0x3151, ProductId: 0x502D, Version: 0x0507 }) return false;
        var name = new char[128];
        if (!HidD_GetProductString(handle, name, name.Length * sizeof(char))
            || !new string(name).TrimEnd('\0').Trim().Equals("R82HE", StringComparison.OrdinalIgnoreCase)) return false;
        if (!HidD_GetPreparsedData(handle, out var data)) return false;
        try
        {
            var caps = new ushort[32];
            return HidP_GetCaps(data, caps) == 0x110000 && caps[0] == 2 && caps[1] == 0xFFFF && caps[4] == Protocol.ReportLength + 1;
        }
        finally { HidD_FreePreparsedData(data); }
    }

    public IKeyboardChannel Open()
    {
        var (result, path) = Find();
        if (result != Discovery.Single) throw Lost(null);
        // Mejor sin compartir. No siempre se puede: GameInput, Steam o G HUB suelen dejar abiertos
        // todos los HID. Entonces la interferencia se detecta por respuestas cruzadas y lecturas dobles.
        var error = 0;
        foreach (var share in (uint[])[0, ShareAll])
        {
            var handle = CreateFile(path!, GenericReadWrite, share, 0, OpenExisting, 0, 0);
            if (!handle.IsInvalid) return new Channel(handle);
            error = Marshal.GetLastPInvokeError();
            handle.Dispose();
        }
        throw error is SharingViolation or AccessDenied
            ? new KeyboardException(Fault.Busy, "Otro programa tiene bloqueado el teclado. Cierra GearHub, la pestaña del editor web y otros controles RGB, y vuelve a comprobar.")
            : Lost(new Win32Exception(error));
    }

    static KeyboardException Lost(Exception? inner) =>
        new(Fault.Disconnected, "Se perdió la conexión con el teclado. Revisa el cable y vuelve a comprobar.", inner);

    static IEnumerable<string> Interfaces()
    {
        var guid = InterfaceClass;
        // La lista puede crecer entre las dos llamadas si se conecta algo.
        for (var attempt = 0; attempt < 4; attempt++)
        {
            if (CM_Get_Device_Interface_List_Size(out var size, guid, null, 0) != 0) return [];
            var buffer = new char[size];
            var result = CM_Get_Device_Interface_List(guid, null, buffer, size, 0);
            if (result == 0) return new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);
            if (result != 0x1A) return []; // CR_BUFFER_SMALL
        }
        return [];
    }

    sealed class Channel(SafeFileHandle handle) : IKeyboardChannel
    {
        public void Send(ReadOnlySpan<byte> report)
        {
            var data = new byte[Protocol.ReportLength + 1]; // El primer byte es el ID de informe 0.
            report.CopyTo(data.AsSpan(1));
            if (!HidD_SetFeature(handle, data, data.Length)) throw Lost(new Win32Exception(Marshal.GetLastPInvokeError()));
        }

        public byte[] Receive()
        {
            var data = new byte[Protocol.ReportLength + 1];
            if (!HidD_GetFeature(handle, data, data.Length)) throw Lost(new Win32Exception(Marshal.GetLastPInvokeError()));
            return data[1..];
        }

        public void Dispose() => handle.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    struct HidAttributes
    {
        public int Size;
        public ushort VendorId, ProductId, Version;
    }

    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("hid.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_GetAttributes(SafeFileHandle handle, ref HidAttributes attributes);
    [DllImport("hid.dll", SetLastError = true, CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_GetProductString(SafeFileHandle handle, [Out] char[] buffer, int bytes);
    [DllImport("hid.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out nint data);
    [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_FreePreparsedData(nint data);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(nint data, [Out] ushort[] caps);
    [DllImport("hid.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_SetFeature(SafeFileHandle handle, byte[] data, int length);
    [DllImport("hid.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_GetFeature(SafeFileHandle handle, [In, Out] byte[] data, int length);
    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern SafeFileHandle CreateFile(string path, uint access, uint share, nint security, uint disposition, uint flags, nint template);
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_Interface_List_SizeW", CharSet = CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_List_Size(out int size, in Guid guid, string? device, uint flags);
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_Interface_ListW", CharSet = CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_List(in Guid guid, string? device, [Out] char[] buffer, int size, uint flags);
}
