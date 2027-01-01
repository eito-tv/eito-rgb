namespace EitoRgb.Core;

public enum MusicStyle
{
    /// <summary>Columnas que suben desde abajo, de graves a agudos.</summary>
    Bars,
    /// <summary>Cada fila se abre desde el centro hacia los dos lados.</summary>
    Mirror,
    /// <summary>Cada fila se llena de izquierda a derecha.</summary>
    Rows,
    /// <summary>Todo el teclado se abre desde el centro con cada golpe.</summary>
    Beat,
    /// <summary>Columnas iguales a los dos lados: los graves en el centro y los agudos en las puntas.</summary>
    Mountain,
    /// <summary>El sonido sale del centro y viaja hacia los lados.</summary>
    Echo,
    /// <summary>Todas las filas a la vez, de izquierda a derecha, según el volumen.</summary>
    Meter,
    /// <summary>Todo el teclado cambia de color con cada golpe y brilla con el volumen.</summary>
    Colors,
    /// <summary>Al revés que la montaña: los graves en las puntas y los agudos en el centro.</summary>
    Valley,
    /// <summary>Barras que suben de golpe y bajan despacio.</summary>
    Peaks,
    /// <summary>Todo encendido: el sonido apaga desde arriba.</summary>
    Carve,
    /// <summary>Cada golpe lanza unas columnas al azar.</summary>
    Sparks,
    /// <summary>Una ola que cruza el teclado y crece con el volumen.</summary>
    Swell,
    /// <summary>Cambia de dibujo cada ocho golpes.</summary>
    Party,
    /// <summary>Un rombo que crece desde el centro con el volumen.</summary>
    Gem,
    /// <summary>Todo el teclado toma un color según el tono: rojo en los graves, violeta en los agudos.</summary>
    Tone,
    /// <summary>Los colores pasan sin prisa y brillan con la música.</summary>
    Drift,
}

/// <param name="Color">Cantidad de luz roja, verde y azul, o null para arcoíris.</param>
/// <param name="Sensitivity">1 es lo normal.</param>
/// <param name="Brightness">De 1 a 4, los niveles del teclado.</param>
/// <param name="Palette">De 2 a 4 colores, en cantidad de luz, para los estilos en que todo el teclado tiene el mismo. Manda sobre Color.</param>
/// <param name="Wasd">W, A, S y D no se apagan nunca. Solo en los estilos por columnas o que se llenan desde la izquierda.</param>
public sealed record MusicOptions(MusicStyle Style, byte[]? Color, double Sensitivity, int Brightness, bool Wasd = false, byte[][]? Palette = null);

/// <summary>
/// El teclado sigue la música que suena en el PC con el modo de música del propio teclado: aquí se calculan
/// 16 alturas de 0 a 6 y él dibuja las barras.
/// </summary>
/// <param name="open">Abre el sonido. Se repite si cambia la salida, por ejemplo al conectar unos audífonos.</param>
/// <param name="example">En la vista previa, un ritmo de ejemplo cuando no suena nada.</param>
public sealed class MusicSource : ILiveSource
{
    const double RetryPeriod = 1;
    /// <summary>Con la sensibilidad normal, un golpe fuerte llega hasta arriba.</summary>
    const double Gain = 1.2;
    /// <summary>Hasta dónde llega una fila entera: a cada lado desde el centro y, con dos alturas de 6, desde la izquierda.</summary>
    const int HalfRow = 8, LongestRow = 2 * Protocol.BandMax;

    sealed record Scene(MusicOptions Options, byte[] Mode);

    readonly Func<IAudioInput> _open;
    readonly bool _example;
    readonly byte[] _bands = new byte[Protocol.BandCount];
    volatile Scene _scene;
    IAudioInput? _input;
    MusicAnalyzer? _analyzer;
    MusicAnalyzer? _exampleAnalyzer;
    readonly double[] _past = new double[Protocol.BandCount / 2];
    double _last = -1, _retry, _heard, _moved, _glow, _turned = double.NegativeInfinity;
    readonly double[] _held = new double[Protocol.BandCount];
    double _tone, _drift;
    int _beats, _turn;

