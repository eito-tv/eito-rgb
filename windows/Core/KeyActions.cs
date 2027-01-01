namespace EitoRgb.Core;

/// <summary>Lo que hace una tecla.</summary>
/// <param name="Action">Con dos funciones, lo que hace al mantenerla.</param>
/// <param name="Tap">Solo con dos funciones: lo que hace al tocarla.</param>
/// <param name="HoldTime">Solo con dos funciones: a partir de cuántos milisegundos cuenta como mantenida.</param>
public sealed record KeyDuty(byte[] Action, KeyRole Role = KeyRole.Normal, byte[]? Tap = null, int HoldTime = 0)
{
    public const int HoldStep = 10, MinHold = 100, MaxHold = 1000;

    static bool IsNothing(byte[] action) => action.All(b => b == 0);

    /// <summary>Algo que la aplicación ofrece para esa tecla.</summary>
    public bool IsOffered(int slot)
    {
        bool Known(byte[] action) => KeyActions.IsOffered(action) || action.AsSpan().SequenceEqual(KeyActions.Factory(slot));
        return Known(Action) && Role switch
        {
            // Un roce no debe apagar el PC: con la tecla sola hay que mantenerla.
            KeyRole.Normal => Tap is null && HoldTime == 0 && !KeyActions.IsPower(Action),
            // Dejar pulsada o repitiendo una tecla de volumen no sirve de nada.
            KeyRole.Latch or KeyRole.Repeat => Tap is null && HoldTime == 0 && Action[0] == 0 && !IsNothing(Action),
            KeyRole.TapHold => Tap is not null && Known(Tap) && !KeyActions.IsPower(Tap) && !KeyActions.IsMacro(Tap) && !KeyActions.IsMacro(Action) && !(IsNothing(Action) && IsNothing(Tap)) && HoldTime is >= MinHold and <= MaxHold && HoldTime % HoldStep == 0,
            _ => false,
        };
    }
}

/// <summary>
/// Qué hace cada tecla: cuatro bytes por posición y capa, como los guarda el teclado, y su función. La capa 0 es lo que hace
/// al pulsarla; con dos funciones, la 0 es al mantenerla y la 1 al tocarla. No incluye SnapKey, que está en los ajustes,
/// ni lo que hace con Fn. Ver Protocolo.md.
/// </summary>
public sealed class KeyActions
{
    public const int SlotCount = 128, ActionLength = 4, LayerLength = SlotCount * ActionLength, LayerCount = 2;
    /// <summary>La tecla Fn. No se cambia: sin ella no se podría llegar a las funciones del propio teclado.</summary>
    public const int FnSlot = 59;
    const byte Keyboard = 0, Mouse = 1, Power = 2, Media = 3, ProfileChange = 8, MacroClass = 9;

    /// <summary>Volumen, silencio, música, navegador, calculadora, reproductor y brillo de pantalla.</summary>
    static readonly int[] MediaKeys = [0xE2, 0xE9, 0xEA, 0xCD, 0xB5, 0xB6, 0xB7, 0x223, 0x192, 0x183, 0x6F, 0x70];

    /// <summary>Lo que trae cada tecla de fábrica, por posición, con los números de tecla de USB. Leído en el teclado de Eito.</summary>
    static readonly byte[] FactoryKeys =
    [
        0x29, 0x35, 0x2B, 0x39, 0xE1, 0xE0, 0x3A, 0x1E, 0x14, 0x04, 0, 0xE3, 0x3B, 0x1F, 0x1A, 0x16, 0x1D, 0xE2,
        0x3C, 0x20, 0x08, 0x07, 0x1B, 0, 0x3D, 0x21, 0x15, 0x09, 0x06, 0, 0x3E, 0x22, 0x17, 0x0A, 0x19, 0,
        0x3F, 0x23, 0x1C, 0x0B, 0x05, 0x2C, 0x40, 0x24, 0x18, 0x0D, 0x11, 0, 0x41, 0x25, 0x0C, 0x0E, 0x10, 0,
        0x42, 0x26, 0x12, 0x0F, 0x36, 0, 0x43, 0x27, 0x13, 0x33, 0x37, 0xE4, 0x44, 0x2D, 0x2F, 0x34, 0x38, 0,
        0x45, 0x2E, 0x30, 0, 0xE5, 0x50, 0, 0x2A, 0x31, 0x28, 0x52, 0x51, 0x4C, 0x4A, 0x4B, 0x4E, 0, 0x4F,
    ];

