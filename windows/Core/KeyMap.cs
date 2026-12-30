namespace EitoRgb.Core;

/// <summary>Una tecla: su posición en los datos de color y su sitio en el teclado, en cuartos de tecla.</summary>
public readonly record struct Key(int Slot, int Row, int X, int Width)
{
    /// <summary>Centro en horizontal, de 0 a 1.</summary>
    public double Center => (X + Width / 2.0) / KeyMap.Width;
}

/// <summary>Las 80 teclas del R82 HE, por filas. Las pruebas lo comparan con mapa.js.</summary>
public static class KeyMap
{
    public const int Width = 64, Rows = 6;

    // Anchos. Los negativos son huecos sin tecla.
    static readonly int[][] Widths =
    [
        [4, -2, 4, 4, 4, 4, -2, 4, 4, 4, 4, -2, 4, 4, 4, 4, -2, 4],
        [4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 8, 4],
        [6, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 6, 4],
        [7, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 9, 4],
        [9, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 7, 4, -4],
        [5, 5, 5, 25, 5, 5, -2, 4, 4, 4],
    ];

    static readonly int[][] Slots =
    [
        [0, 6, 12, 18, 24, 30, 36, 42, 48, 54, 60, 66, 72, 84],
        [1, 7, 13, 19, 25, 31, 37, 43, 49, 55, 61, 67, 73, 79, 85],
        [2, 8, 14, 20, 26, 32, 38, 44, 50, 56, 62, 68, 74, 80, 86],
        [3, 9, 15, 21, 27, 33, 39, 45, 51, 57, 63, 69, 81, 87],
        [4, 16, 22, 28, 34, 40, 46, 52, 58, 64, 70, 76, 82],
        [5, 11, 17, 41, 59, 65, 77, 83, 89],
    ];

    public static IReadOnlyList<Key> Keys { get; } = [.. Build()];

    static IEnumerable<Key> Build()
    {
        for (var row = 0; row < Rows; row++)
        {
            int x = 0, index = 0;
            foreach (var width in Widths[row])
            {
                if (width > 0) yield return new(Slots[row][index++], row, x, width);
                x += Math.Abs(width);
            }
        }
    }
}
