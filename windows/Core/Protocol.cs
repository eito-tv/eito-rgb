namespace EitoRgb.Core;

/// <summary>
/// Informes HID del R82 HE (ID 2844, V0507). Solo existen los que la aplicación necesita: consultas, las imágenes
/// de los patrones 2 a 5, el modo de luz, la música y el color de pantalla, la activación y la función de las teclas,
/// lo que hacen con Fn, las macros, el perfil y la frecuencia.
/// Ver Protocolo.md.
/// </summary>
public static class Protocol
{
    public const int ReportLength = 64;
    public const int PictureLength = 378;
    public const int ModeLength = 7;
    public const int BlockLength = 56;
    public const int BlockCount = 7;
    /// <summary>Imágenes que caben en el teclado: los patrones 1 a 5, aquí de 0 a 4.</summary>
    public const int PictureCount = 5;

    public const byte GetInfo = 0x8F, GetProfile = 0x84, GetMode = 0x87, GetPicture = 0x8C;
    public const byte GetFeatures = 0xE6, GetKeys = 0xE5, GetActions = 0x8A, GetRate = 0x83, GetOptions = 0x89, GetMacro = 0x8B, GetFn = 0x90;
    public const byte SetMode = 0x07, SetPicture = 0x0C, SetKeys = 0x65, SetAction = 0x0A, SetRate = 0x03, SetProfile = 0x04, SetMacro = 0x0B, SetFn = 0x10;
    /// <summary>Lo que el teclado muestra y no guarda: un color para todas las teclas (modo 21) y las alturas de la música (22).</summary>
    public const byte SetScreenColor = 0x0E, SetBands = 0x0D;
    public const int BandCount = 16, BandMax = 6;

    /// <summary>Patrón 1, el del usuario. Solo lectura.</summary>
    public const byte UserSlot = 0;
    /// <summary>Patrón 5, el que la aplicación propone para guardar.</summary>
    public const byte EitoSlot = 4;

    const byte PictureEffect = 13, ScreenEffect = 21, MusicEffect = 22;

    /// <summary>LightUserPicture con brillo máximo, como lo envía GearHub.</summary>
    public static byte[] PictureMode(int slot) => slot is >= 0 and < PictureCount
        ? [PictureEffect, 4, 4, (byte)(slot << 4), 0, 200, 200] : throw new ArgumentOutOfRangeException(nameof(slot));

    /// <summary>LightScreenColor: todas las teclas con el color que se va enviando.</summary>
    public static byte[] ScreenMode => [ScreenEffect, 4, 4, 0, 250, 255, 250];

    /// <summary>LightMusicFollow2: el teclado dibuja las alturas que recibe. Aquí el arcoíris es la clase 0 y el color propio, la 4.</summary>
    /// <param name="layout">0, barras desde abajo; 1, filas desde el centro; 2, filas desde la izquierda.</param>
    /// <param name="brightness">De 0 a 4.</param>
    /// <param name="color">Cantidad de luz roja, verde y azul, o null para arcoíris.</param>
    public static byte[] MusicMode(int layout, int brightness, byte[]? color)
    {
        if (layout is < 0 or > 2 || brightness is < 0 or > 4 || color is not (null or { Length: 3 }))
            throw new ArgumentException("Modo de música incorrecto.");
        return [MusicEffect, 4, (byte)brightness, (byte)(layout << 4 | (color is null ? 0 : 4)),
            .. color is null or [255, 255, 255] ? [250, 255, 250] : color];
    }

    /// <summary>Posiciones RGB de las 80 teclas.</summary>
    public static IReadOnlySet<int> KeySlots { get; } = KeyMap.Keys.Select(key => key.Slot).ToHashSet();

    static byte[] Pack(ReadOnlySpan<byte> header, ReadOnlySpan<byte> body = default)
    {
        var report = new byte[ReportLength];
        header.CopyTo(report);
        report[header.Length] = (byte)(255 - Sum(header));
        body.CopyTo(report.AsSpan(header.Length + 1));
        return report;
    }

