namespace EitoRgb.Core;

/// <summary>Los ajustes que el teclado guarda para cada tecla, por columnas. Los números son los del comando 0xE5.</summary>
public enum KeyColumn : byte
{
    Press = 0, Release = 1, RapidPress = 2, RapidRelease = 3,
    BottomDeadZone = 6,
    /// <summary>El bit alto es Rapid Trigger. Los demás, la función de la tecla: <see cref="KeyRole"/>.</summary>
    Mode = 7,
    TopDeadZone = 251,
    /// <summary>Con dos funciones, a partir de cuándo cuenta como mantenida, en centésimas de segundo.</summary>
    HoldTime = 5,
    /// <summary>La otra tecla de SnapKey. El teclado solo acepta esta columna tecla por tecla.</summary>
    SnapPartner = 9,
    // Solo se leen, para copiarlas en el respaldo.
    DynamicPoint = 4, Switch = 252,
}

/// <summary>Las funciones de tecla del teclado, con sus números. Travel, varias acciones según el recorrido, solo se respeta.</summary>
public enum KeyRole : byte
{
    Normal = 0, Travel = 2,
    /// <summary>Hace una cosa al tocarla y otra al mantenerla.</summary>
    TapHold = 3,
    /// <summary>Un toque la deja pulsada, y otro la suelta.</summary>
    Latch = 4,
    /// <summary>Un toque la deja repitiendo, y otro la para.</summary>
    Repeat = 5,
    /// <summary>SnapKey: al pulsarla suelta a su pareja.</summary>
    Snap = 7,
}

/// <summary>Los ajustes de una tecla. Las distancias van en pasos de 0,005 mm.</summary>
/// <param name="Press">Lo que hay que bajar la tecla para que cuente.</param>
/// <param name="Release">A qué altura deja de contar al soltarla.</param>
/// <param name="Rapid">Rapid Trigger: cuenta y deja de contar según hacia dónde se mueve la tecla.</param>
/// <param name="Partner">La posición de su pareja de SnapKey, o null.</param>
public readonly record struct KeySetting(int Press, int Release, bool Rapid, int RapidPress, int RapidRelease, int TopDeadZone, int BottomDeadZone, int? Partner = null)
{
    public const int StepsPerMillimeter = 200;
    /// <summary>De 0,1 a 3,3 mm, los límites de GearHub.</summary>
    public const int MinTravel = 20, MaxTravel = 660;
    /// <summary>De 0,01 a 2 mm.</summary>
    public const int MinRapid = 2, MaxRapid = 400;
    /// <summary>Hasta 1 mm.</summary>
    public const int MaxDeadZone = 200;

    /// <summary>El motivo por el que estos ajustes no sirven, o null.</summary>
    public string? Problem
    {
        get
        {
            static bool Within(int value, int min, int max) => value >= min && value <= max;
            if (!Within(Press, MinTravel, MaxTravel) || !Within(Release, MinTravel, MaxTravel)) return "La activación va de 0,1 a 3,3 mm.";
            if (Rapid && (!Within(RapidPress, MinRapid, MaxRapid) || !Within(RapidRelease, MinRapid, MaxRapid))) return "Rapid Trigger va de 0,01 a 2 mm.";
            if (!Within(RapidPress, 0, MaxRapid) || !Within(RapidRelease, 0, MaxRapid)) return "Rapid Trigger va de 0,01 a 2 mm.";
            if (!Within(TopDeadZone, 0, MaxDeadZone) || !Within(BottomDeadZone, 0, MaxDeadZone)) return "Las zonas muertas van de 0 a 1 mm.";
            return Press <= TopDeadZone || Math.Max(Press, Release) + BottomDeadZone > MaxTravel ? "La activación tiene que quedar entre las dos zonas muertas." : null;
        }
    }
}

