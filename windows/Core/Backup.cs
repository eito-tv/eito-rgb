using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EitoRgb.Core;

/// <summary>Una imagen que EITO RGB cambió en el teclado: la que había y la que puso.</summary>
/// <param name="Slot">De 1 a 4, los patrones 2 a 5.</param>
public sealed record ChangedPicture(int Slot, byte[] Before, byte[] After)
{
    /// <summary>
    /// Cada bloque es el de nuestra imagen o el que había antes. Así se reconoce
    /// una escritura interrumpida sin confundirla con datos de otro programa.
    /// </summary>
    public bool IsOurs(ReadOnlySpan<byte> picture)
    {
        for (var start = 0; start < picture.Length; start += Protocol.BlockLength)
        {
            var range = start..Math.Min(start + Protocol.BlockLength, picture.Length);
            if (!picture[range].SequenceEqual(After.AsSpan(range)) && !picture[range].SequenceEqual(Before.AsSpan(range))) return false;
        }
        return true;
    }
}

/// <summary>
/// La iluminación que había antes de que EITO RGB cambiara algo y lo último que puso.
/// Se crea antes de la primera escritura y dura hasta que se comprueba la restauración.
/// </summary>
public sealed record Backup
{
    public required int Profile { get; init; }
    /// <summary>El modo al que se vuelve.</summary>
    public required byte[] Mode { get; init; }
    /// <summary>El último modo que puso EITO RGB. Sirve para saber si después se eligió otro con el teclado.</summary>
    public required byte[] Last { get; init; }
    public IReadOnlyList<ChangedPicture> Pictures { get; init; } = [];
    public string? Created { get; init; }
    /// <summary>Copia del patrón 1, que EITO RGB no escribe nunca.</summary>
    public byte[]? UserPicture { get; init; }

    public static Backup Create(Identity before, byte[] last) => new()
    {
        Profile = before.Profile, Mode = before.Mode, Last = last, Created = Now(),
    };

    internal static string Now() => DateTime.Now.ToString("s", CultureInfo.InvariantCulture);

    public ChangedPicture? Picture(int slot) => Pictures.FirstOrDefault(p => p.Slot == slot);

    public Backup With(ChangedPicture picture) => this with { Pictures = [.. Pictures.Where(p => p.Slot != picture.Slot), picture] };

    /// <summary>
    /// Lo que se muestra mientras se escribe en ese patrón: la luz de antes o, si es ese mismo patrón, el 1.
    /// </summary>
    public byte[] ModeWhileWriting(int slot) => Protocol.ShownSlot(Mode) == slot ? Protocol.PictureMode(Protocol.UserSlot) : Mode;

    /// <summary>Se eligió con el teclado o con GearHub algo distinto de lo que había y de lo que puso EITO RGB.</summary>
    public bool ChosenOutside(byte[] mode) =>
        !Protocol.SameEffect(mode, Mode) && !Protocol.SameEffect(mode, Last)
        && Pictures.All(p => Protocol.ShownSlot(mode) != p.Slot && !Protocol.SameEffect(mode, ModeWhileWriting(p.Slot)));

    /// <summary>Esta copia conserva toda la información original de la otra.</summary>
    public bool Keeps(Backup other) => Mode.AsSpan().SequenceEqual(other.Mode)
        && other.Pictures.All(p => Picture(p.Slot) is { } mine && mine.Before.AsSpan().SequenceEqual(p.Before));

    public string ToJson() => JsonSerializer.Serialize(new Stored
    {
        Format = Stored.Current, Profile = Profile, Mode = ToInts(Mode), Last = ToInts(Last),
        Pictures = [.. Pictures.Select(p => new StoredPicture(p.Slot + 1, ToInts(p.Before)!, ToInts(p.After)!))],
        Created = Created, UserPicture = ToInts(UserPicture),
    });

