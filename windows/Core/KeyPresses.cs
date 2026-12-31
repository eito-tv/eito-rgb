using System.Diagnostics;

namespace EitoRgb.Core;

/// <summary>Una tecla que se acaba de pulsar, por su sitio. Las edades van en segundos.</summary>
/// <param name="Age">Desde que se pulsó.</param>
/// <param name="Released">Desde que se soltó, o 0 si sigue pulsada.</param>
public readonly record struct KeyPress(int Column, int Row, double Age, double Released);

/// <summary>
/// Las teclas de los últimos segundos, para las luces que siguen lo que se teclea. Solo guarda el sitio de cada una, en memoria,
/// y lo olvida a los pocos segundos. No sabe qué se escribe, no va a ningún archivo y nadie más lo lee.
/// </summary>
public sealed class KeyPresses(Func<double>? clock = null)
{
    const int Most = 32;
    const double Memory = 4;
    /// <summary>Si Windows no avisa de que se soltó, no se queda pulsada para siempre.</summary>
    const double LongestHold = 20;

    /// <summary>Un toque muy corto también se tiene que ver.</summary>
    const double ShortestPress = .15;

    static readonly long Start = Stopwatch.GetTimestamp();
    static readonly Dictionary<int, (int Column, int Row)> Places = KeyMap.Keys.ToDictionary(k => k.Slot, k => ((int)(k.Center * Protocol.BandCount), k.Row));
    static readonly Dictionary<int, int> SlotOfUsage = KeyMap.Keys.Where(k => k.Slot != KeyActions.FnSlot).ToDictionary(k => (int)KeyActions.Factory(k.Slot)[2], k => k.Slot);
    /// <summary>De la posición que da Windows al número de tecla de USB, desde la A (4).</summary>
    static ReadOnlySpan<byte> Usual =>
    [
        0x1E, 0x30, 0x2E, 0x20, 0x12, 0x21, 0x22, 0x23, 0x17, 0x24, 0x25, 0x26, 0x32, 0x31, 0x18, 0x19, 0x10, 0x13, 0x1F, 0x14, 0x16, 0x2F, 0x11, 0x2D, 0x15, 0x2C,
        0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x1C, 0x01, 0x0E, 0x0F, 0x39, 0x0C, 0x0D, 0x1A, 0x1B, 0x2B, 0x2B, 0x27, 0x28, 0x29, 0x33, 0x34, 0x35, 0x3A,
        0x3B, 0x3C, 0x3D, 0x3E, 0x3F, 0x40, 0x41, 0x42, 0x43, 0x44, 0x57, 0x58,
    ];
    /// <summary>Inicio, Re Pág, Supr, Fin, Av Pág, derecha, izquierda, abajo y arriba.</summary>
    static ReadOnlySpan<byte> Extended => [0x47, 0x49, 0x53, 0x4F, 0x51, 0x4D, 0x4B, 0x50, 0x48];

    sealed class Entry(int slot, double down) { public readonly int Slot = slot; public readonly double Down = down; public double? Up; }

    readonly Lock _gate = new();
    readonly List<Entry> _entries = [];
    readonly Func<double> _now = clock ?? (() => Stopwatch.GetElapsedTime(Start).TotalSeconds);
    long _total;
    double _last = double.NegativeInfinity;

    /// <summary>Cuántas veces se pulsó algo. Solo un número.</summary>
    public long Total { get { lock (_gate) return _total; } }
    /// <summary>Segundos desde la última tecla.</summary>
    public double Quiet { get { lock (_gate) return _now() - _last; } }

    /// <summary>La tecla del dibujo que corresponde a la posición que da Windows, o null si no es del teclado.</summary>
    public static int? SlotOf(int scanCode, bool extended)
    {
        var usage = (scanCode, extended) switch
        {
            (0x1D, false) => 0xE0, (0x2A, false) => 0xE1, (0x38, false) => 0xE2, (0x5B, true) => 0xE3,
            (0x1D, true) => 0xE4, (0x36, false) => 0xE5, (0x38, true) => 0xE6, (0x5C, true) => 0xE7,
            ( > 0 and < 256, true) => Extended.IndexOf((byte)scanCode) is >= 0 and var at ? 0x4A + at : 0,
            ( > 0 and < 256, false) => Usual.IndexOf((byte)scanCode) is >= 0 and var at ? 4 + at : 0,
            _ => 0,
        };
        return SlotOfUsage.TryGetValue(usage, out var slot) ? slot : null;
    }

    public void Down(int slot)
    {
        if (!Places.ContainsKey(slot)) return;
        lock (_gate)
        {
            // Mantenerla pulsada repite el aviso, pero es una sola pulsación.
            if (_entries.Exists(e => e.Slot == slot && e.Up is null)) return;
            if (_entries.Count == Most) _entries.RemoveAt(0);
            _entries.Add(new(slot, _last = _now()));
            _total++;
        }
    }

    public void Up(int slot)
    {
        lock (_gate) foreach (var entry in _entries) if (entry.Slot == slot) entry.Up ??= _now();
    }

    public void Tap(int slot)
    {
        Down(slot);
        Up(slot);
    }

    public void Clear() { lock (_gate) _entries.Clear(); }

    public KeyPress[] Recent()
    {
        lock (_gate)
        {
            var now = _now();
            foreach (var entry in _entries) if (now - entry.Down > LongestHold) entry.Up ??= now;
            _entries.RemoveAll(e => now - e.Up > Memory);
            return [.. _entries.Select(e => new KeyPress(Places[e.Slot].Column, Places[e.Slot].Row, now - e.Down, e.Up is { } up ? Math.Max(0, Math.Min(now - up, now - e.Down - ShortestPress)) : 0))];
        }
    }
}
