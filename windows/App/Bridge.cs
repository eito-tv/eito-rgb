using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using EitoRgb.Core;
using Microsoft.VisualBasic.FileIO;

namespace EitoRgb.App;

/// <summary>
/// Lista cerrada de operaciones entre la página y Windows. La página nunca envía informes HID: elige un efecto de
/// la lista, entrega 80 colores, pide música, pantalla o movimiento, o elige valores para las teclas. Los colores viajan siempre igual, tres bytes por tecla en
/// el orden de <see cref="KeyMap.Keys"/> y en base64.
/// </summary>
sealed class Bridge
{
    const int MaxMessage = 400_000, MaxImport = 32_000, MaxPage = 4000;
    static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    readonly MainForm _window;
    readonly Options _options;
    readonly Action<string> _post;
    readonly DesignStore _designs;
    readonly BackupStore _backups;
    readonly LightingService _lighting;
    readonly Programs _programs;
    readonly Preview _preview = new();
    readonly KeyPresses _presses = new();
    int _running;
    bool _dirty;
    long? _askedAt;

    public SettingsStore Settings { get; }
    /// <summary>Hay una operación con el teclado en curso.</summary>
    public bool Busy => _running > 0;
    public bool Writing => _lighting.Writing;

    public Bridge(MainForm window, Options options, Action<string> post)
    {
        (_window, _options, _post) = (window, options, post);
        Settings = new(Path.Combine(options.DataFolder, "ajustes.json"));
        Action<string> recycle = options.Simulated ? File.Delete : path => FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        _designs = new(Path.Combine(options.DataFolder, "Perfiles"), recycle);
        // Ensayando no se toca el menú Inicio.
        _programs = new(options.Simulated ? Path.Combine(options.DataFolder, "Programas") : Programs.StartMenuFolder, recycle);
        _backups = new(Path.Combine(options.DataFolder, "Respaldos"));
        IKeyboardTransport transport = options.Simulated
            ? new SimulatedKeyboard(Path.Combine(options.DataFolder, "teclado-simulado.json")) : new HidTransport();
        _lighting = new(transport, _backups);
        // Llega desde el hilo de la luz en vivo. Al cerrar, la ventana puede no estar ya.
        _lighting.LiveChanged += (state, reason) =>
        {
            try { _window.BeginInvoke(() => { Listen(); Notify("vivo", new { estado = state, motivo = reason }); }); }
            catch (InvalidOperationException) { }
        };
    }

    /// <summary>Windows solo avisa de las teclas mientras en el teclado hay una luz que las sigue.</summary>
    void Listen()
    {
        var follow = _lighting.LiveSource is MotionSource motion && MotionSource.FollowsKeys(motion.Options.Style);
        if (!follow) _presses.Clear();
        _window.ListenKeys(follow);
    }

    /// <summary>Una tecla del R82 HE se pulsó o se soltó. Solo cuenta su sitio.</summary>
    public void KeyMoved(int slot, bool down)
    {
        if (down) _presses.Down(slot);
        else _presses.Up(slot);
    }

    public void Notify(string name, object? data = null) => _post(JsonSerializer.Serialize(new { evento = name, datos = data }, Json));

    public void DeviceChanged()
    {
        _lighting.DeviceChanged();
        Notify("conexion"); // Con una operación en curso, la página lo consulta al terminar.
    }

    /// <summary>La ventana ya no se ve: la vista previa deja de escuchar y de mirar la pantalla. La luz en vivo sigue.</summary>
    public void Hidden() => _preview.Close();

    /// <summary>Devuelve la luz que había antes de la luz en vivo. Tarda menos de un segundo.</summary>
    public void Shutdown()
    {
        _preview.Close();
        Native.ShutdownBlockReasonCreate(_window.Handle, "Se está devolviendo la luz del teclado.");
        _lighting.Shutdown();
        Native.ShutdownBlockReasonDestroy(_window.Handle);
    }

    /// <summary>Devuelve verdadero si hay que esperar a que la página pregunte por los cambios.</summary>
    public bool AskBeforeClosing()
    {
        if (!_dirty) return false;
        // Un doble clic en la X no cuenta como segundo intento.
        if (_askedAt is { } asked) return Environment.TickCount64 - asked < 3000;
        _askedAt = Environment.TickCount64;
        Notify("cerrar");
        return true;
    }