    public static byte Sum(ReadOnlySpan<byte> data)
    {
        byte sum = 0;
        foreach (var value in data) sum = unchecked((byte)(sum + value));
        return sum;
    }

    public static byte[] Query(byte command) => Pack([command, 0, 0, 0, 0, 0, 0]);

    public static byte[] PictureQuery(byte slot, int page) => Pack([GetPicture, slot, 255, (byte)page, 0, 0, 0]);

    /// <param name="slot">De 1 a 4, los patrones 2 a 5. El patrón 1 no se puede escribir.</param>
    public static byte[] PictureBlock(int slot, ReadOnlySpan<byte> picture, int block)
    {
        if (picture.Length != PictureLength) throw new ArgumentException("Tamaño de imagen incorrecto.");
        if (slot is <= UserSlot or >= PictureCount) throw new ArgumentOutOfRangeException(nameof(slot));
        var start = block * BlockLength;
        var size = Math.Min(BlockLength, PictureLength - start);
        var last = block == BlockCount - 1;
        return Pack([SetPicture, (byte)slot, 255, (byte)block, (byte)size, (byte)(last ? 1 : 0), 0], picture.Slice(start, size));
    }

    public static byte[] ModeReport(ReadOnlySpan<byte> mode) => Pack([SetMode, .. mode]);

    /// <summary>Las 16 alturas de la música, de 0 a 6. No se guardan.</summary>
    public static byte[] Bands(ReadOnlySpan<byte> levels)
    {
        if (levels.Length != BandCount || levels.IndexOfAnyExceptInRange((byte)0, (byte)BandMax) >= 0) throw new ArgumentException("Alturas incorrectas.");
        return Pack([SetBands, 0, 0, 0, 0, 0, 0], levels);
    }

    /// <summary>En los modos por filas, el largo de cada una es la suma de dos alturas seguidas.</summary>
    public static void SetRow(Span<byte> bands, int row, int length) => (bands[row * 2], bands[row * 2 + 1]) = ((byte)((length + 1) / 2), (byte)(length / 2));

    static readonly (int Column, int Row)[] Wasd = [.. KeyMap.Keys.Where(k => k.Slot is 9 or 14 or 15 or 21).Select(k => ((int)(k.Center * BandCount), k.Row))];

    /// <summary>Sube lo justo para que W, A, S y D queden encendidas. Desde el centro (opción 1) habría que llenar casi toda la fila: no se hace.</summary>
    public static void KeepWasd(Span<byte> bands, int layout)
    {
        foreach (var (column, row) in Wasd)
            if (layout == 0) bands[column] = Math.Max(bands[column], (byte)(KeyMap.Rows - row));
            else if (layout == 2 && bands[row * 2] + bands[row * 2 + 1] <= column) SetRow(bands, row, column + 1);
    }

    /// <summary>El color de todas las teclas. No se guarda.</summary>
    public static byte[] ScreenColor(byte red, byte green, byte blue) => Pack([SetScreenColor, red, green, blue, 0, 0, 0]);

    /// <summary>Patrón que muestra este modo, de 0 a 4, o null si es un efecto.</summary>
    public static int? ShownSlot(ReadOnlySpan<byte> mode) =>
        mode.Length == ModeLength && mode[0] == PictureEffect ? mode[3] >> 4 : null;

    /// <summary>El teclado espera música o color de pantalla, aunque se haya cambiado el brillo con Fn.</summary>
    public static bool ExpectsLive(ReadOnlySpan<byte> mode) => mode.Length == ModeLength && mode[0] is ScreenEffect or MusicEffect;

    /// <summary>El mismo efecto o la misma imagen, aunque cambien el brillo, la velocidad o el color.</summary>
    public static bool SameEffect(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b) => a[0] == b[0] && a[3] >> 4 == b[3] >> 4;

    /// <summary>Modo que se puede volver a poner sin interpretar sus bytes: lo que GearHub declara para el R82 HE.</summary>
    public static bool IsRestorable(ReadOnlySpan<byte> mode) =>
        mode.Length == ModeLength && mode[0] is <= 19 or ScreenEffect or MusicEffect && mode[1] <= 4 && mode[2] <= 4
        && (ShownSlot(mode) ?? 0) < PictureCount;