    /// <summary>Los colores por los que pasa el estilo que cambia con cada golpe, en cantidad de luz.</summary>
    static readonly byte[][] Turns = [[255, 0, 0], [255, 90, 0], [255, 200, 0], [0, 255, 0], [0, 255, 255], [0, 0, 255], [200, 0, 255], [255, 0, 90]];
    /// <summary>Como mucho, tres cambios por segundo en todo el teclado.</summary>
    const double TurnPause = .36;

    public MusicSource(MusicOptions options, Func<IAudioInput>? open = null, bool example = false) =>
        (_scene, _open, _example) = (Check(options), open ?? (() => new SystemAudio()), example);

    /// <summary>Se puede cambiar desde otro hilo mientras suena, sin dejar de escuchar.</summary>
    public MusicOptions Options { get => _scene.Options; set => _scene = Check(value); }
    public byte[] Mode => _scene.Mode;

    static bool OneColor(MusicStyle style) => style is MusicStyle.Colors or MusicStyle.Tone or MusicStyle.Drift;
    static int Layout(MusicStyle style) => style switch { MusicStyle.Rows or MusicStyle.Meter => 2, MusicStyle.Mirror or MusicStyle.Beat or MusicStyle.Gem => 1, _ => 0 };

    static Scene Check(MusicOptions options)
    {
        if (!Enum.IsDefined(options.Style) || options.Sensitivity is not (>= .25 and <= 4) || options.Brightness is < 1 or > 4 || options.Palette is { Length: < 2 or > 4 })
            throw new ArgumentException("Opciones de música incorrectas.");
        return new(options, OneColor(options.Style) ? Protocol.ScreenMode : Protocol.MusicMode(Layout(options.Style), options.Brightness, options.Color));
    }

    public string? Problem { get; private set; }
    /// <summary>No suena nada en el PC.</summary>
    public bool Quiet => _analyzer is not { } heard || heard.Quiet > 1.5;

    public byte[] Next(double seconds)
    {
        var elapsed = _last < 0 ? 1.0 / 50 : seconds - _last;
        _last = seconds;
        Listen(seconds, elapsed);
        var analyzer = _analyzer;
        if (_example && Quiet)
        {
            _exampleAnalyzer ??= new(ExampleRhythm.SampleRate);
            _exampleAnalyzer.Add(ExampleRhythm.Between(seconds - Math.Clamp(elapsed, 0, .25), seconds));
            _exampleAnalyzer.Update(elapsed);
            analyzer = _exampleAnalyzer;
        }
        var options = _scene.Options;
        if (OneColor(options.Style)) return ColorOf(analyzer, options, seconds, elapsed);
        Array.Clear(_bands);
        if (options.Style == MusicStyle.Echo) Remember(analyzer, options, elapsed);
        if (analyzer is not null)
        {
            if (options.Style is MusicStyle.Peaks or MusicStyle.Sparks) Hold(analyzer, options, elapsed);
            Fill(analyzer, options, seconds);
            if (options.Wasd && !(analyzer.Quiet > 1.5)) Protocol.KeepWasd(_bands, Layout(options.Style));
        }
        return Protocol.Bands(_bands);
    }

    /// <summary>Cuánto suena ahora. Los golpes llegan hasta arriba y una nota seguida se queda a medias.</summary>
    static double Loudness(MusicAnalyzer analyzer) => Math.Max(analyzer.Pulse, 1.2 * analyzer.Volume);

    byte[] ColorOf(MusicAnalyzer? analyzer, MusicOptions options, double seconds, double elapsed)
    {
        if (analyzer is null) return Protocol.ScreenColor(0, 0, 0);
        if (analyzer.Beats != _beats && seconds - _turned >= TurnPause) (_turn, _turned) = (_turn + 1, seconds);
        _beats = analyzer.Beats;
        // La luz sube y baja despacio: el golpe se nota en el color, no en un destello.
        var level = Math.Min(1, Loudness(analyzer) * options.Sensitivity * Gain);
        _glow += (level - _glow) * Math.Min(1, elapsed / .25);
        var (turns, own) = (options.Palette ?? Turns, options.Palette is null ? options.Color : null);
        var color = own ?? turns[_turn % turns.Length];
        if (options.Style == MusicStyle.Drift && own is null) color = Between(turns, _drift += Math.Clamp(elapsed, 0, .25) * (.1 + .5 * _glow));
        if (options.Style == MusicStyle.Tone)
        {
            // El color va hacia el tono que más pesa, sin saltos.
            double sum = 0, weight = 0;
            for (var band = 0; band < MusicAnalyzer.BandCount; band++) (sum, weight) = (sum + band * analyzer.Levels[band], weight + analyzer.Levels[band]);
            if (weight > .05) _tone += (sum / weight / (MusicAnalyzer.BandCount - 1) - _tone) * Math.Min(1, elapsed / .35);
            // Del arcoíris no se usa el último, que vuelve al rojo.
            if (own is null) color = Between(turns, Math.Clamp(_tone, 0, 1) * (turns.Length - (options.Palette is null ? 2 : 1)));
        }
        var light = (.12 + .88 * _glow) * (own is null || options.Style != MusicStyle.Colors || _turn % 2 == 0 ? 1 : .45) * options.Brightness / Effect.MaxLevel * (analyzer.Quiet > 1.5 ? 0 : 1);
        return Protocol.ScreenColor((byte)(color[0] * light), (byte)(color[1] * light), (byte)(color[2] * light));
    }

