namespace EitoRgb.Core;

/// <summary>Lo que hace cada tecla mientras se mantiene Fn. Es lo mismo en los cuatro perfiles.</summary>
/// <param name="Layer">El teclado tiene dos juegos de funciones y usa uno: 0 o 1.</param>
public sealed record FnKeys(int Layer, byte[] Data)
{
    /// <summary>Lo que traía el teclado de Eito, leído el 29 de diciembre de 2026. Las demás teclas no tienen nada.</summary>
    static readonly Dictionary<int, byte[]> FactoryKeys = new()
    {
        [0] = [10, 2, 0, 0], [2] = [10, 4, 0, 0], [6] = [3, 0, 0x70, 0], [11] = [10, 3, 0, 0], [12] = [3, 0, 0x6F, 0], [18] = [3, 0, 0x92, 1],
        [24] = [3, 0, 0x23, 2], [30] = [3, 0, 0x83, 1], [36] = [3, 0, 0xB6, 0], [42] = [3, 0, 0xB5, 0], [48] = [3, 0, 0xCD, 0], [54] = [3, 0, 0xB7, 0],
        [56] = [0, 0, 0x4D, 0], [60] = [3, 0, 0xE2, 0], [62] = [0, 0, 0x49, 0], [66] = [3, 0, 0xEA, 0], [72] = [3, 0, 0xE9, 0], [77] = [13, 3, 1, 0],
        [79] = [10, 12, 0, 0], [80] = [13, 1, 0, 0], [82] = [13, 2, 1, 0], [83] = [13, 2, 2, 0], [84] = [13, 5, 1, 0], [85] = [0, 0, 0x47, 0],
        [86] = [0, 0, 0x46, 0], [87] = [0, 0, 0x48, 0], [89] = [13, 3, 2, 0],
    };

    public byte[] Data { get; } = Data.Length == KeyActions.LayerLength && Layer is 0 or 1 ? Data : throw new ArgumentException("Tamaño incorrecto.");

    public static byte[] Factory(int slot) => FactoryKeys.GetValueOrDefault(slot) ?? [0, 0, 0, 0];

    public ReadOnlySpan<byte> At(int slot) => Data.AsSpan(slot * KeyActions.ActionLength, KeyActions.ActionLength);

    /// <summary>Lo mismo con otras funciones en algunas teclas.</summary>
    public FnKeys With(IEnumerable<KeyValuePair<int, byte[]>> actions)
    {
        var data = Data.ToArray();
        foreach (var (slot, action) in actions)
        {
            if (!Protocol.KeySlots.Contains(slot) || !KeyActions.IsOffered(action) && !action.AsSpan().SequenceEqual(Factory(slot))) throw new ArgumentException("Tecla o acción desconocida.");
            if (slot == KeyActions.FnSlot) throw new KeyboardException(Fault.Blocked, "La tecla Fn no se cambia: sin ella perderías las funciones del teclado.");
            if (!KeyActions.IsKnown(At(slot))) throw new KeyboardException(Fault.Blocked, KeyActions.Unknown);
            action.CopyTo(data, slot * KeyActions.ActionLength);
        }
        return new(Layer, data);
    }

    /// <summary>Lo que hacían las 80 teclas en otra copia.</summary>
    public FnKeys WithKeysOf(FnKeys other)
    {
        var data = Data.ToArray();
        foreach (var slot in Protocol.KeySlots) other.At(slot).CopyTo(data.AsSpan(slot * KeyActions.ActionLength));
        return new(Layer, data);
    }

    public IReadOnlyList<int> Changes(FnKeys from) => [.. Protocol.KeySlots.Order().Where(slot => !At(slot).SequenceEqual(from.At(slot)))];

    public bool SameAs(FnKeys other) => Layer == other.Layer && Data.AsSpan().SequenceEqual(other.Data);
}
