using System.Numerics;

namespace EitoRgb.Core;

public enum MotionStyle
{
    // Todo el teclado cambia de color a la vez.
    Blend, Breathe, Heartbeat, Alarm, Embers, Storm,
    // Figuras que se dibujan con las 16 alturas del modo de música.
    Wave, Flames, Scanner, Drops, Curtain, Diamond, Race,
}

/// <param name="Colors">De 1 a 4 colores como se ven en pantalla, de 0 a 1, o null para arcoíris. Las figuras usan solo el primero.</param>
/// <param name="Speed">De 1 a 10; 5 es lo normal.</param>
/// <param name="Brightness">De 1 a 4, los niveles del teclado.</param>
public sealed record MotionOptions(MotionStyle Style, Vector3[]? Colors, int Speed, int Brightness);

/// <summary>
/// Luces que se mueven con los colores de la persona, mientras la aplicación está abierta. El teclado solo admite en vivo un
/// color para todas las teclas o 16 alturas, así que todo se compone con eso. No escribe nada para cada momento.
/// </summary>
public sealed class MotionSource(MotionOptions options) : ILiveSource
{
    public const int MostColors = 4;
    /// <summary>Hasta dónde llega una fila: a cada lado desde el centro y, con dos alturas de 6, desde la izquierda.</summary>
    const int HalfRow = 8, LongestRow = 2 * Protocol.BandMax;
    static readonly Vector3[] Rainbow = [new(1, 0, 0), new(1, 1, 0), new(0, 1, 0), new(0, 1, 1), new(0, 0, 1), new(1, 0, 1)];

    sealed record Scene(MotionOptions Options, byte[] Mode);

    volatile Scene _scene = Check(options);
    double _last = -1, _time;

    /// <summary>Se puede cambiar desde otro hilo. El movimiento sigue desde donde iba.</summary>
    public MotionOptions Options { get => _scene.Options; set => _scene = Check(value); }
    public byte[] Mode => _scene.Mode;
    public string? Problem => null;

    public static bool IsFigure(MotionStyle style) => style >= MotionStyle.Wave;

    static Scene Check(MotionOptions options)
    {
        if (!Enum.IsDefined(options.Style) || options.Speed is < 1 or > 10 || options.Brightness is < 1 or > 4 || options.Colors is { Length: 0 or > MostColors })
            throw new ArgumentException("Opciones de movimiento incorrectas.");
        var layout = options.Style switch { MotionStyle.Curtain or MotionStyle.Diamond => 1, MotionStyle.Race => 2, _ => 0 };
        return new(options, IsFigure(options.Style)
            ? Protocol.MusicMode(layout, options.Brightness, options.Colors is { } colors ? KeyColors.ToLight(colors[0]) : null) : Protocol.ScreenMode);
    }

    public byte[] Next(double seconds)
    {
        var options = _scene.Options;
        if (_last >= 0) _time += Math.Clamp(seconds - _last, 0, .25) * Rate(options);
        _last = seconds;
        return At(options, _time);
    }

    /// <summary>Los que parpadean cambian menos con la velocidad: nunca pasan de tres destellos por segundo.</summary>
    static double Rate(MotionOptions options) => Math.Pow(2, (options.Speed - 5) / (options.Style is MotionStyle.Heartbeat or MotionStyle.Alarm or MotionStyle.Embers or MotionStyle.Storm ? 7 : 3.5));

    /// <summary>Segundos en que un color del teclado pasa por todos sus momentos, para enseñarlo en una tira.</summary>
    public static double Cycle(MotionOptions options)
    {
        var colors = options.Colors?.Length ?? Rainbow.Length;
        return options.Style switch
        {
            MotionStyle.Blend => BlendPeriod * Math.Max(2, colors), MotionStyle.Breathe => BreathPeriod * colors, MotionStyle.Heartbeat => BeatPeriod * Math.Max(2, colors),
            MotionStyle.Alarm => AlarmPeriod * Math.Max(2, colors), MotionStyle.Storm => StormPeriod * 2, _ => 5,
        };
    }

    const double BlendPeriod = 3, BreathPeriod = 4, BeatPeriod = 1.4, AlarmPeriod = .6, StormPeriod = 6;

    /// <summary>El informe de un momento, con la velocidad normal.</summary>
    public static byte[] At(MotionOptions options, double time)
    {
        if (!IsFigure(options.Style))
        {
            var light = KeyColors.ToLight(Vector3.Clamp(ColorAt(options.Style, options.Colors ?? Rainbow, time), Vector3.Zero, Vector3.One));
            return Protocol.ScreenColor(Level(light[0]), Level(light[1]), Level(light[2]));
            byte Level(byte value) => (byte)(value * options.Brightness / 4);
        }
        Span<byte> bands = stackalloc byte[Protocol.BandCount];
        if (options.Style < MotionStyle.Curtain)
            for (var column = 0; column < bands.Length; column++) bands[column] = Steps(HeightAt(options.Style, column, time), Protocol.BandMax);
        else
            for (var row = 0; row < KeyMap.Rows; row++)
                Protocol.SetRow(bands, row, Steps(LengthAt(options.Style, row, time), options.Style == MotionStyle.Race ? LongestRow : HalfRow));
        return Protocol.Bands(bands);
        static byte Steps(double level, int most) => (byte)Math.Round(Math.Clamp(level, 0, 1) * most);
    }