    static byte[] Between(byte[][] colors, double place)
    {
        var (from, to) = (colors[(int)place % colors.Length], colors[((int)place + 1) % colors.Length]);
        return [.. from.Zip(to, (a, b) => (byte)double.Lerp(a, b, place % 1))];
    }

    /// <summary>Lo que sube de golpe y baja poco a poco.</summary>
    void Hold(MusicAnalyzer analyzer, MusicOptions options, double elapsed)
    {
        var sparks = options.Style == MusicStyle.Sparks;
        for (var n = 0; n < _held.Length; n++) _held[n] = Math.Max(sparks ? 0 : analyzer.Levels[n], _held[n] - elapsed / (sparks ? .5 : .9));
        if (sparks && analyzer.Beats != _beats)
            for (var n = 0; n < 5; n++) _held[(analyzer.Beats * 7 + n * 3 + n * n) % _held.Length] = 1;
        _beats = analyzer.Beats;
    }

    /// <summary>Lo que sonó hace poco, para que viaje hacia los lados.</summary>
    void Remember(MusicAnalyzer? analyzer, MusicOptions options, double elapsed)
    {
        const double Step = .05;
        for (_moved = Math.Min(_moved + elapsed, 4 * Step); _moved >= Step; _moved -= Step)
        {
            Array.Copy(_past, 0, _past, 1, _past.Length - 1);
            _past[0] = 0;
        }
        if (analyzer is not null) _past[0] = Math.Max(_past[0], Math.Min(1, Math.Max(analyzer.Pulse, .8 * analyzer.Volume) * options.Sensitivity * Gain));
    }

    void Listen(double seconds, double elapsed)
    {
        if (_input is null && seconds >= _retry)
        {
            _retry = seconds + RetryPeriod;
            try
            {
                _input = _open();
                _analyzer = new(_input.SampleRate);
                Problem = null;
            }
            catch (InvalidOperationException e) { Problem = e.Message; }
        }
        if (_input is null) return;
        try
        {
            var heard = false;
            _input.Read(samples => { _analyzer!.Add(samples); heard = true; });
            // Si nada suena, Windows no entrega ni siquiera silencio.
            if (heard) _heard = seconds;
            else if (seconds - _heard > .1) _analyzer!.Add(new float[Math.Min(4096, (int)(Math.Clamp(elapsed, 0, .25) * _input.SampleRate))]);
            _analyzer!.Update(elapsed);
        }
        catch (InvalidOperationException) { Close(); } // Se vuelve a abrir en el próximo intento.
    }