    /// <summary>Lee también el formato anterior, que es el del editor web: solo el patrón 5, antes vacío.</summary>
    public static Backup Parse(string text)
    {
        try
        {
            if (text.Length <= 40_000 && JsonSerializer.Deserialize<Stored>(text) is { Profile: >= 1 and <= 4 } file
                && IsMode(file.Mode) && (file.UserPicture is null || IsPicture(file.UserPicture)))
            {
                var pictures = file.Format switch
                {
                    Stored.Current => file.Pictures,
                    Stored.Web when IsPicture(file.Before) && file.Before!.All(v => v == 0) => [new(Protocol.EitoSlot + 1, file.Before!, file.Target!)],
                    _ => null,
                };
                var last = file.Format == Stored.Web ? ToInts(Protocol.PictureMode(Protocol.EitoSlot)) : file.Last;
                if (pictures is not null && IsMode(last)
                    && pictures.All(p => p is { Slot: >= 2 and <= Protocol.PictureCount } && IsPicture(p.Before) && IsPicture(p.After) && p.After.Any(v => v != 0))
                    && pictures.DistinctBy(p => p.Slot).Count() == pictures.Length)
                    return new Backup
                    {
                        Profile = file.Profile, Mode = ToBytes(file.Mode!), Last = ToBytes(last!), Created = file.Created,
                        Pictures = [.. pictures.Select(p => new ChangedPicture(p.Slot - 1, ToBytes(p.Before), ToBytes(p.After)))],
                        UserPicture = file.UserPicture is null ? null : ToBytes(file.UserPicture),
                    };
            }
        }
        catch (JsonException) { }
        throw new KeyboardException(Fault.Backup, "El respaldo de iluminación no es válido. No se escribirá nada en el teclado.");
    }

    internal static bool IsMode(int[]? data) => IsBytes(data, Protocol.ModeLength) && Protocol.IsRestorable(ToBytes(data!));
    static bool IsPicture(int[]? data) => IsBytes(data, Protocol.PictureLength);
    static bool IsBytes(int[]? data, int length) => data is not null && data.Length == length && data.All(v => v is >= 0 and <= 255);
    internal static byte[] ToBytes(int[] data) => [.. data.Select(v => checked((byte)v))];
    [return: System.Diagnostics.CodeAnalysis.NotNullIfNotNull(nameof(data))]
    internal static int[]? ToInts(byte[]? data) => data is null ? null : [.. data.Select(v => (int)v)];

    sealed record StoredPicture(
        [property: JsonPropertyName("patron")] int Slot, [property: JsonPropertyName("antes")] int[] Before, [property: JsonPropertyName("puesta")] int[] After);

    sealed record Stored
    {
        public const string Web = "eito-r82-2844-0507/1", Current = "eito-r82-2844-0507/2";
        const JsonIgnoreCondition Optional = JsonIgnoreCondition.WhenWritingNull;
        [JsonPropertyName("format")] public string? Format { get; init; }
        [JsonPropertyName("profile")] public int Profile { get; init; }
        [JsonPropertyName("mode")] public int[]? Mode { get; init; }
        [JsonPropertyName("puesto"), JsonIgnore(Condition = Optional)] public int[]? Last { get; init; }
        [JsonPropertyName("imagenes"), JsonIgnore(Condition = Optional)] public StoredPicture[]? Pictures { get; init; }
        [JsonPropertyName("pic"), JsonIgnore(Condition = Optional)] public int[]? Before { get; init; }
        [JsonPropertyName("target"), JsonIgnore(Condition = Optional)] public int[]? Target { get; init; }
        [JsonPropertyName("creado"), JsonIgnore(Condition = Optional)] public string? Created { get; init; }
        [JsonPropertyName("patron1"), JsonIgnore(Condition = Optional)] public int[]? UserPicture { get; init; }
    }
}

/// <summary>
/// El modo que había antes de empezar la luz en vivo. Existe solo mientras el teclado la espera:
/// si la aplicación se cierra de golpe, permite devolver esa luz al abrirla otra vez.
/// </summary>
public sealed record LiveRecord(int Profile, byte[] Mode)
{
    const string CurrentFormat = "eito-r82-2844-0507/vivo-1";

    public string ToJson() => JsonSerializer.Serialize(new Stored(CurrentFormat, Profile, Backup.ToInts(Mode), Backup.Now()));

