using System.Runtime.InteropServices;
using System.Text;

namespace EitoRgb.App;

/// <summary>Un carácter y cómo se escribe con el idioma de teclado que usa Windows.</summary>
/// <param name="C">El carácter.</param>
/// <param name="Tecla">Número de tecla de USB.</param>
/// <param name="Con">Shift y Alt Gr, si hacen falta, con sus números de USB.</param>
/// <param name="Muerta">Espera a la tecla siguiente, como los acentos.</param>
public sealed record TypedSymbol(string C, int Tecla, int[] Con, bool Muerta);

/// <summary>
/// Qué escribe cada tecla según el idioma que tiene Windows. El teclado solo envía números de tecla: que uno dé una arroba o unas
/// comillas lo decide Windows. Solo pregunta. No escucha ni cambia nada.
/// </summary>
public static class TypingLayout
{
    const int Shift = 225, AltGr = 230;

    /// <summary>Las teclas que escriben algo: su número de USB y el código con el que las conoce Windows.</summary>
    static readonly (int Usage, uint Scan)[] Keys =
    [
        .. new uint[] { 0x1E, 0x30, 0x2E, 0x20, 0x12, 0x21, 0x22, 0x23, 0x17, 0x24, 0x25, 0x26, 0x32, 0x31, 0x18, 0x19, 0x10, 0x13, 0x1F, 0x14, 0x16, 0x2F, 0x11, 0x2D, 0x15, 0x2C }
            .Select((scan, i) => (4 + i, scan)),
        .. Enumerable.Range(0, 10).Select(i => (30 + i, (uint)(2 + i))),
        (45, 0x0C), (46, 0x0D), (47, 0x1A), (48, 0x1B), (49, 0x2B), (51, 0x27), (52, 0x28), (53, 0x29), (54, 0x33), (55, 0x34), (56, 0x35),
        (100, 0x56), // La que falta en los teclados americanos. En español da < y >.
    ];

    [DllImport("user32.dll")] static extern nint GetKeyboardLayout(uint thread);
    [DllImport("user32.dll")] static extern uint MapVirtualKeyEx(uint code, uint kind, nint layout);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int ToUnicodeEx(uint key, uint scan, byte[] state, [Out] StringBuilder text, int size, uint flags, nint layout);

    /// <summary>Todos los caracteres, cada uno con la forma más corta de escribirlo.</summary>
    public static IReadOnlyList<TypedSymbol> Read()
    {
        var layout = GetKeyboardLayout(0);
        var found = new Dictionary<string, TypedSymbol>();
        foreach (var with in new int[][] { [], [Shift], [AltGr], [Shift, AltGr] })
        {
            var state = new byte[256];
            if (with.Contains(Shift)) state[0x10] = 0x80;
            if (with.Contains(AltGr)) state[0x11] = state[0x12] = 0x80; // Windows trata Alt Gr como Ctrl + Alt.
            foreach (var (usage, scan) in Keys)
            {
                var text = new StringBuilder(8);
                // El 4 pide que no cambie el estado del teclado: así un acento a medias no se queda esperando.
                var count = ToUnicodeEx(MapVirtualKeyEx(scan, 3, layout), scan, state, text, text.Capacity, 4, layout);
                if (Math.Abs(count) != 1 || text.Length == 0 || char.IsControl(text[0]) || char.IsWhiteSpace(text[0])) continue;
                found.TryAdd(text[0].ToString(), new(text[0].ToString(), usage, with, count < 0));
            }
        }
        return [.. found.Values];
    }
}
