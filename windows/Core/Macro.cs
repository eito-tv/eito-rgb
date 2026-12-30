namespace EitoRgb.Core;

/// <summary>Un paso de una macro.</summary>
/// <param name="Code">Una tecla, con su número de USB, o un botón del mouse, de 0xF0 a 0xF4.</param>
/// <param name="Down">Se pulsa o se suelta.</param>
/// <param name="Delay">Milisegundos de espera después.</param>
public readonly record struct MacroStep(byte Code, bool Down, int Delay);

/// <summary>
/// Una macro: pasos que el teclado repite solo, aunque la aplicación esté cerrada. Las comparten los cuatro perfiles.
/// Ver Protocolo.md.
/// </summary>
public sealed record Macro
{
    /// <summary>Las macros que usa la aplicación. Están juntas en el mismo bloque de memoria del teclado.</summary>
    public const int Count = 8;
    /// <summary>Lo que ocupa cada una en el teclado y lo que caben sus pasos.</summary>
    public const int Length = 256, MaxStepBytes = 250;
    public const int MaxRepeat = 1000, MaxDelay = 60_000;
    const int LongestShortDelay = 127;
    const byte FirstButton = 0xF0, LastButton = 0xF4, Pressed = 0x80;

    /// <summary>Cuántas veces se hace al pulsar la tecla.</summary>
    public int Repeat { get; }
    public IReadOnlyList<MacroStep> Steps { get; }

    public Macro(int repeat, IReadOnlyList<MacroStep> steps)
    {
        if (!IsValid(repeat, steps)) throw new ArgumentException("Macro incorrecta.");
        (Repeat, Steps) = (repeat, steps);
    }

    static int SizeOf(MacroStep step) => step.Delay is > 0 and <= LongestShortDelay ? 2 : 4;

    static bool IsValid(int repeat, IReadOnlyList<MacroStep> steps)
    {
        if (repeat is < 1 or > MaxRepeat || steps.Count == 0 || steps.Sum(SizeOf) > MaxStepBytes) return false;
        var down = new HashSet<byte>();
        foreach (var step in steps)
        {
            if (!(KeyActions.IsKey(step.Code) || step.Code is >= FirstButton and <= LastButton) || step.Delay is < 0 or > MaxDelay) return false;
            // Cada tecla se pulsa y después se suelta: así ninguna se queda pegada.
            if (!(step.Down ? down.Add(step.Code) : down.Remove(step.Code))) return false;
        }
        return down.Count == 0;
    }

    /// <summary>Los 256 bytes que guarda el teclado: las veces, los pasos y ceros.</summary>
    public byte[] ToBytes()
    {
        var data = new byte[Length];
        (data[0], data[1]) = ((byte)Repeat, (byte)(Repeat >> 8));
        var at = 2;
        foreach (var step in Steps)
        {
            data[at++] = step.Code;
            var pressed = step.Down ? Pressed : (byte)0;
            if (SizeOf(step) == 2) data[at++] = (byte)(pressed | step.Delay);
            else
            {
                data[at++] = pressed;
                data[at++] = (byte)step.Delay;
                data[at++] = (byte)(step.Delay >> 8);
            }
        }
        return data;
    }

    /// <summary>No hay nada: a ceros, o como queda la memoria que nunca se usó.</summary>
    public static bool IsEmpty(ReadOnlySpan<byte> data) => data.IndexOfAnyExcept((byte)0) < 0 || data.IndexOfAnyExcept((byte)0xFF) < 0;

    /// <summary>La macro que hay en esos bytes, o null si está vacía o la hizo otro programa con pasos que aquí no existen.</summary>
    public static Macro? Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length != Length || IsEmpty(data)) return null;
        var steps = new List<MacroStep>();
        for (var at = 2; at + 1 < Length && data[at] != 0;)
        {
            var (code, second) = (data[at], data[at + 1]);
            at += 2;
            var delay = second & ~Pressed;
            if (delay == 0)
            {
                if (at + 1 >= Length) return null;
                delay = data[at] | data[at + 1] << 8;
                at += 2;
            }
            steps.Add(new(code, (second & Pressed) != 0, delay));
        }
        var repeat = data[0] | data[1] << 8;
        return IsValid(repeat, steps) ? new(repeat, steps) : null;
    }
}
