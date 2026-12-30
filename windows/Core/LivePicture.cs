using System.Numerics;

namespace EitoRgb.Core;

/// <summary>
/// Cómo dibuja el teclado la música y el color de pantalla, para enseñar lo mismo en la ventana. Sale de ejecutar en un
/// simulador el firmware de un teclado de la misma familia. Ver Protocolo.md.
/// </summary>
public static class LivePicture
{
    /// <summary>Segundos que tarda el arcoíris en dar una vuelta. No cambia con la velocidad.</summary>
    const double Turn = .51;
    const double HuePerColumn = 21 / 255.0;
    static readonly (int Column, int Row)[] Places = [.. KeyMap.Keys.Select(key => ((int)(key.Center * 16), key.Row))];

    /// <param name="mode">El modo que tiene puesto el teclado.</param>
    /// <param name="report">El último informe que recibió.</param>
    /// <param name="colors">Los colores de las 80 teclas, como se ven en pantalla.</param>
    public static void Paint(ReadOnlySpan<byte> mode, ReadOnlySpan<byte> report, double seconds, Span<byte> colors)
    {
        colors.Clear();
        if (report.Length != Protocol.ReportLength || mode.Length != Protocol.ModeLength) return;
        var bands = report.Slice(8, Protocol.BandCount);
        var (layout, level) = (mode[3] >> 4, mode[2] / 4f);
        for (var key = 0; key < Places.Length; key++)
        {
            Vector3 light;
            if (report[0] == Protocol.SetScreenColor) light = new Vector3(report[1], report[2], report[3]) / 255;
            else
            {
                var (column, row) = Places[key];
                var side = layout == 1 ? Math.Max(7 - column, column - 8) : column;
                if (layout == 0 ? bands[column] < KeyMap.Rows - row : side >= bands[row * 2] + bands[row * 2 + 1]) continue;
                light = (mode[3] & 15) == 4 ? new Vector3(mode[4], mode[5], mode[6]) / 255 : Wheel(seconds / Turn - side * HuePerColumn);
            }
            KeyColors.ToSeen(light * level).CopyTo(colors[(key * 3)..]);
        }
    }

    /// <summary>La rueda de color del teclado: rojo, verde y azul se reparten siempre la misma cantidad de luz.</summary>
    static Vector3 Wheel(double turns)
    {
        var place = (turns - Math.Floor(turns)) * 3;
        var part = (float)(place % 1);
        return (int)place switch { 0 => new(1 - part, part, 0), 1 => new(0, 1 - part, part), _ => new(part, 0, 1 - part) };
    }
}
