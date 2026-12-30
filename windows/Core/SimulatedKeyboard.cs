using System.Text.Json;

namespace EitoRgb.Core;

/// <summary>
/// Teclado falso para pruebas y para ensayar sin riesgo. Imita lo observado en el R82 HE: cada imagen se
/// acumula por bloques y se guarda con el último, y los ajustes de las teclas se pierden al desconectarlo si no llegó
/// la última página. El color de pantalla y la música no se guardan nunca. Su estado vive en un archivo.
/// </summary>
public sealed class SimulatedKeyboard(string? file = null) : IKeyboardTransport
{
    public sealed record State
    {
        public byte[] Mode { get; set; } = [15, 2, 4, 8, 250, 255, 250];
        /// <summary>Los cinco patrones. Al principio solo tiene colores el 1, como el teclado de Eito con WASD.</summary>
        public byte[][] Pictures { get; set; } = [InitialUserPicture(), new byte[Protocol.PictureLength],
            new byte[Protocol.PictureLength], new byte[Protocol.PictureLength], new byte[Protocol.PictureLength]];
        public int Profile { get; set; }
        /// <summary>Informes recibidos: consultas y escrituras.</summary>
        public int Reads { get; set; }
        public int Writes { get; set; }
        /// <summary>El último color de pantalla y las últimas alturas de la música.</summary>
        public byte[] Color { get; set; } = new byte[3];
        public byte[] Bands { get; set; } = new byte[Protocol.BandCount];
        /// <summary>Colores y alturas que se vieron, y los que llegaron en otro modo y no se ven.</summary>
        public int Live { get; set; }
        public int IgnoredLive { get; set; }
        /// <summary>Los ajustes de las teclas, por columna, y los que quedaron guardados. Al principio, los del teclado de Eito.</summary>
        public Dictionary<byte, byte[]> Keys { get; set; } = InitialKeys();
        public Dictionary<byte, byte[]> SavedKeys { get; set; } = InitialKeys();
        /// <summary>Lo que hace cada tecla en los cuatro perfiles, una capa detrás de otra, y lo que quedó guardado.</summary>
        public byte[][] Actions { get; set; } = InitialActions();
        public byte[][] SavedActions { get; set; } = InitialActions();
        public int ActionSaves { get; set; }
        /// <summary>Cambios de ajustes completos.</summary>
        public int KeySaves { get; set; }
        /// <summary>Los ajustes de los perfiles que no están puestos.</summary>
        public Dictionary<int, Dictionary<byte, byte[]>> OtherKeys { get; set; } = [];
        /// <summary>La posición en <see cref="Protocol.Rates"/>. Eito usa 4000.</summary>
        public byte Rate { get; set; } = 1;
        /// <summary>0, Windows. El juego de funciones de Fn que está puesto, y los dos.</summary>
        public byte System { get; set; }
        public byte FnLayer { get; set; }
        public byte[][] Fn { get; set; } = [InitialFn(), InitialFn()];
        /// <summary>Las macros, seguidas. Al principio, las dos de ejemplo del teclado, dos vacías y memoria sin usar.</summary>
        public byte[] Macros { get; set; } = InitialMacros();
        public int MacroSaves { get; set; }

        // Situaciones que se pueden provocar.
        public Discovery Discovery { get; set; } = Discovery.Single;
        public bool Busy { get; set; }
        public byte Model { get; set; } = 28;
        /// <summary>Se desconecta al recibir esta escritura, contando desde 1.</summary>
        public int? UnplugAtWrite { get; set; }
        /// <summary>Al recibir esta escritura, alguien pasa al siguiente perfil con una tecla.</summary>
        public int? NextProfileAtWrite { get; set; }
        /// <summary>Se desconecta al recibir este color o estas alturas, contando desde 1.</summary>
        public int? UnplugAtLive { get; set; }
        /// <summary>La relectura del patrón 5 devuelve un byte cambiado.</summary>
        public bool CorruptReads { get; set; }
        /// <summary>Otro programa pregunta a la vez y el teclado le contesta a él.</summary>
        public bool Interference { get; set; }
        /// <summary>Escribir una imagen daña el patrón 1.</summary>
        public bool DamageUserPicture { get; set; }
        /// <summary>Cada perfil tiene su propia luz, en vez de una para los cuatro.</summary>
        public bool LightPerProfile { get; set; }
        /// <summary>El teclado guarda una activación distinta de la que se le pidió.</summary>
        public bool DamageKeys { get; set; }
        /// <summary>Lo que contesta sobre la medida de la activación. 1 son pasos de 0,005 mm.</summary>
        public byte Precision { get; set; } = 1;
    }

