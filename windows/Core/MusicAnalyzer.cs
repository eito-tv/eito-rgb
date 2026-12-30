namespace EitoRgb.Core;

/// <summary>
/// Convierte el sonido en 16 alturas, de graves a agudos, y en golpes de ritmo. Se ajusta solo al volumen:
/// una canción suave se mueve igual que una fuerte.
/// </summary>
public sealed class MusicAnalyzer
{
    public const int BandCount = 16;
    const double Lowest = 40, Highest = 14000;
    /// <summary>Decibelios entre una altura vacía y una llena, y por debajo de los cuales es silencio.</summary>
    const double Range = 32, Silence = -65;

    readonly int _size;
    readonly float[] _recent, _window, _real, _imaginary;
    readonly int[] _edges = new int[BandCount + 1];
    readonly double[] _levels = new double[BandCount], _raw = new double[BandCount];
    int _at;
    double _peak = Silence, _flux, _time, _lastBeat = -1;

    public MusicAnalyzer(int sampleRate)
    {
        // Unos 43 ms de sonido: suficiente para distinguir los graves sin que el teclado vaya tarde.
        _size = 1024;
        while (_size < sampleRate / 24) _size *= 2;
        (_recent, _real, _imaginary) = (new float[_size], new float[_size], new float[_size]);
        _window = [.. Enumerable.Range(0, _size).Select(n => (float)(.5 - .5 * Math.Cos(2 * Math.PI * n / _size)))];
        for (var band = 0; band <= BandCount; band++)
            _edges[band] = Math.Clamp((int)Math.Round(Lowest * Math.Pow(Highest / Lowest, band / (double)BandCount) * _size / sampleRate),
                band == 0 ? 1 : _edges[band - 1] + 1, _size / 2 - BandCount + band);
    }

    /// <summary>De 0 a 1, con subida rápida y bajada suave.</summary>
    public ReadOnlySpan<double> Levels => _levels;
    /// <summary>Volumen general de 0 a 1.</summary>
    public double Volume { get; private set; }
    /// <summary>Vale 1 en cada golpe y baja hasta 0 en menos de medio segundo.</summary>
    public double Pulse { get; private set; }
    public int Beats { get; private set; }
    /// <summary>Segundos seguidos sin sonido. Al abrir se da por hecho que ya llevaba uno, para notarlo pronto si no suena nada.</summary>
    public double Quiet { get; private set; } = 1.2;

    public void Add(ReadOnlySpan<float> samples)
    {
        foreach (var sample in samples)
        {
            _recent[_at] = sample;
            _at = (_at + 1) % _size;
        }
    }

    /// <param name="elapsed">Segundos desde la última vez.</param>
    public void Update(double elapsed)
    {
        elapsed = Math.Clamp(elapsed, .001, .25);
        _time += elapsed;
        for (var n = 0; n < _size; n++)
        {
            _real[n] = _recent[(_at + n) % _size] * _window[n];
            _imaginary[n] = 0;
        }
        Transform(_real, _imaginary);

        // Un tono puro a todo volumen da 0 dB.
        double full = 1.5 * _size * _size / 16, loudest = double.NegativeInfinity;
        for (var band = 0; band < BandCount; band++)
        {
            var power = 0.0;
            for (var bin = _edges[band]; bin < _edges[band + 1]; bin++) power += _real[bin] * (double)_real[bin] + _imaginary[bin] * (double)_imaginary[bin];
            // La música tiene menos fuerza en los agudos: se compensa para que toda la fila se mueva.
            _raw[band] = 10 * Math.Log10(power / full + 1e-12) + .8 * band;
            loudest = Math.Max(loudest, _raw[band]);
        }
        var silent = loudest < Silence;
        Quiet = silent ? Quiet + elapsed : 0;
        _peak = Math.Max(Math.Max(loudest, _peak - 3 * elapsed), Silence + 10);

        double flux = 0, total = 0;
        for (var band = 0; band < BandCount; band++)
        {
            var level = silent ? 0 : Math.Clamp((_raw[band] - _peak + Range) / Range, 0, 1);
            var rise = level - _levels[band];
            flux += Math.Max(0, rise) * (band < 3 ? 4 : 1);
            _levels[band] += rise * (1 - Math.Exp(-elapsed / (rise > 0 ? .018 : .16)));
            total += _levels[band];
        }
        Volume = total / BandCount;

        // Un golpe es una subida clara respecto a lo normal en la canción, sobre todo en los graves.
        var beat = flux > .9 && flux > 1.7 * _flux && _time - _lastBeat > .2;
        _flux += (flux - _flux) * (1 - Math.Exp(-elapsed / .6));
        if (beat)
        {
            _lastBeat = _time;
            Beats++;
        }
        Pulse = beat ? 1 : Pulse * Math.Exp(-elapsed / .15);
    }

    /// <summary>Transformada rápida de Fourier, en el sitio y para tamaños que son potencia de dos.</summary>
    static void Transform(float[] real, float[] imaginary)
    {
        var size = real.Length;
        for (int i = 1, j = 0; i < size; i++)
        {
            var bit = size >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) (real[i], real[j], imaginary[i], imaginary[j]) = (real[j], real[i], imaginary[j], imaginary[i]);
        }
        for (var length = 2; length <= size; length <<= 1)
        {
            var half = length / 2;
            var (turnSin, turnCos) = Math.SinCos(-2 * Math.PI / length);
            for (var start = 0; start < size; start += length)
            {
                double cos = 1, sin = 0;
                for (var n = 0; n < half; n++)
                {
                    int a = start + n, b = a + half;
                    var re = (float)(real[b] * cos - imaginary[b] * sin);
                    var im = (float)(real[b] * sin + imaginary[b] * cos);
                    (real[b], imaginary[b]) = (real[a] - re, imaginary[a] - im);
                    (real[a], imaginary[a]) = (real[a] + re, imaginary[a] + im);
                    (cos, sin) = (cos * turnCos - sin * turnSin, cos * turnSin + sin * turnCos);
                }
            }
        }
    }
}