    static Vector3 ColorAt(MotionStyle style, Vector3[] colors, double time)
    {
        switch (style)
        {
            case MotionStyle.Blend:
                return Mix(colors.Length == 1 ? [colors[0], colors[0] * .3f] : colors, time / BlendPeriod);
            case MotionStyle.Breathe:
                return Turn(colors, time / BreathPeriod) * (float)Math.Pow(Swell(time / BreathPeriod), .8);
            case MotionStyle.Heartbeat:
                var beat = time % BeatPeriod;
                return Turn(colors, time / BeatPeriod) * (float)(.12 + .88 * Math.Max(Bump(beat, .16), .7 * Bump(beat, .5)));
            case MotionStyle.Alarm:
                if (colors.Length == 1) colors = [colors[0], Vector3.Zero];
                var (step, part) = (Math.Floor(time / AlarmPeriod), time / AlarmPeriod % 1);
                return Vector3.Lerp(Turn(colors, step), Turn(colors, step + 1), (float)Math.Clamp((part - .8) / .2, 0, 1));
            case MotionStyle.Embers:
                var glow = .42 + .48 * Noise(time * 1.9, 1) + .1 * Noise(time * 5, 2);
                return Mix(colors, Noise(time * .9, 3) * (colors.Length - 1)) * (float)glow;
            default:
                var window = Math.Floor(time / StormPeriod);
                var since = time - window * StormPeriod - Hash((int)window, 4) * StormPeriod / 2;
                var flash = since < 0 ? 0 : Math.Max(Math.Exp(-since * 8), since < .34 ? 0 : .8 * Math.Exp(-(since - .34) * 5));
                return Vector3.Lerp(colors[0] * (float)(.25 + .15 * Noise(time * .8, 5)), colors.Length is 1 or 6 ? Vector3.One : colors[^1], (float)flash);
        }
    }

    /// <summary>La altura de una columna, de 0 a 1.</summary>
    static double HeightAt(MotionStyle style, int column, double time)
    {
        switch (style)
        {
            case MotionStyle.Wave:
                return .1 + .9 * Swell(time / 2.4 - column / 12.0);
            case MotionStyle.Flames:
                return .15 + 1.05 * Noise(time * 2.4, column * .8 + 10) * (.75 + .25 * Noise(time * 7, column + 40));
            case MotionStyle.Scanner:
                var place = Swell(time / 3.2) * (Protocol.BandCount - 1);
                return 1.15 - Math.Abs(column - place) / 3.4;
            default:
                var turn = time / (1.5 + Hash(column, 6)) + Hash(column, 7);
                return (.45 + .55 * Hash(column + 16 * (int)turn, 8)) * (1 - turn % 1);
        }
    }

    /// <summary>El largo de una fila, de 0 a 1.</summary>
    static double LengthAt(MotionStyle style, int row, double time) => style switch
    {
        MotionStyle.Curtain => 1.1 * Swell(time / 3.2 - row * .045),
        MotionStyle.Diamond => 1.45 * Swell(time / 2.6) - Math.Abs(row - 2.5) * .18,
        _ => Swell(time / (2.2 + 1.3 * Hash(row, 9)) + Hash(row, 10)),
    };

    /// <summary>Sube y baja suave una vez por vuelta, desde 0.</summary>
    static double Swell(double turns) => .5 - .5 * Math.Cos(2 * Math.PI * turns);
    static double Bump(double at, double center) => Math.Exp(-Math.Pow((at - center) / .085, 2));
    static Vector3 Turn(Vector3[] colors, double turns) => colors[(int)(turns % colors.Length)];

    /// <summary>Pasa por los colores en círculo, quedándose un poco en cada uno.</summary>
    static Vector3 Mix(Vector3[] colors, double turns)
    {
        var part = (float)(turns % 1);
        return Vector3.Lerp(Turn(colors, turns), Turn(colors, turns + 1), part * part * (3 - 2 * part));
    }

    static double Hash(int x, int y)
    {
        var value = Math.Sin(x * 127.1 + y * 311.7) * 43758.5453;
        return value - Math.Floor(value);
    }

    /// <summary>Un azar suave entre 0 y 1, siempre igual para el mismo momento.</summary>
    static double Noise(double time, double line)
    {
        var (step, seed) = ((int)Math.Floor(time), (int)(line * 100));
        var part = time - step;
        return double.Lerp(Hash(step, seed), Hash(step + 1, seed), part * part * (3 - 2 * part));
    }

    public void Dispose() { }
}