    /// <summary>Páginas que ocupa una columna al leerla, de 64 bytes, y al escribirla, de 56.</summary>
    static int PagesOf(KeyColumn column, int length) => (KeyTable.SlotCount * KeyTable.WidthOf(column) + length - 1) / length;
    public static int KeyReadPages(KeyColumn column) => PagesOf(column, ReportLength);
    public static int KeyWritePages(KeyColumn column) => PagesOf(column, BlockLength);

    public static byte[] KeysQuery(KeyColumn column, int page) => Pack([GetKeys, (byte)column, 1, (byte)page, 0, 0, 0]);

    /// <summary>Una página de una columna de ajustes. El teclado no la aplica ni la guarda hasta recibir la última.</summary>
    /// <param name="last">Es la última de todo el cambio, no de la columna.</param>
    public static byte[] KeysPage(KeyColumn column, ReadOnlySpan<byte> data, int page, bool last)
    {
        if (!KeyTable.IsWritable(column) || column == KeyColumn.SnapPartner || page < 0 || page >= KeyWritePages(column) || data.Length != KeyTable.SlotCount * KeyTable.WidthOf(column))
            throw new ArgumentException("Columna de ajustes incorrecta.");
        var start = page * BlockLength;
        return Pack([SetKeys, (byte)column, 1, (byte)page, (byte)(last ? 1 : 0), 0, 0], data.Slice(start, Math.Min(BlockLength, data.Length - start)));
    }

    /// <summary>La pareja de SnapKey de una tecla. Esta columna no admite páginas: el teclado solo guardaría un valor de cada una.</summary>
    public static byte[] PartnerReport(int slot, byte partner, bool last)
    {
        if (!KeySlots.Contains(slot) || !KeyTable.IsPartner(partner)) throw new ArgumentException("Pareja de SnapKey incorrecta.");
        return Pack([SetKeys, (byte)KeyColumn.SnapPartner, 0, (byte)slot, (byte)(last ? 1 : 0), 0, 0], [partner]);
    }

    public const int ActionPages = KeyActions.LayerLength / ReportLength;

    /// <param name="profile">De 0 a 3.</param>
    public static byte[] ActionsQuery(int profile, int page, int layer = 0) => Pack([GetActions, (byte)profile, 255, (byte)page, (byte)layer, 0, 0]);

    /// <summary>Qué hace una tecla en una capa.</summary>
    /// <param name="last">Es la última del cambio: el teclado las guarda todas.</param>
    public static byte[] ActionReport(int profile, int slot, ReadOnlySpan<byte> action, bool last, int layer = 0)
    {
        if (profile is < 0 or > 3 || !KeySlots.Contains(slot) || !KeyActions.IsKnown(action) || layer is < 0 or >= KeyActions.LayerCount) throw new ArgumentException("Acción de tecla incorrecta.");
        return Pack([SetAction, (byte)profile, (byte)slot, 0, 0, (byte)(last ? 1 : 0), (byte)layer], action);
    }

    /// <summary>Veces por segundo que el teclado contesta al PC. El índice es el número que usa el teclado.</summary>
    public static IReadOnlyList<int> Rates { get; } = [8000, 4000, 2000, 1000, 500, 250, 125];

    /// <param name="rate">La posición en <see cref="Rates"/>.</param>
    public static byte[] RateReport(int rate) => rate >= 0 && rate < Rates.Count ? Pack([SetRate, 0, (byte)rate, 0, 0, 0, 0]) : throw new ArgumentOutOfRangeException(nameof(rate));

    /// <param name="profile">De 0 a 3.</param>
    public static byte[] ProfileReport(int profile) => profile is >= 0 and <= 3 ? Pack([SetProfile, (byte)profile, 0, 0, 0, 0, 0]) : throw new ArgumentOutOfRangeException(nameof(profile));

    /// <summary>Lo que hacen las teclas con Fn en Windows.</summary>
    public static byte[] FnQuery(int layer, int page) => Pack([GetFn, 0, (byte)layer, 255, (byte)page, 0, 0]);