    public State Data { get; private set; } = new();

    static byte[] InitialUserPicture()
    {
        var picture = new byte[Protocol.PictureLength];
        foreach (var slot in (int[])[9, 14, 15, 21]) new byte[] { 255, 20, 20 }.CopyTo(picture, slot * 3);
        return picture;
    }

    static Dictionary<byte, byte[]> InitialKeys()
    {
        // WASD con 0,45 mm; Q, Ctrl izquierdo y Espacio con 0,5; las demás con 0,59. A y D llevan SnapKey entre ellas.
        int[] wasd = [9, 14, 15, 21], others = [5, 8, 41], rapid = [5, 14, 15, 41], snap = [9, 21];
        int Of(int slot, int key, int first, int second, int outside) =>
            wasd.Contains(slot) ? first : others.Contains(slot) ? second : Protocol.KeySlots.Contains(slot) ? key : outside;
        return Enum.GetValues<KeyColumn>().ToDictionary(column => (byte)column, column =>
        {
            var values = Enumerable.Range(0, KeyTable.SlotCount).Select(slot => column switch
            {
                KeyColumn.Press => Of(slot, 118, 90, 100, 400),
                KeyColumn.Release => Of(slot, 202, 90, 100, 560),
                KeyColumn.RapidPress or KeyColumn.RapidRelease => Of(slot, 0, 30, 30, 0),
                KeyColumn.BottomDeadZone => 60,
                KeyColumn.Mode => snap.Contains(slot) ? 135 : rapid.Contains(slot) ? 128 : 0,
                KeyColumn.SnapPartner => slot switch { 0 or 1 => 0, 2 => 10, 9 => 21, 21 => 9, _ => 255 },
                KeyColumn.TopDeadZone => slot == 100 ? 158 : 0,
                _ => 0,
            });
            return KeyTable.WidthOf(column) == 1 ? values.Select(v => (byte)v).ToArray() : [.. values.SelectMany(v => new[] { (byte)v, (byte)(v >> 8) })];
        });
    }

    static byte[][] InitialActions() => [.. Enumerable.Range(0, 4).Select(_ => Enumerable.Range(0, KeyActions.SlotCount)
        .SelectMany(slot => slot < 90 ? KeyActions.Factory(slot) : slot == 91 ? [3, 0, 0xE2, 0] : new byte[4]).Concat(new byte[KeyActions.LayerLength]).ToArray())];

    static byte[] InitialFn() => [.. Enumerable.Range(0, KeyActions.SlotCount).SelectMany(FnKeys.Factory)];

    static byte[] InitialMacros()
    {
        var data = new byte[Macro.Count * Macro.Length];
        // A, B, C y espacio, cinco veces; y 1, 2, 3 y espacio.
        new byte[] { 5, 0, 4, 0x9E, 4, 0x1E, 5, 0x9E, 5, 0x1E, 6, 0x9E, 6, 0x1E, 0x2C, 0x9E, 0x2C, 0x1E }.CopyTo(data, 0);
        new byte[] { 5, 0, 0x1E, 0x81, 0x1E, 1, 0x1F, 0x81, 0x1F, 1, 0x20, 0x81, 0x20, 1, 0x2C, 0x81, 0x2C, 1 }.CopyTo(data, Macro.Length);
        data.AsSpan(4 * Macro.Length).Fill(0xFF);
        return data;
    }

    void Load()
    {
        if (file is not null && File.Exists(file)) Data = JsonSerializer.Deserialize<State>(File.ReadAllText(file)) ?? new();
    }

    void Save()
    {
        if (file is not null) AtomicFile.WriteText(file, JsonSerializer.Serialize(Data));
    }

    public Discovery Discover()
    {
        Load();
        return Data.Discovery;
    }

    public IKeyboardChannel Open()
    {
        Load();
        if (Data.Busy) throw new KeyboardException(Fault.Busy, "Otro programa está usando el teclado. Cierra GearHub y vuelve a comprobar.");
        return new Channel(this);
    }

    sealed class Channel(SimulatedKeyboard owner) : IKeyboardChannel
    {
        readonly byte[] _pending = new byte[Protocol.PictureLength], _macro = new byte[Protocol.MacroWritePages * Protocol.BlockLength];
        byte[] _last = [];
        bool _unplugged;