/// <summary>Todas las columnas tal como están en el teclado, también las posiciones que no son teclas.</summary>
public sealed class KeyTable
{
    /// <summary>Sitios por columna. Los mismos números que las posiciones de color.</summary>
    public const int SlotCount = 128;
    static readonly KeyColumn[] Writable = [KeyColumn.Press, KeyColumn.Release, KeyColumn.RapidPress, KeyColumn.RapidRelease, KeyColumn.BottomDeadZone, KeyColumn.TopDeadZone,
        KeyColumn.HoldTime, KeyColumn.SnapPartner, KeyColumn.Mode]; // La función, al final: cuando llega, su pareja y su tiempo ya están.
    /// <summary>Ninguna distancia pasa de 4 mm, ni siquiera en las posiciones que no son teclas.</summary>
    const int MaxStored = 800;
    const byte RapidBit = 0x80;
    public const byte NoPartner = 255;

    readonly IReadOnlyDictionary<KeyColumn, byte[]> _columns;

    public KeyTable(IReadOnlyDictionary<KeyColumn, byte[]> columns)
    {
        if (!Enum.GetValues<KeyColumn>().All(c => columns.TryGetValue(c, out var data) && data.Length == SlotCount * WidthOf(c)) || !Writable.All(c => IsSafe(c, columns[c])))
            throw new KeyboardException(Fault.Busy, "El teclado respondió unos ajustes que no corresponden. Cierra GearHub y vuelve a comprobar.");
        _columns = columns;
    }

    public static int WidthOf(KeyColumn column) => column is KeyColumn.HoldTime or KeyColumn.Mode or KeyColumn.SnapPartner or KeyColumn.TopDeadZone or KeyColumn.Switch ? 1 : 2;
    public static bool IsWritable(KeyColumn column) => Writable.Contains(column);

    /// <summary>Una posición que existe, o ninguna.</summary>
    public static bool IsPartner(byte value) => value is < SlotCount or NoPartner;

    /// <summary>Valores que el teclado puede guardar sin riesgo: distancias posibles, funciones conocidas y parejas que existen.</summary>
    public static bool IsSafe(KeyColumn column, ReadOnlySpan<byte> data)
    {
        for (var slot = 0; slot < SlotCount; slot++)
            if (column switch
                {
                    KeyColumn.Mode => (data[slot] & ~RapidBit) > 7,
                    KeyColumn.SnapPartner => !IsPartner(data[slot]),
                    _ => WidthOf(column) == 2 && (data[slot * 2] | data[slot * 2 + 1] << 8) > MaxStored,
                }) return false;
        return true;
    }

    public ReadOnlySpan<byte> this[KeyColumn column] => _columns[column];

    int Value(KeyColumn column, int slot) => WidthOf(column) == 1 ? _columns[column][slot] : _columns[column][slot * 2] | _columns[column][slot * 2 + 1] << 8;

    public KeySetting At(int slot) => new(Value(KeyColumn.Press, slot), Value(KeyColumn.Release, slot), (Value(KeyColumn.Mode, slot) & RapidBit) != 0,
        Value(KeyColumn.RapidPress, slot), Value(KeyColumn.RapidRelease, slot), Value(KeyColumn.TopDeadZone, slot), Value(KeyColumn.BottomDeadZone, slot),
        RoleAt(slot) == KeyRole.Snap && Value(KeyColumn.SnapPartner, slot) is not NoPartner and var partner ? partner : null);

    public KeyRole RoleAt(int slot) => (KeyRole)(Value(KeyColumn.Mode, slot) & ~RapidBit);

    /// <summary>Hace algo más que su recorrido y SnapKey. Eso se cambia con <see cref="WithRolesOf"/>.</summary>
    bool IsBusy(int slot) => RoleAt(slot) is not (KeyRole.Normal or KeyRole.Snap);