    /// <summary>Null si el texto no es un registro válido.</summary>
    public static LiveRecord? Parse(string text)
    {
        try
        {
            return text.Length <= 1000 && JsonSerializer.Deserialize<Stored>(text) is { Format: CurrentFormat, Profile: >= 1 and <= 4 } file
                && Backup.IsMode(file.Mode) ? new(file.Profile, Backup.ToBytes(file.Mode)) : null;
        }
        catch (JsonException) { return null; }
    }

    sealed record Stored(
        [property: JsonPropertyName("format")] string Format, [property: JsonPropertyName("profile")] int Profile,
        [property: JsonPropertyName("mode")] int[] Mode, [property: JsonPropertyName("creado")] string Created);
}

/// <summary>
/// Los ajustes de las teclas que había en un perfil antes de que EITO RGB los cambiara, y los últimos que puso.
/// Se crea antes de la primera escritura.
/// </summary>
public sealed record KeyBackup(int Profile, KeyTable Before, KeyTable Last, string Created)
{
    const string CurrentFormat = "eito-r82-2844-0507/teclas-1";

    public string ToJson() => JsonSerializer.Serialize(new Stored(CurrentFormat, Profile, Created, ToText(Before), ToText(Last)));

    public static KeyBackup Parse(string text)
    {
        try
        {
            if (text.Length <= 40_000 && JsonSerializer.Deserialize<Stored>(text) is { Format: CurrentFormat, Profile: >= 1 and <= 4, Before: not null, Last: not null } file)
                return new(file.Profile, ToTable(file.Before), ToTable(file.Last), file.Created ?? "");
        }
        catch (Exception e) when (e is JsonException or FormatException or KeyboardException) { }
        throw new KeyboardException(Fault.Backup, "El respaldo de los ajustes de las teclas no es válido. No se escribirá nada en el teclado.");
    }

    // Una línea hexadecimal por columna, con el número que usa el teclado.
    static Dictionary<int, string> ToText(KeyTable table) => Enum.GetValues<KeyColumn>().ToDictionary(c => (int)c, c => Convert.ToHexString(table[c]));
    static KeyTable ToTable(Dictionary<int, string> text) =>
        new(text.Where(c => c.Key is >= 0 and <= 255).ToDictionary(c => (KeyColumn)c.Key, c => Convert.FromHexString(c.Value)));

    sealed record Stored(
        [property: JsonPropertyName("format")] string Format, [property: JsonPropertyName("profile")] int Profile, [property: JsonPropertyName("creado")] string? Created,
        [property: JsonPropertyName("antes")] Dictionary<int, string> Before, [property: JsonPropertyName("puesto")] Dictionary<int, string> Last);
}

/// <summary>Lo que hacía cada tecla de un perfil antes del primer cambio de EITO RGB, y lo último que puso.</summary>
/// <param name="OnlyActions">Copia de una versión anterior a la 3.3, que no cambiaba la función ni la segunda capa y no las anotaba.</param>
public sealed record ActionBackup(int Profile, KeyActions Before, KeyActions Last, string Created, bool OnlyActions = false)
{
    const string OldFormat = "eito-r82-2844-0507/acciones-1", CurrentFormat = "eito-r82-2844-0507/acciones-2";

    /// <summary>Una copia antigua, con lo que no anotaba tomado de cómo está ahora: EITO RGB no lo había tocado.</summary>
    public ActionBackup CompletedWith(KeyActions now) =>
        OnlyActions ? this with { Before = now.WithActionsOf(Before, onlyActions: true), Last = now.WithActionsOf(Last, onlyActions: true), OnlyActions = false } : this;

    public string ToJson() => JsonSerializer.Serialize(new Stored(CurrentFormat, Profile, Created, ToText(Before), ToText(Last)));

    // Una línea hexadecimal: las dos capas, la función y el tiempo de cada tecla.
    static string ToText(KeyActions a) => Convert.ToHexString([.. a.Layer(0), .. a.Layer(1), .. a.Roles, .. a.Times]);