    readonly byte[][] _layers;
    readonly byte[] _roles, _times;

    /// <param name="roles">La función de cada posición, sin Rapid Trigger ni SnapKey.</param>
    /// <param name="times">En centésimas de segundo, como el teclado.</param>
    public KeyActions(IReadOnlyList<byte[]> layers, byte[] roles, byte[] times)
    {
        if (layers.Count != LayerCount || layers.Any(l => l.Length != LayerLength) || roles.Length != SlotCount || roles.Any(r => r >= (byte)KeyRole.Snap) || times.Length != SlotCount)
            throw new ArgumentException("Tamaño incorrecto.");
        (_layers, _roles, _times) = ([.. layers], roles, times);
    }

    public KeyActions(IReadOnlyList<byte[]> layers, KeyTable table) : this(layers,
        [.. Enumerable.Range(0, SlotCount).Select(slot => table.RoleAt(slot) is KeyRole.Snap ? (byte)0 : (byte)table.RoleAt(slot))], table[KeyColumn.HoldTime].ToArray()) { }

    public static byte[] Factory(int slot) => slot == FnSlot ? [10, 1, 0, 0] : [Keyboard, 0, FactoryKeys[slot], 0];

    public ReadOnlySpan<byte> Layer(int layer) => _layers[layer];
    public ReadOnlySpan<byte> Roles => _roles;
    public ReadOnlySpan<byte> Times => _times;

    public ReadOnlySpan<byte> At(int slot, int layer = 0) => _layers[layer].AsSpan(slot * ActionLength, ActionLength);
    public KeyRole RoleAt(int slot) => (KeyRole)_roles[slot];
    public int HoldTimeAt(int slot) => _times[slot] * KeyDuty.HoldStep;

    static bool IsModifier(byte usage) => usage is >= 0xE0 and <= 0xE7;
    public static bool IsKey(byte usage) => usage is >= 0x04 and <= 0x65 or >= 0x68 and <= 0x73 || IsModifier(usage);

    /// <summary>Apagar o suspender el PC, lo mismo que sus botones.</summary>
    public static bool IsPower(ReadOnlySpan<byte> action) => action is [Power, 0x81 or 0x82, 0, 0];
    /// <summary>Una macro. El segundo número: 0, las veces que tenga puestas; 1, hasta volver a pulsar; 2, mientras se mantiene.</summary>
    public static bool IsMacro(ReadOnlySpan<byte> action) => action is [MacroClass, <= 2, < Macro.Count, 0];

    /// <summary>Un clic, atrás o adelante, o la rueda hacia arriba (1) o hacia abajo (255).</summary>
    public static bool IsMouse(ReadOnlySpan<byte> action) => action is [Mouse, 0, >= 0xF0 and <= 0xF4, 0] or [Mouse, 0, 0xF5, 1 or 255];

    /// <summary>Lo que la aplicación ofrece: nada, una tecla, una combinación, el mouse, un control de sonido y del PC, una macro, apagar, suspender o pasar de perfil.</summary>
    public static bool IsOffered(ReadOnlySpan<byte> action) => action switch
    {
        [0, 0, 0, 0] => true,
        [Keyboard, 0, var key, 0] => IsKey(key),
        [Keyboard, var modifier, var key, 0] => IsModifier(modifier) && IsKey(key) && key != modifier,
        [Keyboard, var first, var second, var key] => IsModifier(first) && IsModifier(second) && first != second && IsKey(key) && !IsModifier(key),
        [Media, 0, var low, var high] => MediaKeys.Contains(low | high << 8),
        [ProfileChange, 0, 3, 0] => true,
        _ => IsPower(action) || IsMacro(action) || IsMouse(action),
    };

