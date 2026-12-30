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
}

/// <param name="Color">Cantidad de luz roja, verde y azul, o null para arcoíris.</param>
/// <param name="Sensitivity">1 es lo normal.</param>
/// <param name="Brightness">De 1 a 4, los niveles del teclado.</param>
public sealed record MusicOptions(MusicStyle Style, byte[]? Color, double Sensitivity, int Brightness);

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
    double _last = -1, _retry, _heard;

    public MusicSource(MusicOptions options, Func<IAudioInput>? open = null, bool example = false) =>
        (_scene, _open, _example) = (Check(options), open ?? (() => new SystemAudio()), example);

    /// <summary>Se puede cambiar desde otro hilo mientras suena, sin dejar de escuchar.</summary>
    public MusicOptions Options { get => _scene.Options; set => _scene = Check(value); }
    public byte[] Mode => _scene.Mode;

    static Scene Check(MusicOptions options)
    {
        if (!Enum.IsDefined(options.Style) || options.Sensitivity is not (>= .25 and <= 4) || options.Brightness is < 1 or > 4)
            throw new ArgumentException("Opciones de música incorrectas.");
        var layout = options.Style switch { MusicStyle.Bars => 0, MusicStyle.Rows => 2, _ => 1 };
        return new(options, Protocol.MusicMode(layout, options.Brightness, options.Color));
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
        Array.Clear(_bands);
        if (analyzer is not null) Fill(analyzer, _scene.Options);
        return Protocol.Bands(_bands);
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

    void Fill(MusicAnalyzer analyzer, MusicOptions options)
    {
        int Steps(double level, int most) => (int)Math.Round(Math.Min(1, level * options.Sensitivity * Gain) * most);
        if (options.Style == MusicStyle.Bars)
        {
            for (var band = 0; band < _bands.Length; band++) _bands[band] = (byte)Steps(analyzer.Levels[band], Protocol.BandMax);
            return;
        }
        // En los demás, el largo de cada fila es la suma de dos alturas seguidas. Cada fila sigue unos tonos, con los graves abajo.
        var most = options.Style == MusicStyle.Rows ? LongestRow : HalfRow;
        for (var row = 0; row < KeyMap.Rows; row++)
        {
            var fromBottom = KeyMap.Rows - 1 - row;
            var level = Math.Max(analyzer.Pulse, .35 * analyzer.Volume);
            if (options.Style != MusicStyle.Beat)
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