    public async void Receive(string text)
    {
        var id = 0;
        try
        {
            if (text.Length > MaxMessage) return;
            using var message = JsonDocument.Parse(text);
            var root = message.RootElement;
            id = root.GetProperty("id").GetInt32();
            var result = await RunAsync(root.GetProperty("op").GetString()!, root.GetProperty("datos").Clone());
            _post(JsonSerializer.Serialize(new { id, ok = true, datos = result }, Json));
        }
        catch (Exception e) when (e is KeyboardException or IOException or InvalidDataException or UnauthorizedAccessException or OperationCanceledException)
        {
            _post(JsonSerializer.Serialize(new { id, ok = false, error = Explain(e) }, Json));
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
        {
            _post(JsonSerializer.Serialize(new { id, ok = false, error = "La operación no es válida. No se cambió nada." }, Json));
        }
    }

    static string Explain(Exception e) => e switch
    {
        KeyboardException or InvalidDataException => e.Message,
        OperationCanceledException => "Operación cancelada.",
        UnauthorizedAccessException => "Windows no permitió acceder al archivo. Comprueba los permisos de la carpeta.",
        _ => "No se pudo completar la operación con el archivo: " + e.Message,
    };

    async Task<object?> RunAsync(string operation, JsonElement data)
    {
        string Text(string name) => data.GetProperty(name).GetString() ?? throw new FormatException();
        int FirstKey() => data.GetProperty("primera").GetInt32() is >= 0 and < Programs.Max and var key ? key : throw new FormatException();
        switch (operation)
        {
            case "inicio":
                _preview.Close();
                var damaged = new List<string>();
                var designs = _designs.List(damaged);
                return new
                {
                    simulador = _options.Simulated,
                    version = Application.ProductVersion,
                    perfiles = designs.Select(d => new { nombre = d.Name, texto = d.Text }),
                    danados = damaged,
                    ultimo = Settings.Current.LastDesign,
                    guiaVista = Settings.Current.BrowserGuideSeen,
                    pagina = Settings.Current.Page,
                };
            case "perfil.guardar":
                _designs.Save(Text("nombre"), Text("texto"), data.GetProperty("reemplazar").GetBoolean());
                return null;
            case "perfil.renombrar":
                _designs.Rename(Text("de"), Text("a"));
                return null;
            case "perfil.borrar":
                _designs.Delete(Text("nombre"));
                return null;
            case "ajustes.ultimo":
                var last = Text("nombre");
                if (last.Length > 60) throw new FormatException();
                Settings.Update(s => s with { LastDesign = last });
                return null;
            case "ajustes.guia":
                Settings.Update(s => s with { BrowserGuideSeen = true });
                return null;
            case "ajustes.pagina":
                var page = Text("texto");
                if (page.Length > MaxPage) throw new FormatException();
                Settings.Update(s => s with { Page = page });
                return null;
            case "archivo.importar":
                return Import();
            case "archivo.exportar":
                return Export(Text("nombre"), Text("texto"));
            case "carpeta.abrir":
                Directory.CreateDirectory(_options.DataFolder);
                Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { _options.DataFolder } })?.Dispose();
                return null;

            case "teclado.consultar":
                return Describe(await KeyboardAsync(_lighting.Query));
            case "teclado.efecto":
                var color = data.GetProperty("color") is { ValueKind: not JsonValueKind.Null } chosen ? Bytes(Rgb(chosen)) : null;
                var effect = Effect.Mode(data.GetProperty("id").GetInt32(), data.GetProperty("velocidad").GetInt32(), data.GetProperty("brillo").GetInt32(),
                    data.GetProperty("opcion").GetInt32(), color);
                return Describe(await KeyboardAsync(() => _lighting.Show(effect)));
            case "teclado.mostrar":
                var shown = Protocol.PictureMode(data.GetProperty("patron").GetInt32());
                return Describe(await KeyboardAsync(() => _lighting.Show(shown)));
            case "teclado.preparar":
                var restore = data.GetProperty("restaurar").GetBoolean();
                var (status, plan) = await KeyboardAsync(() => _lighting.Prepare(restore));
                return new { estado = Describe(status), permiso = plan?.Id };
            case "teclado.cancelar":
                await KeyboardAsync(() => { _lighting.Discard(); return 0; });
                return null;
            case "teclado.guardar":
                var (permit, slot) = (data.GetProperty("permiso").GetGuid(), data.GetProperty("patron").GetInt32());
                var picture = KeyColors.ToPicture(data.GetProperty("colores").GetBytesFromBase64());
                return await ConfirmAsync(report => _lighting.Save(permit, slot, picture, report));
            case "teclado.restaurar":
                var (id, keepMode) = (data.GetProperty("permiso").GetGuid(), data.GetProperty("conservarModo").GetBoolean());
                return await ConfirmAsync(report => _lighting.Restore(id, keepMode, report));
            case "respaldo.importar":
                var backup = Backup.Parse(Text("texto"));
                _backups.Import(backup);
                return new { perfil = backup.Profile };

            case "vivo.empezar":
                var source = Source(data);
                _preview.Close(); // Windows solo deja copiar la pantalla una vez por aplicación.
                // Si ya hay luz en vivo cambia lo que se dibuja, sin escribir nada en el teclado.
                var begun = Describe(await KeyboardAsync(() => _lighting.SwapLive(source) ? _lighting.Query() : _lighting.StartLive(source)));
                Listen();
                return begun;
            case "vivo.cambiar":
                Adjust(_lighting.LiveSource, data);
                Listen();
                return null;
            case "vivo.detener":
                return Describe(await KeyboardAsync(_lighting.StopLive));

            case "teclas.consultar":
                return Describe(await KeyboardAsync(_lighting.QueryKeys));
            case "teclas.ajustar":
                var settings = Keys(data, 8, v => new KeySetting(v[0], v[1], v[2] != 0, v[3], v[4], v[5], v[6], v[7] < 0 ? null : v[7]));
                return await SaveKeysAsync(() => _lighting.ChangeKeys(settings));
            case "teclas.asignar":
                // Lo que hace, lo que hace al tocarla, la función y el tiempo.
                var duties = Keys(data, 10, v =>
                {
                    byte[] Four(int from) => [.. v[from..(from + 4)].Select(b => checked((byte)b))];
                    var tap = Four(4);
                    return new KeyDuty(Four(0), (KeyRole)checked((byte)v[8]), (KeyRole)v[8] == KeyRole.TapHold || tap.Any(b => b != 0) ? tap : null, v[9]);
                });
                if (duties.Any(d => !d.Value.IsOffered(d.Key))) throw new FormatException();
                return await SaveKeysAsync(() => _lighting.ChangeActions(duties));
            case "teclas.fn":
                var functions = Keys(data, 4, v => v.Select(b => checked((byte)b)).ToArray());
                return await SaveKeysAsync(() => _lighting.ChangeFn(functions));
            case "teclas.restaurar":
                return await SaveKeysAsync(Text("que") switch
                {
                    "ajustes" => _lighting.RestoreKeys, "acciones" => _lighting.RestoreActions, "fn" => _lighting.RestoreFn, _ => throw new FormatException(),
                });
            case "teclado.frecuencia":
                var rate = Protocol.Rates.ToList().IndexOf(data.GetProperty("veces").GetInt32());
                return await SaveKeysAsync(() => _lighting.ChangeRate(rate));
            case "teclado.perfil":
                var profile = data.GetProperty("perfil").GetInt32();
                return Describe(await KeyboardAsync(() => _lighting.ChangeProfile(profile)));

            case "macros.consultar":
                return Describe(await KeyboardAsync(_lighting.QueryMacros));
            case "macros.guardar":
                var macros = data.GetProperty("macros").EnumerateObject().ToDictionary(p => int.Parse(p.Name, CultureInfo.InvariantCulture), p => ReadMacro(p.Value));
                return await SaveMacrosAsync(() => _lighting.ChangeMacros(macros));
            case "macros.restaurar":
                return await SaveMacrosAsync(_lighting.RestoreMacros);

            case "windows.escritura":
                return new { idioma = InputLanguage.CurrentInputLanguage.LayoutName, signos = TypingLayout.Read() };

            case "programas.lista":
                return (await _programs.ListAsync()).Select(Describe);
            case "programas.instalados":
                return (await Programs.InstalledAsync()).Select(p => new { nombre = p.Name, id = p.Id });
            case "programas.agregar":
                return Describe(await _programs.AddInstalledAsync(Text("id"), FirstKey()));
            case "programas.buscar":
                var from = FirstKey();
                return PickProgram() is { } file ? Describe(await _programs.AddFileAsync(file, from)) : null;
            case "programas.quitar":
                _programs.Remove(Text("nombre"));
                return null;

            case "vista.fotograma":
                var (turn, busy) = (_preview.Turn, Busy);
                return await Task.Run(() => Frame(data, turn, busy));
            case "vista.movimientos":
                var look = Motion(data);
                return await Task.Run(() => Enum.GetValues<MotionStyle>().Select(style => Sample(look with { Style = style })).ToArray());
            case "vista.tecla":
                _presses.Tap(data.GetProperty("tecla").GetInt32());
                return null;
            case "vista.cerrar":
                await Task.Run(_preview.Close); // Si aún se está abriendo el sonido o la pantalla, la ventana no espera.
                return null;
            case "pantalla.lista":
                return await Task.Run(() => ScreenCapture.All().Select(s => new { id = s.Id, ancho = s.Width, alto = s.Height, principal = s.Main }).ToArray());

            case "ventana.cambios":
                _dirty = data.GetProperty("pendientes").GetBoolean();
                return null;
            case "ventana.preguntando":
                _askedAt = null;
                return null;
            case "ventana.cerrar":
                _window.BeginInvoke(_window.CloseNow);
                return null;
            default:
                throw new FormatException();
        }
    }

    async Task<T> KeyboardAsync<T>(Func<T> action)
    {
        _running++;
        try { return await Task.Run(action); }
        finally { _running--; }
    }

    async Task<object> ConfirmAsync(Func<Action<Progress>, KeyboardStatus> action)
    {
        var progress = new Progress<Progress>(p => Notify("progreso", new { paso = p.Step, total = p.Total, texto = p.Text }));
        Native.ShutdownBlockReasonCreate(_window.Handle, "Se está guardando la iluminación del teclado.");
        try { return Describe(await KeyboardAsync(() => action(((IProgress<Progress>)progress).Report))); }
        finally { Native.ShutdownBlockReasonDestroy(_window.Handle); }
    }

    async Task<T> SavingAsync<T>(Func<T> action)
    {
        Native.ShutdownBlockReasonCreate(_window.Handle, "Se están guardando las teclas.");
        try { return await KeyboardAsync(action); }
        finally { Native.ShutdownBlockReasonDestroy(_window.Handle); }
    }

    async Task<object> SaveKeysAsync(Func<KeysStatus> action) => Describe(await SavingAsync(action));
    async Task<object> SaveMacrosAsync(Func<MacrosStatus> action) => Describe(await SavingAsync(action));

    /// <summary>Las veces y los pasos, cada uno con su código, si se pulsa y la espera. Null la vacía.</summary>
    static Macro? ReadMacro(JsonElement data) => data.ValueKind == JsonValueKind.Null ? null : new(data.GetProperty("veces").GetInt32(),
        [.. data.GetProperty("pasos").EnumerateArray().Select(s => s.GetArrayLength() == 3 ? new MacroStep(checked((byte)s[0].GetInt32()), s[1].GetInt32() != 0, s[2].GetInt32()) : throw new FormatException())]);

    /// <summary>Un valor por tecla: su posición y una lista corta de números.</summary>
    static Dictionary<int, T> Keys<T>(JsonElement data, int count, Func<int[], T> read)
    {
        var keys = data.GetProperty("teclas").EnumerateObject().ToDictionary(p => int.Parse(p.Name, CultureInfo.InvariantCulture),
            p => p.Value.EnumerateArray().Select(v => v.GetInt32()).ToArray());
        if (keys.Count is 0 or > KeyColors.KeyCount || !keys.Keys.All(Protocol.KeySlots.Contains) || keys.Values.Any(v => v.Length != count)) throw new FormatException();
        return keys.ToDictionary(k => k.Key, k => read(k.Value));
    }

    static object Describe(KeysStatus s)
    {
        static Dictionary<int, int[]> Each(Func<int, int[]> read) => Protocol.KeySlots.ToDictionary(slot => slot, read);
        return new
        {
            conexion = s.Connection, perfil = s.Profile, problema = s.Problem, sinVerificar = s.Unverified,
            ajustes = s.Table is not { } table ? null : Each(slot =>
            {
                var k = table.At(slot);
                return [k.Press, k.Release, k.Rapid ? 1 : 0, k.RapidPress, k.RapidRelease, k.TopDeadZone, k.BottomDeadZone, k.Partner ?? -1];
            }),
            acciones = s.Actions is not { } actions ? null : Each(slot =>
            {
                var both = actions.RoleAt(slot) == KeyRole.TapHold;
                return [.. Numbers([.. actions.At(slot), .. both ? actions.At(slot, 1) : new byte[4]])!, (int)actions.RoleAt(slot), both ? actions.HoldTimeAt(slot) : 0];
            }),
            fabrica = Each(slot => Numbers(KeyActions.Factory(slot))!),
            fn = s.Fn is not { } fn ? null : Each(slot => Numbers([.. fn.At(slot)])!), fabricaFn = Each(slot => Numbers(FnKeys.Factory(slot))!),
            frecuencia = s.Rate is { } rate ? Protocol.Rates[rate] : (int?)null, frecuenciaAntes = s.RateBackup is { } first ? Protocol.Rates[first.Before[0]] : (int?)null,
            respaldoAjustes = s.Backup?.Created, respaldoAcciones = s.ActionBackup?.Created, respaldoFn = s.FnBackup?.Created,
        };
    }

    static object Describe(ProgramShortcut p) => new { nombre = p.Name, tecla = p.Key };

    static object Describe(MacrosStatus s) => new
    {
        conexion = s.Connection, problema = s.Problem, sinVerificar = s.Unverified, respaldo = s.Backup?.Created,
        macros = s.Macros?.Select(data => Macro.Parse(data) is { } macro
            ? new { veces = macro.Repeat, pasos = macro.Steps.Select(p => new[] { p.Code, p.Down ? 1 : 0, p.Delay }), ajena = false }
            : Macro.IsEmpty(data) ? null : new { veces = 1, pasos = Enumerable.Empty<int[]>(), ajena = true }),
    };

    static object Describe(KeyboardStatus s) => new
    {
        conexion = s.Connection, luz = s.Lighting, puedeEscribir = s.CanWrite, puedeRestaurar = s.CanRestore,
        perfil = s.Profile, modo = Numbers(s.Mode), vivo = s.Live, problema = s.Problem,
        imagenes = s.Pictures?.Select(p => KeyColors.FromPicture(p)),
        respaldo = s.Backup is null ? null : new
        {
            perfil = s.Backup.Profile, modo = Numbers(s.Backup.Mode), fecha = s.Backup.Created,
            patrones = s.Backup.Pictures.Select(p => new { patron = p.Slot, antes = KeyColors.FromPicture(p.Before) }),
        },
    };

    static int[]? Numbers(byte[]? mode) => mode is null ? null : [.. mode.Select(b => (int)b)];

    static int Rgb(JsonElement color) => color.GetString() is ['#', .. { Length: 6 } digits]
        ? int.Parse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture) : throw new FormatException();

    static byte[] Bytes(int rgb) => [(byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb];

    // Música, pantalla y movimiento.

    ILiveSource Source(JsonElement data, bool example = false) => data.GetProperty("tipo").GetString() switch
    {
        "musica" => new MusicSource(Music(data), example: example),
        "pantalla" => new ScreenSource(Screen(data)),
        "movimiento" => new MotionSource(Motion(data), _presses, example),
        _ => throw new FormatException(),
    };

    static MusicOptions Music(JsonElement data) => new(
        data.GetProperty("estilo").GetString() switch
        {
            "barras" => MusicStyle.Bars, "espejo" => MusicStyle.Mirror, "filas" => MusicStyle.Rows, "golpe" => MusicStyle.Beat,
            "montana" => MusicStyle.Mountain, "eco" => MusicStyle.Echo, "medidor" => MusicStyle.Meter, "colores" => MusicStyle.Colors,
            "valle" => MusicStyle.Valley, "picos" => MusicStyle.Peaks, "apagon" => MusicStyle.Carve, "chispas" => MusicStyle.Sparks,
            "oleada" => MusicStyle.Swell, "fiesta" => MusicStyle.Party, "rombo" => MusicStyle.Gem, "tono" => MusicStyle.Tone, "suave" => MusicStyle.Drift,
            _ => throw new FormatException(),
        },
        data.GetProperty("color") is { ValueKind: not JsonValueKind.Null } color ? Bytes(Rgb(color)) : null,
        data.GetProperty("sensibilidad").GetDouble(), data.GetProperty("brillo").GetInt32(), data.GetProperty("wasd").GetBoolean(),
        data.GetProperty("paleta") is { ValueKind: not JsonValueKind.Null } palette ? [.. palette.EnumerateArray().Take(5).Select(c => Bytes(Rgb(c)))] : null);

    static ScreenOptions Screen(JsonElement data) => new(
        data.GetProperty("estilo").GetString() switch { "destaca" => ScreenStyle.Standout, "promedio" => ScreenStyle.Average, _ => throw new FormatException() },
        data.GetProperty("pantalla").GetString(),
        data.GetProperty("viveza").GetDouble(), data.GetProperty("suavidad").GetDouble(), data.GetProperty("brillo").GetDouble());

    static readonly string[] MotionNames =
    [
        "mezcla", "respirar", "latido", "alarma", "brasas", "tormenta", "amanecer", "aurora", "disco", "energia", "colores", "viento",
        "ola", "llamas", "escaner", "gotas", "marea", "domino", "colinas", "fuente", "pulso", "horda", "ciudad", "bloques",
        "hueco", "saltos", "onda", "estela", "huella", "gemelos",
        "cortina", "rombo", "reloj", "tambor", "ojo", "ascensor", "explosion", "carrera", "escalera", "carga", "cremallera", "combo", "municion",
    ];

    static MotionOptions Motion(JsonElement data) => new(
        Array.IndexOf(MotionNames, data.GetProperty("estilo").GetString()) is >= 0 and var style ? (MotionStyle)style : throw new FormatException(),
        data.GetProperty("colores") is { ValueKind: not JsonValueKind.Null } colors
            ? [.. colors.EnumerateArray().Take(MotionSource.MostColors + 1).Select(c => Bytes(Rgb(c))).Select(c => new Vector3(c[0], c[1], c[2]) / 255)] : null,
        data.GetProperty("velocidad").GetInt32(), data.GetProperty("brillo").GetInt32(), data.GetProperty("wasd").GetBoolean());

    /// <summary>Un movimiento en quieto: cómo se ve el teclado en un momento y, si todo cambia a la vez, los colores por los que pasa.</summary>
    static object Sample(MotionOptions options)
    {
        const int Steps = 64;
        using var source = new MotionSource(options);
        byte[] Paint(double time)
        {
            var colors = new byte[KeyColors.Length];
            LivePicture.Paint(source.Mode, MotionSource.Still(options, time), time, colors);
            return colors;
        }
        return new
        {
            id = MotionNames[(int)options.Style], colores = Paint(options.Style switch { MotionStyle.Diamond => .7, MotionStyle.Domino => 3.1, MotionStyle.Drum => .22, MotionStyle.Tide => 2.4, MotionStyle.Stairs => 1.5, MotionStyle.Horde => 2.9, MotionStyle.Blocks => 2.6, MotionStyle.Loader => 2.6, MotionStyle.Pulse => 1.5, MotionStyle.Zipper => .6, MotionStyle.Lift => .7, _ => 1 }),
            tira = MotionSource.IsFigure(options.Style) ? null
                : Enumerable.Range(0, Steps).SelectMany(n => Paint(MotionSource.Cycle(options) * n / Steps)[..3]).ToArray(),
        };
    }

    /// <summary>Cambia las opciones de lo que ya se está siguiendo, sin volver a abrir el sonido ni la pantalla. Nunca empieza la luz en vivo.</summary>
    static bool Adjust(ILiveSource? source, JsonElement data)
    {
        switch (source, data.GetProperty("tipo").GetString())
        {
            case (MusicSource music, "musica"): music.Options = Music(data); return true;
            case (ScreenSource screen, "pantalla"): screen.Options = Screen(data); return true;
            case (MotionSource motion, "movimiento"): motion.Options = Motion(data); return true;
            default: return false;
        }
    }

    sealed record Drawing(byte[]? Colores, string? Problema = null, bool Silencio = false);

    /// <param name="turn">El turno de la vista previa al pedirlo: si se cerró después, no se vuelve a abrir.</param>
    /// <param name="busy">Se está empezando o deteniendo la luz en vivo. Mientras tanto no se abre nada.</param>
    Drawing Frame(JsonElement data, int turn, bool busy)
    {
        var colors = new byte[KeyColors.Length];
        var live = _lighting.LiveSource;
        if ((live, data.GetProperty("tipo").GetString()) is (MusicSource, "musica") or (ScreenSource, "pantalla") or (MotionSource, "movimiento"))
            return _lighting.TryGetLive(colors, out var problem) ? new(colors, problem, live is MusicSource { Quiet: true }) : new(null);
        return busy ? new(null) : _preview.Render(turn, source => Adjust(source, data), () => Source(data, example: true), colors);
    }

    /// <summary>El dibujo de música, pantalla o movimiento en la ventana, cuando el teclado muestra otra cosa.</summary>
    sealed class Preview
    {
        readonly Lock _gate = new();
        readonly Stopwatch _clock = Stopwatch.StartNew();
        ILiveSource? _source;

        /// <summary>Cambia cada vez que se cierra.</summary>
        public int Turn { get; private set; }

        public Drawing Render(int turn, Func<ILiveSource?, bool> adjust, Func<ILiveSource> create, byte[] colors)
        {
            lock (_gate)
            {
                if (turn != Turn) return new(null);
                if (!adjust(_source))
                {
                    _source?.Dispose();
                    _source = null;
                    _source = create();
                }
                var seconds = _clock.Elapsed.TotalSeconds;
                LivePicture.Paint(_source!.Mode, _source.Next(seconds), seconds, colors);
                return new(colors, _source.Problem, _source is MusicSource { Quiet: true });
            }
        }

        public void Close()
        {
            lock (_gate)
            {
                Turn++;
                _source?.Dispose();
                _source = null;
            }
        }
    }

    string? PickProgram()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Elige el programa que quieres abrir", Filter = "Programas y accesos directos|*.exe;*.lnk;*.url|Todos los archivos|*.*", DereferenceLinks = false,
        };
        return dialog.ShowDialog(_window) == DialogResult.OK ? dialog.FileName : null;
    }

    object[] Import()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Importar diseños o un respaldo de iluminación", Filter = "Diseños y respaldos EITO (*.json)|*.json", Multiselect = true,
        };
        if (dialog.ShowDialog(_window) != DialogResult.OK) return [];
        return [.. dialog.FileNames.Take(50).Select(path =>
        {
            var name = Path.GetFileNameWithoutExtension(path);
            try
            {
                return new { nombre = name, texto = new FileInfo(path).Length <= MaxImport ? File.ReadAllText(path) : null };
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new { nombre = name, texto = (string?)null }; }
        })];
    }

    object? Export(string name, string text)
    {
        DesignStore.Validate(text);
        using var dialog = new SaveFileDialog
        {
            Title = "Exportar diseño", Filter = "Diseño EITO (*.json)|*.json", DefaultExt = "json", AddExtension = true,
            FileName = "EITO-" + string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c)),
        };
        if (dialog.ShowDialog(_window) != DialogResult.OK) return null;
        AtomicFile.WriteText(dialog.FileName, text);
        return Path.GetFileName(dialog.FileName);
    }
}