    void Fill(MusicAnalyzer analyzer, MusicOptions options, double seconds)
    {
        if (options.Style == MusicStyle.Party)
            options = options with { Style = (analyzer.Beats / 8 % 4) switch { 0 => MusicStyle.Bars, 1 => MusicStyle.Mountain, 2 => MusicStyle.Swell, _ => MusicStyle.Valley } };
        int Steps(double level, int most) => (int)Math.Round(Math.Clamp(level * options.Sensitivity * Gain, 0, 1) * most);
        if (options.Style == MusicStyle.Bars)
        {
            for (var band = 0; band < _bands.Length; band++) _bands[band] = (byte)Steps(analyzer.Levels[band], Protocol.BandMax);
            return;
        }
        if (options.Style is MusicStyle.Peaks or MusicStyle.Sparks or MusicStyle.Carve or MusicStyle.Swell)
        {
            var loud = Loudness(analyzer);
            for (var column = 0; column < _bands.Length; column++)
                _bands[column] = (byte)(options.Style switch
                {
                    MusicStyle.Peaks => Steps(_held[column], Protocol.BandMax),
                    MusicStyle.Sparks => (int)Math.Round(_held[column] * Protocol.BandMax),
                    MusicStyle.Carve => analyzer.Quiet > 1.5 ? 0 : Protocol.BandMax - Steps(analyzer.Levels[column], Protocol.BandMax),
                    _ => Steps(loud * (.55 - .45 * Math.Cos(2 * Math.PI * (seconds / 1.7 - column / 9.0))), Protocol.BandMax),
                });
            return;
        }
        if (options.Style is MusicStyle.Mountain or MusicStyle.Echo or MusicStyle.Valley)
        {
            for (var column = 0; column < _bands.Length; column++)
            {
                var side = column < 8 ? 7 - column : column - 8;
                if (options.Style == MusicStyle.Valley) side = 7 - side;
                _bands[column] = options.Style == MusicStyle.Echo ? (byte)Math.Round(_past[side] * (1 - side * .06) * Protocol.BandMax)
                    : (byte)Steps(Math.Max(analyzer.Levels[side * 2], analyzer.Levels[side * 2 + 1]), Protocol.BandMax);
            }
            return;
        }
        // En los demás, el largo de cada fila es la suma de dos alturas seguidas. Cada fila sigue unos tonos, con los graves abajo.
        var most = options.Style is MusicStyle.Rows or MusicStyle.Meter ? LongestRow : HalfRow;
        for (var row = 0; row < KeyMap.Rows; row++)
        {
            var fromBottom = KeyMap.Rows - 1 - row;
            var level = Math.Max(analyzer.Pulse, .35 * analyzer.Volume);
            if (options.Style == MusicStyle.Meter) level = Loudness(analyzer);
            else if (options.Style == MusicStyle.Gem) level = Loudness(analyzer) * 1.45 - Math.Abs(row - 2.5) * .2;
            else if (options.Style != MusicStyle.Beat)
            {
                level = 0;
                foreach (var tone in analyzer.Levels[(fromBottom * MusicAnalyzer.BandCount / KeyMap.Rows)..((fromBottom + 1) * MusicAnalyzer.BandCount / KeyMap.Rows)])
                    level = Math.Max(level, tone);
            }
            Protocol.SetRow(_bands, row, Steps(level, most));
        }
    }

    void Close()
    {
        _input?.Dispose();
        _input = null;
        _analyzer = null;
    }

    public void Dispose() => Close();
}

/// <summary>Un bombo, una caja y un platillo inventados, a 112 pulsos por minuto. Solo para la vista previa.</summary>
static class ExampleRhythm
{
    public const int SampleRate = 24000;
    const double Pulse = 60.0 / 112;

    public static float[] Between(double from, double to)
    {
        var first = (long)(from * SampleRate);
        var samples = new float[Math.Max(0, (long)(to * SampleRate) - first)];
        for (var n = 0; n < samples.Length; n++) samples[n] = At((first + n) / (double)SampleRate);
        return samples;
    }

    static float At(double time)
    {
        double Since(double every, double offset) => (time / Pulse - offset) % every * Pulse;
        double kick = Since(1, 0), snare = Since(2, 1), hat = Since(.5, 0), chord = time * .25;
        var noise = Math.Sin(time * 51787) * Math.Sin(time * 31337) * Math.Cos(time * 77041);
        var note = 220 * Math.Pow(2, new[] { 0, 3, 7, 10 }[(int)(chord % 1 * 4)] / 12.0);
        var sum = .8 * Math.Sin(2 * Math.PI * 58 * kick) * Math.Exp(-kick * 11)
            + .35 * noise * Math.Exp(-Math.Abs(snare) * 16)
            + .12 * noise * Math.Exp(-hat * 45)
            + .1 * (Math.Sin(2 * Math.PI * note * time) + .6 * Math.Sin(4 * Math.PI * note * time) + .4 * Math.Sin(8 * Math.PI * note * time));
        return (float)(sum * .6);
    }
}
