using System.Runtime.InteropServices;

namespace EitoRgb.Core;

/// <summary>Una copia diminuta de la pantalla, por filas. Cada píxel son cuatro bytes: azul, verde, rojo y uno sin usar.</summary>
public sealed record ScreenImage(int Width, int Height, byte[] Pixels);

/// <summary>De dónde salen los colores de la pantalla.</summary>
public interface IScreenInput : IDisposable
{
    /// <returns>Null si la pantalla no ha cambiado desde la última vez.</returns>
    ScreenImage? Read();
}

/// <param name="Id">El nombre que le da Windows.</param>
public sealed record ScreenInfo(string Id, int Width, int Height, bool Main);

/// <summary>
/// Copia la pantalla con Desktop Duplication. La tarjeta gráfica la reduce a unos 60 píxeles de ancho y solo eso
/// llega a la memoria normal, así que casi no le quita nada a un juego. No se guarda ni se envía.
/// </summary>
public sealed unsafe class ScreenCapture : IScreenInput
{
    const int WantedWidth = 64;
    const int WaitTimeout = unchecked((int)0x887A0027), StillDrawing = unchecked((int)0x887A000A), NotFound = unchecked((int)0x887A0002);
    const string Unavailable = "Windows no deja ver la pantalla en este momento. Se intentará de nuevo.";

    static readonly Guid Factory1 = new("770aae78-f26f-4dba-a829-253c83d1b387"), Output1 = new("00cddea8-939b-4b83-a340-a685226666cc"),
        Texture2D = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

    nint _device, _context, _duplication, _reduced, _view, _readable;
    uint _level;
    int _width, _height, _rotation;
    bool _pending;

