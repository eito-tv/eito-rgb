using System.Numerics;

namespace EitoRgb.Core;

/// <summary>Los colores de las 80 teclas, tres bytes por tecla en el orden de <see cref="KeyMap.Keys"/>, y cómo los entiende el teclado.</summary>
public static class KeyColors
{
    public const int KeyCount = 80, Length = KeyCount * 3;

    /// <summary>
    /// El teclado toma cada número como cantidad de luz y la pantalla no. Es la misma curva que toLight en motor.js.
    /// </summary>
    static readonly byte[] Light = Curve(2.2), Seen = Curve(1 / 2.2);

    static byte[] Curve(double power) => [.. Enumerable.Range(0, 256).Select(v => (byte)Math.Floor(255 * Math.Pow(v / 255.0, power) + .5))];

    /// <summary>Los colores de las 80 teclas, sacados de una imagen de 378 bytes.</summary>
    public static byte[] FromPicture(ReadOnlySpan<byte> picture)
    {
        var colors = new byte[Length];
        for (var key = 0; key < KeyCount; key++) picture.Slice(KeyMap.Keys[key].Slot * 3, 3).CopyTo(colors.AsSpan(key * 3));
        return colors;
    }

    public static byte[] ToPicture(ReadOnlySpan<byte> colors)
    {
        if (colors.Length != Length) throw new ArgumentException("Hacen falta los colores de las 80 teclas.");
        var picture = new byte[Protocol.PictureLength];
        for (var key = 0; key < KeyCount; key++) colors.Slice(key * 3, 3).CopyTo(picture.AsSpan(KeyMap.Keys[key].Slot * 3));
        return picture;
    }

    /// <summary>De un color como se ve en pantalla, de 0 a 1, a la cantidad de luz del teclado.</summary>
    public static byte[] ToLight(Vector3 color) => [Light[Byte(color.X)], Light[Byte(color.Y)], Light[Byte(color.Z)]];

    /// <summary>Lo contrario: cómo se ve en pantalla una cantidad de luz de 0 a 1.</summary>
    public static byte[] ToSeen(Vector3 light) => [Seen[Byte(light.X)], Seen[Byte(light.Y)], Seen[Byte(light.Z)]];

    static byte Byte(float value) => (byte)(Math.Clamp(value, 0, 1) * 255 + .5f);
}
