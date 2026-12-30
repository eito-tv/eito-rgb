namespace EitoRgb.Core;

public enum Discovery { Absent, Single, Multiple, Incompatible }

/// <summary>Acceso al teclado. Hay una implementación nativa y un simulador.</summary>
public interface IKeyboardTransport
{
    /// <summary>Busca por descriptores de Windows, sin enviar nada al dispositivo.</summary>
    Discovery Discover();
    /// <summary>Abre el único teclado encontrado, sin compartirlo cuando Windows lo permite.</summary>
    IKeyboardChannel Open();
}

/// <summary>Canal de informes Feature de 64 bytes con ID 0.</summary>
public interface IKeyboardChannel : IDisposable
{
    void Send(ReadOnlySpan<byte> report);
    byte[] Receive();
}

public enum Fault { Absent, Multiple, Incompatible, Busy, Disconnected, Mismatch, Changed, Blocked, Backup }

/// <summary>Error esperado, con un texto que se puede mostrar tal cual.</summary>
public sealed class KeyboardException(Fault fault, string message, Exception? inner = null) : Exception(message, inner)
{
    public Fault Fault { get; } = fault;
}

/// <summary>Pausas entre operaciones. Las pruebas usan <see cref="None"/>.</summary>
public sealed class Pacer(Action<int> wait)
{
    public static Pacer Real { get; } = new(milliseconds => PreciseTimer.Sleep(TimeSpan.FromMilliseconds(milliseconds)));
    public static Pacer None { get; } = new(_ => { });
    public void Wait(int milliseconds) => wait(milliseconds);
}

public sealed record Identity(int Profile, byte[] Mode, byte LightSync)
{
    public bool SameAs(Identity other) =>
        Profile == other.Profile && LightSync == other.LightSync && Mode.AsSpan().SequenceEqual(other.Mode);
}

/// <summary>Todo lo que se puede leer de la iluminación: el modo y las cinco imágenes guardadas.</summary>
public sealed record Snapshot(Identity Identity, IReadOnlyList<byte[]> Pictures)
{
    public bool SameAs(Snapshot other) => Identity.SameAs(other.Identity) && SamePictures(Pictures, other.Pictures);

    public static bool SamePictures(IReadOnlyList<byte[]> a, IReadOnlyList<byte[]> b) =>
        a.Count == b.Count && a.Zip(b).All(pair => pair.First.AsSpan().SequenceEqual(pair.Second));
}

/// <summary>Operaciones conocidas sobre un canal abierto.</summary>
/// <param name="limit">Lo más que se puede enviar. Sin indicarlo, solo consultas.</param>
sealed class KeyboardSession(IKeyboardChannel channel, Pacer pacer, ReportKind limit = ReportKind.Read) : IDisposable
{
    /// <summary>Se activa justo antes del primer informe que cambia algo guardado.</summary>
    public bool Wrote { get; set; }
    public ReportKind Limit { get; set; } = limit;

    static void Check(bool ok, Fault fault = Fault.Busy, string message =
        "El teclado respondió algo que no corresponde. Suele pasar cuando GearHub u otro control RGB está abierto. Ciérralo y vuelve a comprobar.")
    {
        if (!ok) throw new KeyboardException(fault, message);
    }

    void Send(byte[] report)
    {
        var kind = Protocol.Classify(report);
        if (kind != ReportKind.Read && (kind == ReportKind.Forbidden || kind != Limit)) throw new InvalidOperationException("Informe HID no permitido.");
        Wrote |= kind is not (ReportKind.Read or ReportKind.Live);
        channel.Send(report);
    }

    /// <summary>Con las mismas pausas que GearHub por cable.</summary>
    byte[] Ask(byte[] request)
    {
        pacer.Wait(10);
        Send(request);
        pacer.Wait(10);
        var data = channel.Receive();
        var command = request[0];
        Check(data.Length == Protocol.ReportLength);
        // Las páginas de datos no repiten el comando. El perfil 1, 8000 veces por segundo y las opciones a cero son idénticos a la solicitud.
        Check(command is Protocol.GetPicture or Protocol.GetKeys or Protocol.GetActions or Protocol.GetFn or Protocol.GetMacro || data[0] == command);
        Check(command is Protocol.GetProfile or Protocol.GetRate or Protocol.GetOptions || !data.AsSpan().SequenceEqual(request));
        return data;
    }

    public Identity Identify()
    {
        var info = Ask(Protocol.Query(Protocol.GetInfo));
        Check(info.AsSpan(1, 4).SequenceEqual(new byte[] { 28, 11, 0, 0 }) && info[7] == 7 && info[8] == 5,
            Fault.Incompatible, "El teclado responde con otro modelo o versión. EITO RGB solo admite el R82 HE con ID 2844 y firmware V0507.");
        var profile = Ask(Protocol.Query(Protocol.GetProfile));
        Check(Protocol.Sum(profile.AsSpan(0, 8)) == 255 && profile[1] < 4);
        return new Identity(profile[1] + 1, ReadMode(), info[11]);
    }