    /// <param name="screen">El nombre de <see cref="ScreenInfo"/>. Sin él, o si ya no está conectada, la principal.</param>
    /// <exception cref="InvalidOperationException">No se puede ver ahora, por ejemplo con el equipo bloqueado.</exception>
    public ScreenCapture(string? screen = null)
    {
        try
        {
            var id = All() is var all && all.Any(s => s.Id == screen) ? screen : (all.FirstOrDefault(s => s.Main) ?? all.FirstOrDefault())?.Id;
            Visit((adapter, output, description) =>
            {
                if (Name(description) != id) return false;
                Start(adapter, output);
                return true;
            });
            if (_duplication == 0) throw new InvalidOperationException("No hay ninguna pantalla encendida.");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public static IReadOnlyList<ScreenInfo> All()
    {
        var screens = new List<ScreenInfo>();
        Visit((_, _, description) =>
        {
            var area = description.Area;
            screens.Add(new(Name(description), area.Right - area.Left, area.Bottom - area.Top, area is { Left: 0, Top: 0 }));
            return false;
        });
        return screens;
    }

    /// <summary>
    /// Recoge la imagen que encargó la vez anterior y encarga la siguiente. En ese orden: en un juego la pantalla cambia
    /// siempre, y encargar otra antes de recoger haría que nunca hubiera una lista.
    /// </summary>
    public ScreenImage? Read()
    {
        var image = _pending ? Collect() : null;
        if (!_pending) CopyLatest();
        return image;
    }

    void Start(nint adapter, nint output)
    {
        nint device, context, output1 = 0, duplication, reduced, view, readable;
        // Con la tarjeta a la que está conectada esa pantalla: en un portátil con dos, la otra no puede copiarla.
        Check(D3D11CreateDevice(adapter, 0, 0, 0x20, 0, 0, 7, &device, null, &context));
        (_device, _context) = (device, context);
        Check(Marshal.QueryInterface(output, Output1, out output1));
        try { Check(((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)Method(output1, 22))(output1, _device, &duplication)); }
        finally { Marshal.Release(output1); }
        _duplication = duplication;

        DuplicationDescription description;
        ((delegate* unmanaged[Stdcall]<nint, DuplicationDescription*, void>)Method(_duplication, 7))(_duplication, &description);
        _rotation = description.Rotation;
        while (description.Width >> (int)_level > WantedWidth) _level++;
        (_width, _height) = ((int)Math.Max(1, description.Width >> (int)_level), (int)Math.Max(1, description.Height >> (int)_level));

        const int Bgra = 87, ShaderResource = 8, RenderTarget = 32, GenerateMips = 1, Staging = 3, CpuRead = 0x20000;
        var texture = new TextureDescription
        {
            Width = description.Width, Height = description.Height, Levels = _level + 1, Count = 1, Format = Bgra, Samples = 1,
            Bind = ShaderResource | RenderTarget, Flags = GenerateMips,
        };
        Check(CreateTexture(&texture, &reduced));
        _reduced = reduced;
        Check(((delegate* unmanaged[Stdcall]<nint, nint, nint, nint*, int>)Method(_device, 7))(_device, _reduced, 0, &view));
        _view = view;
        texture = new() { Width = (uint)_width, Height = (uint)_height, Levels = 1, Count = 1, Format = Bgra, Samples = 1, Usage = Staging, CpuAccess = CpuRead };
        Check(CreateTexture(&texture, &readable));
        _readable = readable;
    }

    int CreateTexture(TextureDescription* description, nint* texture) =>
        ((delegate* unmanaged[Stdcall]<nint, TextureDescription*, nint, nint*, int>)Method(_device, 5))(_device, description, 0, texture);

    /// <summary>Si hay una imagen nueva, encarga a la tarjeta gráfica reducirla.</summary>
    void CopyLatest()
    {
        FrameInformation information;
        nint resource;
        var result = ((delegate* unmanaged[Stdcall]<nint, uint, FrameInformation*, nint*, int>)Method(_duplication, 8))(_duplication, 0, &information, &resource);
        if (result == WaitTimeout) return;
        Check(result);
        try
        {
            if (information.LastPresent == 0) return; // Solo se movió el puntero.
            Check(Marshal.QueryInterface(resource, Texture2D, out var texture));
            try
            {
                Copy(_reduced, texture, 0);
                ((delegate* unmanaged[Stdcall]<nint, nint, void>)Method(_context, 54))(_context, _view);
                Copy(_readable, _reduced, _level);
                ((delegate* unmanaged[Stdcall]<nint, void>)Method(_context, 111))(_context);
                _pending = true;
            }
            finally { Marshal.Release(texture); }
        }
        finally
        {
            Marshal.Release(resource);
            ((delegate* unmanaged[Stdcall]<nint, int>)Method(_duplication, 14))(_duplication);
        }
    }

    void Copy(nint target, nint source, uint sourceLevel) =>
        ((delegate* unmanaged[Stdcall]<nint, nint, uint, uint, uint, uint, nint, uint, nint, void>)Method(_context, 46))(_context, target, 0, 0, 0, 0, source, sourceLevel, 0);

    /// <summary>Recoge la imagen pequeña si ya está lista. No espera a la tarjeta gráfica: si está ocupada, será la próxima vez.</summary>
    ScreenImage? Collect()
    {
        const uint Read = 1, DoNotWait = 0x100000;
        Mapped mapped;
        var result = ((delegate* unmanaged[Stdcall]<nint, nint, uint, uint, uint, Mapped*, int>)Method(_context, 14))(_context, _readable, 0, Read, DoNotWait, &mapped);
        if (result == StillDrawing) return null;
        Check(result);
        _pending = false;
        try
        {
            // La imagen llega como la dibuja el panel: en una pantalla girada hay que ponerla derecha.
            var turned = _rotation is 2 or 4;
            var (width, height) = turned ? (_height, _width) : (_width, _height);
            var pixels = new byte[width * height * 4];
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                {
                    var (column, row) = Turned(_rotation, width, height, x, y);
                    new ReadOnlySpan<byte>((byte*)mapped.Data + row * mapped.RowPitch + column * 4, 4).CopyTo(pixels.AsSpan((y * width + x) * 4));
                }
            return new(width, height, pixels);
        }
        finally { ((delegate* unmanaged[Stdcall]<nint, nint, uint, void>)Method(_context, 15))(_context, _readable, 0); }
    }

    /// <summary>Dónde está en la imagen del panel un punto de la imagen derecha, de <paramref name="width"/> por <paramref name="height"/>.</summary>
    internal static (int Column, int Row) Turned(int rotation, int width, int height, int x, int y) => rotation switch
    {
        2 => (y, width - 1 - x),
        3 => (width - 1 - x, height - 1 - y),
        4 => (height - 1 - y, x),
        _ => (x, y),
    };

    public void Dispose()
    {
        foreach (var item in new[] { _readable, _view, _reduced, _duplication, _context, _device })
            if (item != 0) Marshal.Release(item);
        _readable = _view = _reduced = _duplication = _context = _device = 0;
    }

    /// <summary>Recorre las pantallas encendidas de todas las tarjetas gráficas hasta que <paramref name="visit"/> diga que ya está.</summary>
    static void Visit(Func<nint, nint, OutputDescription, bool> visit)
    {
        Check(CreateDXGIFactory1(Factory1, out var factory));
        try
        {
            for (uint a = 0; ; a++)
            {
                nint adapter;
                if (((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)Method(factory, 12))(factory, a, &adapter) == NotFound) return;
                try
                {
                    for (uint o = 0; ; o++)
                    {
                        nint output;
                        // Una tarjeta sin pantallas contesta NotFound a la primera.
                        if (((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)Method(adapter, 7))(adapter, o, &output) < 0) break;
                        try
                        {
                            OutputDescription description;
                            Check(((delegate* unmanaged[Stdcall]<nint, OutputDescription*, int>)Method(output, 7))(output, &description));
                            if (description.Attached != 0 && visit(adapter, output, description)) return;
                        }
                        finally { Marshal.Release(output); }
                    }
                }
                finally { Marshal.Release(adapter); }
            }
        }
        finally { Marshal.Release(factory); }
    }

    static string Name(OutputDescription description) => new string(description.Name, 0, 32).TrimEnd('\0');
    static void* Method(nint instance, int index) => (*(void***)instance)[index];

    static void Check(int result)
    {
        if (result < 0) throw new InvalidOperationException(Unavailable, Marshal.GetExceptionForHR(result));
    }

    struct Rectangle { public int Left, Top, Right, Bottom; }
    struct OutputDescription { public fixed char Name[32]; public Rectangle Area; public int Attached, Rotation; public nint Monitor; }
    struct DuplicationDescription { public uint Width, Height, RefreshTop, RefreshBottom, Format, ScanLine, Scaling; public int Rotation, InMemory; }
    struct FrameInformation { public long LastPresent, LastPointer; public uint Accumulated; public int Coalesced, Masked, X, Y, Visible; public uint Metadata, Shape; }
    struct TextureDescription { public uint Width, Height, Levels, Count, Format, Samples, Quality, Usage, Bind, CpuAccess, Flags; }
    struct Mapped { public nint Data; public uint RowPitch, DepthPitch; }

    [DllImport("dxgi.dll")]
    static extern int CreateDXGIFactory1(in Guid type, out nint factory);

    [DllImport("d3d11.dll")]
    static extern int D3D11CreateDevice(nint adapter, int driver, nint software, uint flags, nint levels, uint levelCount, uint sdk, nint* device, int* level, nint* context);
}