        public void Send(ReadOnlySpan<byte> report)
        {
            if (_unplugged) throw Lost();
            var data = owner.Data;
            var checksum = report[0] == Protocol.SetMode ? 9 : 8;
            if (report.Length != Protocol.ReportLength || Protocol.Sum(report[..checksum]) != 255)
                throw new InvalidOperationException("Suma de comprobación incorrecta.");
            switch (report[0])
            {
                case Protocol.SetPicture:
                    CountWrite();
                    if (report[1] is 0 or >= Protocol.PictureCount || report[2] != 255) throw new InvalidOperationException("Destino incorrecto.");
                    report.Slice(8, report[4]).CopyTo(_pending.AsSpan(report[3] * Protocol.BlockLength));
                    if (report[5] == 1)
                    {
                        data.Pictures[report[1]] = [.. _pending];
                        if (data.DamageUserPicture) data.Pictures[0][0] ^= 1;
                    }
                    break;
                case Protocol.SetMode:
                    CountWrite();
                    data.Mode = report.Slice(1, Protocol.ModeLength).ToArray();
                    break;
                case Protocol.SetKeys:
                    CountWrite();
                    var column = data.Keys[report[1]];
                    if ((report[2] == 0) != (report[1] == (byte)KeyColumn.SnapPartner)) throw new InvalidOperationException("Esa columna no se escribe así.");
                    if (report[2] == 0) column[report[3]] = report[8];
                    else
                    {
                        var from = report[3] * Protocol.BlockLength;
                        report.Slice(8, Math.Min(Protocol.BlockLength, column.Length - from)).CopyTo(column.AsSpan(from));
                    }
                    if (report[4] != 1) break;
                    if (data.DamageKeys) data.Keys[0][0]++;
                    data.SavedKeys = data.Keys.ToDictionary(c => c.Key, c => c.Value.ToArray());
                    data.KeySaves++;
                    break;
                case Protocol.SetAction:
                    CountWrite();
                    if (report[1] > 3 || report[2] >= KeyActions.SlotCount || report[6] >= KeyActions.LayerCount) throw new InvalidOperationException("Destino incorrecto.");
                    report.Slice(8, 4).CopyTo(data.Actions[report[1]].AsSpan(report[6] * KeyActions.LayerLength + report[2] * 4));
                    if (report[5] != 1) break;
                    if (data.DamageKeys) data.Actions[report[1]][2]++;
                    data.SavedActions = [.. data.Actions.Select(a => a.ToArray())];
                    data.ActionSaves++;
                    break;
                case Protocol.SetFn:
                    CountWrite();
                    if (report[1] != data.System || report[2] != data.FnLayer) throw new InvalidOperationException("Ese juego de funciones no está puesto.");
                    report.Slice(8, 4).CopyTo(data.Fn[report[2]].AsSpan(report[3] * 4));
                    if (data.DamageKeys) data.Fn[report[2]][2]++;
                    break;
                case Protocol.SetRate:
                    CountWrite();
                    if (!data.DamageKeys) data.Rate = report[2];
                    break;
                case Protocol.SetProfile:
                    CountWrite();
                    GoTo(report[1]);
                    break;
                case Protocol.SetMacro:
                    CountWrite();
                    report.Slice(8, report[3]).CopyTo(_macro.AsSpan(report[2] * Protocol.BlockLength));
                    if (report[4] != 1) break;
                    // Como el firmware: con menos bloques, lo que quedara de la anterior se guarda detrás.
                    var size = report[2] * Protocol.BlockLength + report[3];
                    if (size <= 0xFD) _macro[size] = _macro[size + 1] = 0;
                    _macro.AsSpan(0, Macro.Length).CopyTo(data.Macros.AsSpan(report[1] * Macro.Length));
                    if (data.DamageKeys) data.Macros[report[1] * Macro.Length]++;
                    data.MacroSaves++;
                    break;
                case Protocol.SetScreenColor:
                    data.Color = report.Slice(1, 3).ToArray();
                    CountLive(mode: 21);
                    return; // No cambia la respuesta pendiente.
                case Protocol.SetBands:
                    data.Bands = report.Slice(8, Protocol.BandCount).ToArray();
                    if (data.Bands.Any(height => height > Protocol.BandMax)) throw new InvalidOperationException("Altura incorrecta.");
                    CountLive(mode: 22);
                    return;
                default:
                    data.Reads++;
                    break;
            }
            _last = report.ToArray();
        }