    static KeyActions ToActions(string text, bool old)
    {
        const int layer = KeyActions.LayerLength, slots = KeyActions.SlotCount;
        var data = Convert.FromHexString(text);
        if (old && data.Length == layer) data = [.. data, .. new byte[layer + slots * 2]];
        return data.Length == layer * 2 + slots * 2 ? new([data[..layer], data[layer..(layer * 2)]], data[(layer * 2)..^slots], data[^slots..]) : throw new FormatException();
    }

    public static ActionBackup Parse(string text)
    {
        try
        {
            if (text.Length <= 10_000 && JsonSerializer.Deserialize<Stored>(text) is { Format: OldFormat or CurrentFormat, Profile: >= 1 and <= 4, Before: not null, Last: not null } file)
            {
                var old = file.Format == OldFormat;
                return new(file.Profile, ToActions(file.Before, old), ToActions(file.Last, old), file.Created ?? "", old);
            }
        }
        catch (Exception e) when (e is JsonException or FormatException or ArgumentException) { }
        throw new KeyboardException(Fault.Backup, "El respaldo de lo que hacía cada tecla no es válido. No se escribirá nada en el teclado.");
    }

    sealed record Stored(
        [property: JsonPropertyName("format")] string Format, [property: JsonPropertyName("profile")] int Profile, [property: JsonPropertyName("creado")] string? Created,
        [property: JsonPropertyName("antes")] string Before, [property: JsonPropertyName("puesto")] string Last);
}

/// <summary>Lo que comparten los cuatro perfiles. Fn tiene dos juegos de funciones y el teclado usa uno.</summary>
public enum SharedPart { Fn1, Fn2, Macros, Rate }

/// <summary>Los bytes que había en una de esas partes antes del primer cambio de EITO RGB, y los últimos que puso.</summary>
public sealed record SharedBackup(SharedPart Part, byte[] Before, byte[] Last, string Created)
{
    const string CurrentFormat = "eito-r82-2844-0507/comun-1";

    static int LengthOf(SharedPart part) => part switch { SharedPart.Macros => Macro.Count * Macro.Length, SharedPart.Rate => 1, _ => KeyActions.LayerLength };

    public string ToJson() => JsonSerializer.Serialize(new Stored(CurrentFormat, Part.ToString(), Created, Convert.ToHexString(Before), Convert.ToHexString(Last)));

    public static SharedBackup Parse(string text)
    {
        try
        {
            if (text.Length <= 20_000 && JsonSerializer.Deserialize<Stored>(text) is { Format: CurrentFormat, Before: not null, Last: not null } file && Enum.TryParse<SharedPart>(file.Part, out var part)
                && Convert.FromHexString(file.Before) is var before && before.Length == LengthOf(part) && Convert.FromHexString(file.Last) is var last && last.Length == before.Length)
                return new(part, before, last, file.Created ?? "");
        }
        catch (Exception e) when (e is JsonException or FormatException) { }
        throw new KeyboardException(Fault.Backup, "El respaldo de Fn, las macros o la frecuencia no es válido. No se escribirá nada en el teclado.");
    }

    sealed record Stored(
        [property: JsonPropertyName("format")] string Format, [property: JsonPropertyName("parte")] string Part, [property: JsonPropertyName("creado")] string? Created,
        [property: JsonPropertyName("antes")] string Before, [property: JsonPropertyName("puesto")] string Last);
}

/// <summary>
/// Hay como máximo un respaldo activo de la luz, uno de cada parte común y dos de las teclas por perfil: cómo responden y qué hacen. Al comprobar la restauración pasa al historial, y también
/// cuando cambia lo que se considera original. Nada se borra, salvo el registro de una luz en vivo bien terminada.
/// </summary>
public sealed class BackupStore(string folder)
{
    readonly string _active = Path.Combine(folder, "activo.json");
    readonly string _live = Path.Combine(folder, "en-vivo.json");
    readonly string _history = Path.Combine(folder, "Historial");

    public string Folder => folder;

    public Backup? ReadActive() => Read(_active) is { } text ? Backup.Parse(text) : null;

    static string? Read(string path)
    {
        try { return File.ReadAllText(path); }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { return null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new KeyboardException(Fault.Backup, "No se pudo leer el respaldo de iluminación. No se escribirá nada en el teclado.", e);
        }
    }