    /// <summary>Qué hace una tecla con Fn. El teclado lo guarda en cuanto lo recibe.</summary>
    public static byte[] FnReport(int layer, int slot, ReadOnlySpan<byte> action)
    {
        if (layer is < 0 or > 1 || !KeySlots.Contains(slot) || slot == KeyActions.FnSlot || !KeyActions.IsKnown(action)) throw new ArgumentException("Acción de Fn incorrecta.");
        return Pack([SetFn, 0, (byte)layer, (byte)slot, 0, 0, 0], action);
    }

    public const int MacroReadPages = Macro.Length / ReportLength, MacroWritePages = 5;

    /// <summary>El teclado cuenta las macros de dos en dos al leerlas: cada consulta abarca 512 bytes. Al escribirlas, de una en una.</summary>
    public static byte[] MacroQuery(int macro, int page) => Pack([GetMacro, (byte)(macro / 2), (byte)(macro % 2 * MacroReadPages + page), 0, 0, 0, 0]);

    /// <summary>
    /// Un bloque de una macro. Se envían siempre los cinco: el teclado guarda lo que quedara de la anterior en los que faltan.
    /// </summary>
    /// <param name="data">Los 256 bytes de una macro, o ceros para vaciarla.</param>
    public static byte[] MacroBlock(int macro, ReadOnlySpan<byte> data, int block)
    {
        if (macro is < 0 or >= Macro.Count || block is < 0 or >= MacroWritePages || !IsMacro(data)) throw new ArgumentException("Macro incorrecta.");
        var start = block * BlockLength;
        return Pack([SetMacro, (byte)macro, (byte)block, BlockLength, (byte)(block == MacroWritePages - 1 ? 1 : 0), 0, 0], data.Slice(start, Math.Min(BlockLength, data.Length - start)));
    }

    static bool IsMacro(ReadOnlySpan<byte> data) => data.Length == Macro.Length && (data.IndexOfAnyExcept((byte)0) < 0 || Macro.Parse(data) is not null);