    /// <summary>
    /// Lo mismo al terminar la luz en vivo, cuando el teclado acaba de recibir colores. Si contesta algo que no
    /// corresponde, por ejemplo porque GearHub también pregunta, repite la consulta. Nunca repite una escritura.
    /// </summary>
    public Identity IdentifyAfterLive()
    {
        for (var tries = 3; ; tries--)
        {
            pacer.Wait(100);
            try { return Identify(); }
            catch (KeyboardException e) when (e.Fault == Fault.Busy && tries > 1) { }
        }
    }

    public byte[] ReadMode() => Ask(Protocol.Query(Protocol.GetMode))[1..8];

    public byte[] ReadPicture(int slot)
    {
        var data = new List<byte>(384);
        for (var page = 0; page < 6; page++) data.AddRange(Ask(Protocol.PictureQuery((byte)slot, page)));
        return data.GetRange(0, Protocol.PictureLength).ToArray();
    }

    /// <summary>El modo y las cinco imágenes, leídos dos veces para descartar respuestas mezcladas con otro programa.</summary>
    public Snapshot TakeSnapshot()
    {
        var before = Identify();
        var first = ReadPictures();
        Check(Snapshot.SamePictures(first, ReadPictures()), message:
            "Dos lecturas seguidas de las imágenes guardadas no coinciden. Cierra GearHub y vuelve a comprobar.");
        var after = Identify();
        Check(before.SameAs(after), Fault.Changed, "La iluminación cambió durante la lectura. Vuelve a comprobar.");
        return new Snapshot(after, first);
    }

    byte[][] ReadPictures() => [.. Enumerable.Range(0, Protocol.PictureCount).Select(ReadPicture)];

    /// <summary>Una sola imagen en siete bloques, sin reintentos, y su relectura.</summary>
    public void WritePicture(int slot, byte[] picture)
    {
        for (var block = 0; block < Protocol.BlockCount; block++)
        {
            pacer.Wait(80);
            Send(Protocol.PictureBlock(slot, picture, block));
        }
        pacer.Wait(600);
        Check(ReadPicture(slot).AsSpan().SequenceEqual(picture), Fault.Mismatch,
            $"La relectura del patrón {slot + 1} no coincide con lo enviado. No se repetirá la escritura.");
    }

    /// <summary>La música o el color de este momento, en un solo informe que el teclado no guarda ni contesta.</summary>
    public void SendLive(byte[] report) => Send(report);

    /// <summary>
    /// Los ajustes de las 80 teclas. Las páginas no dicen a qué pregunta contestan, así que se leen dos veces y deben coincidir.
    /// </summary>
    public KeyTable ReadKeys()
    {
        // Byte 2: 0, pasos de 0,01 mm; 1, de 0,005 mm; 2, de 0,001 mm. Este modelo contesta 1.
        var features = Ask(Protocol.Query(Protocol.GetFeatures));
        Check(features[1] == 0xAA && features[2] == 1, Fault.Incompatible, "El teclado mide la activación de otra forma, así que EITO RGB no la cambia.");
        var first = ReadColumns();
        Check(first.SameAs(ReadColumns()), message: "Dos lecturas seguidas de los ajustes no coinciden. Cierra GearHub y vuelve a comprobar.");
        return first;
    }

    KeyTable ReadColumns() => new(Enum.GetValues<KeyColumn>().ToDictionary(column => column, column =>
        Enumerable.Range(0, Protocol.KeyReadPages(column)).SelectMany(page => Ask(Protocol.KeysQuery(column, page))).ToArray()));

    /// <summary>
    /// Las columnas que cambian, enteras y una sola vez, como GearHub, y las parejas de SnapKey, tecla por tecla. El teclado las
    /// guarda juntas con el último informe.
    /// </summary>
    public void WriteKeys(KeyTable from, KeyTable to)
    {
        // El número es la página, o la posición de la tecla en la columna de parejas.
        var parts = to.ChangedColumns(from).SelectMany(column => (column == KeyColumn.SnapPartner
            ? Protocol.KeySlots.Order().Where(slot => to[column][slot] != from[column][slot]) : Enumerable.Range(0, Protocol.KeyWritePages(column))).Select(at => (column, at))).ToList();
        foreach (var (column, at) in parts)
        {
            var last = (column, at) == parts[^1];
            pacer.Wait(20);
            Send(column == KeyColumn.SnapPartner ? Protocol.PartnerReport(at, to[column][at], last) : Protocol.KeysPage(column, to[column], at, last));
        }
        pacer.Wait(1000);
        Check(ReadKeys().SameAs(to), Fault.Mismatch, "La relectura no coincide con lo enviado. No se repetirá el cambio.");
    }