    /// <summary>Guarda el respaldo y comprueba la copia en disco. Si deja atrás algo original, aparta antes el anterior.</summary>
    public void SaveActive(Backup next)
    {
        var current = ReadActive();
        Guard(() =>
        {
            if (current is not null && !next.Keeps(current)) File.Copy(_active, NewInHistory("reemplazado"));
            Write(_active, next.ToJson(), current is not null);
        }, "No se pudo guardar el respaldo en disco. El teclado no se modificó.");
    }

    static void Write(string path, string text, bool overwrite)
    {
        AtomicFile.WriteText(path, text, overwrite);
        if (File.ReadAllText(path) != text) throw new IOException("La copia en disco no coincide.");
    }

    static void Guard(Action action, string message)
    {
        try { action(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new KeyboardException(Fault.Backup, message, e); }
    }

    /// <summary>Recupera un respaldo del editor web. Un archivo activo dañado se aparta, no se borra.</summary>
    public void Import(Backup backup)
    {
        try
        {
            if (ReadActive() is not null)
                throw new KeyboardException(Fault.Backup, "Ya hay un respaldo pendiente. Restaura la iluminación antes de abrir otro.");
        }
        catch (KeyboardException) when (Damaged()) { File.Move(_active, NewInHistory("dañado")); }
        SaveActive(backup);
    }

    bool Damaged()
    {
        try { Backup.Parse(File.ReadAllText(_active)); return false; }
        catch (KeyboardException) { return true; }
        catch (IOException) { return false; }
    }

    public void Archive() => Guard(() => File.Move(_active, NewInHistory("restaurado")),
        "La iluminación se recuperó, pero el respaldo no se pudo mover al historial.");

    /// <summary>La luz que hay que devolver, o null. Un registro dañado se aparta: no serviría para volver.</summary>
    public LiveRecord? ReadLive()
    {
        if (Read(_live) is not { } text) return null;
        var record = LiveRecord.Parse(text);
        if (record is null) ArchiveLive();
        return record;
    }

    public void SaveLive(LiveRecord record) => Guard(() => Write(_live, record.ToJson(), overwrite: false),
        "No se pudo guardar en disco la luz que tienes ahora. El teclado no se modificó.");

    /// <summary>La luz de antes ya está puesta y comprobada.</summary>
    public void DeleteLive() => Guard(() => File.Delete(_live),
        "La iluminación se recuperó, pero no se pudo borrar el registro de la luz en vivo.");

    /// <summary>Se eligió otro efecto con el teclado, así que ya no hay nada que devolver.</summary>
    public void ArchiveLive() => Guard(() => File.Move(_live, NewInHistory("en-vivo")),
        "No se pudo mover al historial el registro de la luz en vivo.");

    string KeysFile(int profile) => Path.Combine(folder, $"teclas-perfil-{profile}.json");

    /// <summary>Los ajustes de antes de ese perfil, o null si EITO RGB no los ha cambiado.</summary>
    public KeyBackup? ReadKeys(int profile)
    {
        if (Read(KeysFile(profile)) is not { } text) return null;
        var backup = KeyBackup.Parse(text);
        return backup.Profile == profile ? backup : throw new KeyboardException(Fault.Backup, "El respaldo de los ajustes de las teclas es de otro perfil. No se escribirá nada en el teclado.");
    }

    /// <summary>Guarda el respaldo antes de escribir y comprueba la copia en disco.</summary>
    /// <param name="now">Lo que hay en el teclado. Si lo puso otro programa, se aparta también en el historial.</param>
    public void SaveKeys(KeyBackup next, KeyTable now) => Guard(() =>
    {
        // Las funciones que cambia Teclas no cuentan: están en su propio respaldo.
        bool Same(KeyTable old) => now.WithSettingsOf(old).SameAs(now);
        if (ReadKeys(next.Profile) is { } current && !Same(current.Last) && !Same(current.Before))
            Write(NewInHistory("teclas"), new KeyBackup(next.Profile, now, now, Backup.Now()).ToJson(), overwrite: false);
        Write(KeysFile(next.Profile), next.ToJson(), overwrite: true);
    }, "No se pudo guardar en disco cómo están las teclas. El teclado no se modificó.");

    /// <summary>Los ajustes de antes ya están puestos y comprobados.</summary>
    public void ArchiveKeys(int profile) => Guard(() => File.Move(KeysFile(profile), NewInHistory("teclas-restauradas")),
        "Los ajustes se recuperaron, pero su respaldo no se pudo mover al historial.");

    string ActionsFile(int profile) => Path.Combine(folder, $"acciones-perfil-{profile}.json");

    /// <summary>Lo que hacía antes cada tecla de ese perfil, o null si EITO RGB no lo ha cambiado.</summary>
    public ActionBackup? ReadActions(int profile)
    {
        if (Read(ActionsFile(profile)) is not { } text) return null;
        var backup = ActionBackup.Parse(text);
        return backup.Profile == profile ? backup : throw new KeyboardException(Fault.Backup, "El respaldo de lo que hacía cada tecla es de otro perfil. No se escribirá nada en el teclado.");
    }

    public void SaveActions(ActionBackup next, KeyActions now) => Guard(() =>
    {
        if (ReadActions(next.Profile)?.CompletedWith(now) is { } current && !now.SameAs(current.Last) && !now.SameAs(current.Before))
            Write(NewInHistory("acciones"), new ActionBackup(next.Profile, now, now, Backup.Now()).ToJson(), overwrite: false);
        Write(ActionsFile(next.Profile), next.ToJson(), overwrite: true);
    }, "No se pudo guardar en disco qué hace cada tecla. El teclado no se modificó.");

    public void ArchiveActions(int profile) => Guard(() => File.Move(ActionsFile(profile), NewInHistory("acciones-restauradas")),
        "Las teclas se recuperaron, pero su respaldo no se pudo mover al historial.");

    static string NameOf(SharedPart part) => part switch { SharedPart.Fn1 => "fn-1", SharedPart.Fn2 => "fn-2", SharedPart.Macros => "macros", _ => "frecuencia" };
    string SharedFile(SharedPart part) => Path.Combine(folder, NameOf(part) + ".json");

    /// <summary>Lo que había antes en una parte común, o null si EITO RGB no la ha cambiado.</summary>
    public SharedBackup? ReadShared(SharedPart part)
    {
        if (Read(SharedFile(part)) is not { } text) return null;
        var backup = SharedBackup.Parse(text);
        return backup.Part == part ? backup : throw new KeyboardException(Fault.Backup, "Un respaldo está en el archivo de otro. No se escribirá nada en el teclado.");
    }

    /// <summary>Guarda el respaldo antes de escribir. Lo que hubiera puesto otro programa se aparta en el historial.</summary>
    public SharedBackup SaveShared(SharedPart part, byte[] now, byte[] next)
    {
        var current = ReadShared(part);
        var backup = current is null ? new SharedBackup(part, now, next, Backup.Now()) : current with { Last = next };
        Guard(() =>
        {
            if (current is not null && !now.AsSpan().SequenceEqual(current.Last) && !now.AsSpan().SequenceEqual(current.Before))
                Write(NewInHistory(NameOf(part)), new SharedBackup(part, now, now, Backup.Now()).ToJson(), overwrite: false);
            Write(SharedFile(part), backup.ToJson(), overwrite: true);
        }, "No se pudo guardar la copia en disco. El teclado no se modificó.");
        return backup;
    }

    public void ArchiveShared(SharedPart part) => Guard(() => File.Move(SharedFile(part), NewInHistory(NameOf(part) + "-restaurado")),
        "Se recuperó, pero su respaldo no se pudo mover al historial.");

    string NewInHistory(string suffix)
    {
        Directory.CreateDirectory(_history);
        var stamp = DateTime.Now.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture);
        for (var n = 1; ; n++)
        {
            var target = Path.Combine(_history, $"{stamp}-{suffix}{(n == 1 ? "" : "-" + n)}.json");
            if (!File.Exists(target)) return target;
        }
    }
}