    /// <summary>
    /// Última barrera antes del cable: lista cerrada de informes. Todo lo demás se rechaza.
    /// </summary>
    public static ReportKind Classify(ReadOnlySpan<byte> report)
    {
        if (report.Length != ReportLength) return ReportKind.Forbidden;
        switch (report[0])
        {
            case GetInfo or GetProfile or GetMode or GetFeatures or GetRate or GetOptions:
                return report.SequenceEqual(Query(report[0])) ? ReportKind.Read : ReportKind.Forbidden;
            case GetPicture:
                return report[1] < PictureCount && report[3] < 6
                    && report.SequenceEqual(PictureQuery(report[1], report[3])) ? ReportKind.Read : ReportKind.Forbidden;
            case GetKeys:
                return Enum.IsDefined((KeyColumn)report[1]) && report[3] < KeyReadPages((KeyColumn)report[1])
                    && report.SequenceEqual(KeysQuery((KeyColumn)report[1], report[3])) ? ReportKind.Read : ReportKind.Forbidden;
            case SetPicture:
                return report[1] is > UserSlot and < PictureCount && report[3] < BlockCount
                    && report.SequenceEqual(PictureBlock(report[1], Unpack(report, report[3], PictureLength), report[3])) ? ReportKind.Write : ReportKind.Forbidden;
            case SetMode:
                var mode = report.Slice(1, ModeLength);
                return IsRestorable(mode) && report.SequenceEqual(ModeReport(mode)) ? ReportKind.Write : ReportKind.Forbidden;
            case SetKeys:
                var column = (KeyColumn)report[1];
                if (column == KeyColumn.SnapPartner)
                    return KeySlots.Contains(report[3]) && report[4] <= 1 && KeyTable.IsPartner(report[8]) && report.SequenceEqual(PartnerReport(report[3], report[8], report[4] == 1))
                        ? ReportKind.Keys : ReportKind.Forbidden;
                if (!KeyTable.IsWritable(column) || report[3] >= KeyWritePages(column) || report[4] > 1) return ReportKind.Forbidden;
                var values = Unpack(report, report[3], KeyTable.SlotCount * KeyTable.WidthOf(column));
                return KeyTable.IsSafe(column, values) && report.SequenceEqual(KeysPage(column, values, report[3], report[4] == 1))
                    ? ReportKind.Keys : ReportKind.Forbidden;
            case GetActions:
                return report[1] < 4 && report[3] < ActionPages && report[4] < KeyActions.LayerCount && report.SequenceEqual(ActionsQuery(report[1], report[3], report[4])) ? ReportKind.Read : ReportKind.Forbidden;
            case SetAction:
                var action = report.Slice(8, KeyActions.ActionLength);
                return report[1] < 4 && KeySlots.Contains(report[2]) && report[5] <= 1 && report[6] < KeyActions.LayerCount && KeyActions.IsKnown(action)
                    && report.SequenceEqual(ActionReport(report[1], report[2], action, report[5] == 1, report[6])) ? ReportKind.Actions : ReportKind.Forbidden;
            case SetRate:
                return report[2] < Rates.Count && report.SequenceEqual(RateReport(report[2])) ? ReportKind.Rate : ReportKind.Forbidden;
            case SetProfile:
                return report[1] <= 3 && report.SequenceEqual(ProfileReport(report[1])) ? ReportKind.Profile : ReportKind.Forbidden;
            case GetFn:
                return report[2] <= 1 && report[4] < ActionPages && report.SequenceEqual(FnQuery(report[2], report[4])) ? ReportKind.Read : ReportKind.Forbidden;
            case SetFn:
                var function = report.Slice(8, KeyActions.ActionLength);
                return report[2] <= 1 && KeySlots.Contains(report[3]) && report[3] != KeyActions.FnSlot && KeyActions.IsKnown(function)
                    && report.SequenceEqual(FnReport(report[2], report[3], function)) ? ReportKind.Fn : ReportKind.Forbidden;
            case GetMacro:
                return report[1] < Macro.Count / 2 && report[2] < MacroReadPages * 2
                    && report.SequenceEqual(MacroQuery(report[1] * 2 + report[2] / MacroReadPages, report[2] % MacroReadPages)) ? ReportKind.Read : ReportKind.Forbidden;
            case SetMacro:
                // Un bloque suelto no dice si la macro entera está bien: eso se comprueba al montarla. Aquí, que no se salga de su sitio.
                return report[1] < Macro.Count && report[2] < MacroWritePages && report.SequenceEqual(Pack([SetMacro, report[1], report[2], BlockLength,
                    (byte)(report[2] == MacroWritePages - 1 ? 1 : 0), 0, 0], Unpack(report, report[2], Macro.Length).AsSpan(report[2] * BlockLength, Math.Min(BlockLength, Macro.Length - report[2] * BlockLength))))
                    ? ReportKind.Macros : ReportKind.Forbidden;
            case SetBands:
                var levels = report.Slice(8, BandCount);
                return levels.IndexOfAnyExceptInRange((byte)0, (byte)BandMax) < 0 && report.SequenceEqual(Bands(levels)) ? ReportKind.Live : ReportKind.Forbidden;
            case SetScreenColor:
                return report.SequenceEqual(ScreenColor(report[1], report[2], report[3])) ? ReportKind.Live : ReportKind.Forbidden;
            default:
                return ReportKind.Forbidden;
        }

        // Los datos de un bloque, en su sitio, para volver a montar el informe y compararlo entero.
        static byte[] Unpack(ReadOnlySpan<byte> report, int block, int length)
        {
            var data = new byte[length];
            var start = block * BlockLength;
            report.Slice(8, Math.Min(BlockLength, length - start)).CopyTo(data.AsSpan(start));
            return data;
        }
    }
}

/// <summary>
/// Read no cambia nada. Live solo enciende luces. Write cambia la luz que el teclado guarda, Keys, cómo responden las
/// teclas, Actions, qué hacen, y las demás, lo que dice su nombre: una conexión abierta para una cosa no puede hacer otra.
/// </summary>
public enum ReportKind { Forbidden, Read, Live, Write, Keys, Actions, Fn, Macros, Rate, Profile }