    /// <summary>Las clases de acción que GearHub guarda en este teclado. Hace falta para devolver una que ya estuviera puesta.</summary>
    public static bool IsKnown(ReadOnlySpan<byte> action) => action.Length == ActionLength && (IsOffered(action) || action[0] is Mouse or Media or ProfileChange or MacroClass or 10 or 13 or 14);

    internal const string Unknown = "Esa tecla tiene algo que puso otro programa y después no se podría recuperar. Quítalo allí para poder cambiarla aquí.";

    KeyActions Copy() => new([.. _layers.Select(l => l.ToArray())], _roles.ToArray(), _times.ToArray());

    /// <summary>Lo mismo con otras funciones en algunas teclas.</summary>
    public KeyActions With(IEnumerable<KeyValuePair<int, KeyDuty>> duties)
    {
        var next = Copy();
        foreach (var (slot, duty) in duties)
        {
            if (!Protocol.KeySlots.Contains(slot) || !duty.IsOffered(slot)) throw new ArgumentException("Tecla o acción desconocida.");
            if (slot == FnSlot && !(duty.Role == KeyRole.Normal && duty.Action.AsSpan().SequenceEqual(At(slot))))
                throw new KeyboardException(Fault.Blocked, "La tecla Fn no se cambia: sin ella perderías las funciones del teclado.");
            if (RoleAt(slot) is not (KeyRole.Normal or KeyRole.TapHold or KeyRole.Latch or KeyRole.Repeat))
                throw new KeyboardException(Fault.Blocked, "Esa tecla tiene una función especial puesta con GearHub. Quítala allí para poder cambiarla aquí.");
            if (!IsKnown(At(slot)) || !IsKnown(At(slot, 1))) throw new KeyboardException(Fault.Blocked, Unknown);
            duty.Action.CopyTo(next._layers[0], slot * ActionLength);
            if (duty.Tap is not null) duty.Tap.CopyTo(next._layers[1], slot * ActionLength);
            else if (RoleAt(slot) == KeyRole.TapHold) next._layers[1].AsSpan(slot * ActionLength, ActionLength).Clear();
            next._roles[slot] = (byte)duty.Role;
            if (duty.Role == KeyRole.TapHold) next._times[slot] = (byte)(duty.HoldTime / KeyDuty.HoldStep);
        }
        return next;
    }

    /// <summary>Lo que hacían las 80 teclas en otra copia.</summary>
    /// <param name="onlyActions">Sin mirar la función ni la segunda capa.</param>
    public KeyActions WithActionsOf(KeyActions other, bool onlyActions = false)
    {
        var next = Copy();
        foreach (var slot in Protocol.KeySlots)
        {
            other.At(slot).CopyTo(next._layers[0].AsSpan(slot * ActionLength));
            if (onlyActions) continue;
            other.At(slot, 1).CopyTo(next._layers[1].AsSpan(slot * ActionLength));
            (next._roles[slot], next._times[slot]) = (other._roles[slot], other._times[slot]);
        }
        return next;
    }

    /// <summary>Las posiciones y capas en las que cambia la acción.</summary>
    public IReadOnlyList<(int Slot, int Layer)> Changes(KeyActions from) =>
        [.. from layer in Enumerable.Range(0, LayerCount) from slot in Protocol.KeySlots.Order() where !At(slot, layer).SequenceEqual(@from.At(slot, layer)) select (slot, layer)];

    public bool SameAs(KeyActions other) =>
        _layers.Zip(other._layers).All(l => l.First.AsSpan().SequenceEqual(l.Second)) && _roles.AsSpan().SequenceEqual(other._roles) && _times.AsSpan().SequenceEqual(other._times);
}