    /// <summary>La misma tabla con otros ajustes en algunas teclas. La función de cada una solo cambia para poner o quitar SnapKey.</summary>
    public KeyTable With(IReadOnlyDictionary<int, KeySetting> settings)
    {
        if (!settings.Keys.All(Protocol.KeySlots.Contains)) throw new ArgumentException("Tecla desconocida.");
        if (settings.Values.Select(s => s.Problem).FirstOrDefault(p => p is not null) is { } problem) throw new KeyboardException(Fault.Blocked, problem);
        var next = Edit(settings.Keys, (slot, set) =>
        {
            var (now, setting) = (At(slot), settings[slot]);
            SetDistances(set, setting);
            var role = RoleAt(slot);
            if (setting.Partner != now.Partner)
            {
                if (IsBusy(slot)) throw new KeyboardException(Fault.Blocked, "Esa tecla ya tiene otra función. Quítasela en Teclas antes de ponerle SnapKey.");
                role = setting.Partner is null ? KeyRole.Normal : KeyRole.Snap;
                set(KeyColumn.SnapPartner, setting.Partner ?? NoPartner);
            }
            set(KeyColumn.Mode, (byte)role | (setting.Rapid ? RapidBit : 0));
        });
        // Las dos teclas se nombran entre sí. Con una sola, la otra se quedaría suelta sin motivo.
        foreach (var slot in settings.Keys.Where(slot => settings[slot].Partner != At(slot).Partner))
            if (settings[slot].Partner is { } partner && (partner == slot || partner == KeyActions.FnSlot || !Protocol.KeySlots.Contains(partner) || next.At(partner).Partner != slot)
                || At(slot).Partner is { } old && settings[slot].Partner != old && next.At(old).Partner == slot)
                throw new KeyboardException(Fault.Blocked, "SnapKey necesita dos teclas distintas, unidas entre sí.");
        return next;
    }

    static void SetDistances(Action<KeyColumn, int> set, KeySetting setting)
    {
        set(KeyColumn.Press, setting.Press);
        set(KeyColumn.Release, setting.Release);
        set(KeyColumn.RapidPress, setting.RapidPress);
        set(KeyColumn.RapidRelease, setting.RapidRelease);
        set(KeyColumn.BottomDeadZone, setting.BottomDeadZone);
        set(KeyColumn.TopDeadZone, setting.TopDeadZone);
    }

    KeyTable Edit(IEnumerable<int> slots, Action<int, Action<KeyColumn, int>> change)
    {
        var next = _columns.ToDictionary(c => c.Key, c => c.Value.ToArray());
        foreach (var slot in slots)
            change(slot, (column, value) =>
            {
                if (WidthOf(column) == 1) next[column][slot] = (byte)value;
                else (next[column][slot * 2], next[column][slot * 2 + 1]) = ((byte)value, (byte)(value >> 8));
            });
        return new(next);
    }

    /// <summary>
    /// Los ajustes de otra tabla en las 80 teclas, también SnapKey, sin tocar lo que no son teclas. Las que ahora tienen otra función
    /// la conservan, y sus parejas de antes se quedan sin SnapKey. Los límites no se miran: son valores que el teclado ya tenía.
    /// </summary>
    public KeyTable WithSettingsOf(KeyTable other) => Edit(Protocol.KeySlots, (slot, set) =>
    {
        var setting = other.At(slot);
        SetDistances(set, setting);
        var role = RoleAt(slot);
        if (!IsBusy(slot))
        {
            var alone = setting.Partner is { } partner && IsBusy(partner);
            role = other.RoleAt(slot) == KeyRole.Snap && !alone ? KeyRole.Snap : KeyRole.Normal;
            set(KeyColumn.SnapPartner, alone ? NoPartner : other.Value(KeyColumn.SnapPartner, slot));
        }
        set(KeyColumn.Mode, (byte)role | (setting.Rapid ? RapidBit : 0));
    });

    /// <summary>La función de cada tecla según lo que hace. Las que usan SnapKey no pueden tener otra.</summary>
    public KeyTable WithRolesOf(KeyActions actions) => Edit(Protocol.KeySlots, (slot, set) =>
    {
        var role = actions.RoleAt(slot);
        if (RoleAt(slot) == KeyRole.Snap)
        {
            if (role != KeyRole.Normal) throw new KeyboardException(Fault.Blocked, "Esa tecla usa SnapKey. Quítaselo en Pulsación antes de darle otra función.");
            return;
        }
        set(KeyColumn.Mode, (byte)role | Value(KeyColumn.Mode, slot) & RapidBit);
        set(KeyColumn.HoldTime, actions.HoldTimeAt(slot) / KeyDuty.HoldStep);
    });

    /// <summary>Las columnas en las que cambió algo, en el orden en que se envían.</summary>
    public IReadOnlyList<KeyColumn> ChangedColumns(KeyTable from) => [.. Writable.Where(column => !this[column].SequenceEqual(from[column]))];

    public bool SameAs(KeyTable other) => _columns.All(c => c.Value.AsSpan().SequenceEqual(other[c.Key]));
}