    /// <summary>Qué hace cada tecla en un perfil, de 1 a 4. Se lee dos veces, como los ajustes.</summary>
    /// <param name="table">De aquí sale la función de cada tecla.</param>
    public KeyActions ReadActions(int profile, KeyTable table)
    {
        KeyActions Read() => new([.. Enumerable.Range(0, KeyActions.LayerCount).Select(layer =>
            Enumerable.Range(0, Protocol.ActionPages).SelectMany(page => Ask(Protocol.ActionsQuery(profile - 1, page, layer))).ToArray())], table);
        var first = Read();
        Check(first.SameAs(Read()), message: "Dos lecturas seguidas de las teclas no coinciden. Cierra GearHub y vuelve a comprobar.");
        return first;
    }

    /// <summary>Las teclas que cambian, una sola vez. El teclado las guarda juntas con la última. La función va aparte, con los ajustes.</summary>
    public void WriteActions(int profile, KeyActions from, KeyActions to)
    {
        var changes = to.Changes(from);
        foreach (var change in changes)
        {
            pacer.Wait(20);
            Send(Protocol.ActionReport(profile - 1, change.Slot, to.At(change.Slot, change.Layer), last: change == changes[^1], change.Layer));
        }
        pacer.Wait(1000);
    }

    /// <summary>Lo que hacen las teclas con Fn, o null si el teclado está en modo Mac o de teléfono, que tiene las suyas. Se lee dos veces.</summary>
    public FnKeys? ReadFn()
    {
        var options = Ask(Protocol.Query(Protocol.GetOptions));
        Check(options[1] <= 3 && options[2] <= 1);
        if (options[1] != 0) return null;
        FnKeys Read() => new(options[2], [.. Enumerable.Range(0, Protocol.ActionPages).SelectMany(page => Ask(Protocol.FnQuery(options[2], page)))]);
        var first = Read();
        Check(first.SameAs(Read()), message: "Dos lecturas seguidas de las teclas con Fn no coinciden. Cierra GearHub y vuelve a comprobar.");
        return first;
    }

    /// <summary>Tecla por tecla y una sola vez, como GearHub: el teclado guarda cada una al recibirla.</summary>
    public void WriteFn(FnKeys from, FnKeys to)
    {
        foreach (var slot in to.Changes(from))
        {
            pacer.Wait(200);
            Send(Protocol.FnReport(to.Layer, slot, to.At(slot)));
        }
        pacer.Wait(1000);
        Check(ReadFn() is { } now && now.SameAs(to), Fault.Mismatch, "La relectura no coincide con lo enviado. No se repetirá el cambio.");
    }

    /// <summary>La posición en <see cref="Protocol.Rates"/>.</summary>
    public int ReadRate()
    {
        var rate = Ask(Protocol.Query(Protocol.GetRate))[2];
        Check(rate < Protocol.Rates.Count);
        return rate;
    }

    public void WriteRate(int rate)
    {
        pacer.Wait(80);
        Send(Protocol.RateReport(rate));
        pacer.Wait(1000);
        Check(ReadRate() == rate, Fault.Mismatch, "El teclado no confirmó la frecuencia. No se repetirá el cambio.");
    }

    /// <summary>Las macros, 256 bytes cada una, leídas dos veces.</summary>
    public byte[][] ReadMacros()
    {
        byte[][] Read() => [.. Enumerable.Range(0, Macro.Count).Select(macro =>
            Enumerable.Range(0, Protocol.MacroReadPages).SelectMany(page => Ask(Protocol.MacroQuery(macro, page))).ToArray())];
        var first = Read();
        Check(Snapshot.SamePictures(first, Read()), message: "Dos lecturas seguidas de las macros no coinciden. Cierra GearHub y vuelve a comprobar.");
        return first;
    }

    /// <summary>Una macro en cinco bloques, sin reintentos. El teclado la guarda al recibir el último.</summary>
    public void WriteMacro(int macro, byte[] data)
    {
        for (var block = 0; block < Protocol.MacroWritePages; block++)
        {
            pacer.Wait(80);
            Send(Protocol.MacroBlock(macro, data, block));
        }
        pacer.Wait(600);
    }

    /// <param name="profile">De 1 a 4.</param>
    public void WriteProfile(int profile)
    {
        pacer.Wait(80);
        Send(Protocol.ProfileReport(profile - 1));
        pacer.Wait(600);
    }

    public void WriteMode(byte[] mode)
    {
        pacer.Wait(80);
        Send(Protocol.ModeReport(mode));
        pacer.Wait(600);
    }

    public void Dispose() => channel.Dispose();
}