        void CountLive(byte mode)
        {
            var data = owner.Data;
            if (data.Mode[0] != mode) data.IgnoredLive++;
            else if (++data.Live == data.UnplugAtLive)
            {
                data.UnplugAtLive = null;
                Unplug();
            }
        }

        void GoTo(byte profile)
        {
            var data = owner.Data;
            data.OtherKeys[data.Profile] = data.SavedKeys;
            data.Profile = profile;
            data.SavedKeys = data.OtherKeys.Remove(profile, out var own) ? own : InitialKeys();
            data.Keys = data.SavedKeys.ToDictionary(c => c.Key, c => c.Value.ToArray());
            if (data.LightPerProfile) data.Mode = [(byte)(1 + profile), 2, 4, 8, 250, 255, 250];
        }

        void CountWrite()
        {
            if (owner.Data.Writes + 1 == owner.Data.NextProfileAtWrite) GoTo((byte)((owner.Data.Profile + 1) % 4));
            if (++owner.Data.Writes != owner.Data.UnplugAtWrite) return;
            owner.Data.UnplugAtWrite = null;
            Unplug();
        }

        void Unplug()
        {
            _unplugged = true;
            owner.Data.Discovery = Discovery.Absent;
            owner.Data.Actions = [.. owner.Data.SavedActions.Select(a => a.ToArray())];
            owner.Data.Keys = owner.Data.SavedKeys.ToDictionary(c => c.Key, c => c.Value.ToArray());
            throw Lost();
        }

        static KeyboardException Lost() =>
            new(Fault.Disconnected, "Se perdió la conexión con el teclado. Revisa el cable y vuelve a comprobar.");

        public byte[] Receive()
        {
            if (_unplugged) throw Lost();
            var data = owner.Data;
            var answer = new byte[Protocol.ReportLength];
            if (data.Interference && data.Reads % 5 == 0)
            {
                answer[0] = 0x83;
                return answer;
            }
            switch (_last[0])
            {
                case Protocol.GetInfo:
                    new byte[] { Protocol.GetInfo, data.Model, 11, 0, 0, 0, 0, 7, 5 }.CopyTo(answer, 0);
                    break;
                case Protocol.GetProfile:
                    new byte[] { Protocol.GetProfile, (byte)data.Profile, 0, 0, 0, 0, 0, (byte)(123 - data.Profile) }.CopyTo(answer, 0);
                    break;
                case Protocol.GetMode:
                    answer[0] = Protocol.GetMode;
                    data.Mode.CopyTo(answer, 1);
                    break;
                case Protocol.GetFeatures:
                    new byte[] { Protocol.GetFeatures, 0xAA, data.Precision }.CopyTo(answer, 0);
                    break;
                case Protocol.GetKeys:
                    data.Keys[_last[1]].AsSpan(_last[3] * Protocol.ReportLength, Protocol.ReportLength).CopyTo(answer);
                    break;
                case Protocol.GetActions:
                    data.Actions[_last[1]].AsSpan(_last[4] * KeyActions.LayerLength + _last[3] * Protocol.ReportLength, Protocol.ReportLength).CopyTo(answer);
                    break;
                case Protocol.GetRate:
                    // El teclado solo rellena ese número: lo demás es la propia pregunta.
                    _last.CopyTo(answer, 0);
                    answer[2] = data.Rate;
                    break;
                case Protocol.GetOptions:
                    _last.CopyTo(answer, 0);
                    (answer[1], answer[2]) = (data.System, data.FnLayer);
                    break;
                case Protocol.GetFn:
                    data.Fn[_last[2]].AsSpan(_last[4] * Protocol.ReportLength, Protocol.ReportLength).CopyTo(answer);
                    break;
                case Protocol.GetMacro:
                    data.Macros.AsSpan(_last[1] * 512 + _last[2] * Protocol.ReportLength, Protocol.ReportLength).CopyTo(answer);
                    break;
                case Protocol.GetPicture:
                    var picture = data.Pictures[_last[1]];
                    var start = _last[3] * Protocol.ReportLength;
                    picture.AsSpan(start, Math.Min(answer.Length, picture.Length - start)).CopyTo(answer);
                    if (data.CorruptReads && _last[1] == Protocol.EitoSlot && _last[3] == 2 && data.Writes > 0) answer[5] ^= 1;
                    break;
            }
            return answer;
        }

        public void Dispose() => owner.Save();
    }
}
