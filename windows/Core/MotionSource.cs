using System.Numerics;

namespace EitoRgb.Core;

public enum MotionStyle
{
    // Todo el teclado cambia de color a la vez.
    Blend, Breathe, Heartbeat, Alarm, Embers, Storm, Dawn, Aurora, Disco, Energy, Steps, Drift,
    // Figuras que se dibujan con las 16 alturas del modo de música. Primero, columnas que suben desde abajo.
    Wave, Flames, Scanner, Drops, Tide, Domino, Hills, Fountain, Pulse, Horde, City, Blocks, Hole, Jump, Ripple, Wake, Trace, Twin,
    // Filas que se abren desde el centro.
    Curtain, Diamond, Hourglass, Drum, Eye, Lift, Burst,
    // Filas que se llenan desde la izquierda.
    Race, Stairs, Loader, Zipper, Combo, Ammo,
}

/// <param name="Colors">De 1 a 4 colores como se ven en pantalla, de 0 a 1, o null para arcoíris. Las figuras usan solo el primero.</param>
/// <param name="Speed">De 1 a 10; 5 es lo normal.</param>
/// <param name="Brightness">De 1 a 4, los niveles del teclado.</param>
/// <param name="Wasd">W, A, S y D no se apagan nunca. Solo en las figuras por columnas o que se llenan desde la izquierda.</param>
public sealed record MotionOptions(MotionStyle Style, Vector3[]? Colors, int Speed, int Brightness, bool Wasd = false);

/// <summary>
/// Luces que se mueven con los colores de la persona, mientras la aplicación está abierta. El teclado solo admite en vivo un
/// color para todas las teclas o 16 alturas, así que todo se compone con eso. No escribe nada para cada momento.
/// </summary>
/// <param name="presses">Lo que se teclea, para las luces que lo siguen. Las demás no lo miran.</param>
/// <param name="example">En la vista previa, unas teclas de ejemplo cuando no se pulsa nada.</param>
public sealed class MotionSource(MotionOptions options, KeyPresses? presses = null, bool example = false) : ILiveSource
{
    public const int MostColors = 4;
    /// <summary>Hasta dónde llega una fila: a cada lado desde el centro y, con dos alturas de 6, desde la izquierda.</summary>
    const int HalfRow = 8, LongestRow = 2 * Protocol.BandMax;
    static readonly Vector3[] Rainbow = [new(1, 0, 0), new(1, 1, 0), new(0, 1, 0), new(0, 1, 1), new(0, 0, 1), new(1, 0, 1)];

    sealed record Scene(MotionOptions Options, byte[] Mode);

    volatile Scene _scene = Check(options);
    double _last = -1, _time, _drift, _stepped = double.NegativeInfinity;
    long _step, _counted = presses?.Total ?? 0;

    /// <summary>Se puede cambiar desde otro hilo. El movimiento sigue desde donde iba.</summary>
    public MotionOptions Options { get => _scene.Options; set => _scene = Check(value); }
    public byte[] Mode => _scene.Mode;
    public string? Problem => null;

    public static bool IsFigure(MotionStyle style) => style >= MotionStyle.Wave;
    /// <summary>Se mueve con lo que se teclea.</summary>
    public static bool FollowsKeys(MotionStyle style) => style is MotionStyle.Steps or MotionStyle.Drift or (>= MotionStyle.Hole and <= MotionStyle.Twin) or MotionStyle.Burst or MotionStyle.Combo or MotionStyle.Ammo;

    static int Layout(MotionStyle style) => style switch { >= MotionStyle.Race => 2, >= MotionStyle.Curtain => 1, _ => 0 };

    static Scene Check(MotionOptions options)
    {
        if (!Enum.IsDefined(options.Style) || options.Speed is < 1 or > 10 || options.Brightness is < 1 or > 4 || options.Colors is { Length: 0 or > MostColors })
            throw new ArgumentException("Opciones de movimiento incorrectas.");
        return new(options, IsFigure(options.Style)
            ? Protocol.MusicMode(Layout(options.Style), options.Brightness, options.Colors is { } colors ? KeyColors.ToLight(colors[0]) : null) : Protocol.ScreenMode);
    }

    public byte[] Next(double seconds)
    {
        var options = _scene.Options;
        var passed = _last < 0 ? 0 : Math.Clamp(seconds - _last, 0, .25) * Rate(options);
        _time += passed;
        _last = seconds;
        if (!FollowsKeys(options.Style)) return At(options, _time);
        var acting = presses is null || example && presses.Quiet > ExampleWait;
        var recent = acting ? example ? ExamplePresses(seconds) : [] : presses!.Recent();
        if (options.Style == MotionStyle.Drift) return At(options, _time, recent, _drift += passed * (.12 + .75 * Excitement(recent)));
        if (options.Style != MotionStyle.Steps) return At(options, _time, recent, _time);
        // Cada tecla pasa al siguiente color, con un tope para que teclear rápido no haga parpadear todo el teclado.
        var count = acting ? (long)(seconds / ExampleEvery) : presses!.Total;
        if (count != _counted && seconds - _stepped >= StepPause) (_step, _stepped) = (_step + 1, seconds);
        _counted = count;
        return At(options, _time, recent, Math.Max(0, _step - 1 + Math.Min(1, (seconds - _stepped) / StepFade)));
    }

    const double ExampleWait = 1.5, ExampleEvery = .5, StepPause = .36, StepFade = .16;
    static readonly (int Column, int Row)[] ExampleKeys = [(3, 2), (8, 2), (5, 2), (9, 2), (2, 3), (4, 3), (7, 3), (10, 3)];

    static KeyPress[] ExamplePresses(double seconds)
    {
        var last = (int)Math.Floor(seconds / ExampleEvery);
        return [.. Enumerable.Range(0, 7).Where(n => last >= n).Select(n =>
        {
            var (place, age) = (ExampleKeys[(last - n) * 5 % ExampleKeys.Length], seconds - (last - n) * ExampleEvery);
            return new KeyPress(place.Column, place.Row, age, Math.Max(0, age - .1));
        })];
    }

    /// <summary>Los que parpadean cambian menos con la velocidad: nunca pasan de tres destellos por segundo.</summary>
    static double Rate(MotionOptions options) => Math.Pow(2, (options.Speed - 5) / (options.Style is MotionStyle.Heartbeat or MotionStyle.Alarm or MotionStyle.Embers or MotionStyle.Storm or MotionStyle.Disco ? 7 : 3.5));

    /// <summary>Segundos en que un color del teclado pasa por todos sus momentos, para enseñarlo en una tira.</summary>
    public static double Cycle(MotionOptions options)
    {
        var colors = options.Colors?.Length ?? Rainbow.Length;
        return options.Style switch
        {
            MotionStyle.Blend => BlendPeriod * Math.Max(2, colors), MotionStyle.Breathe => BreathPeriod * colors, MotionStyle.Heartbeat => BeatPeriod * Math.Max(2, colors),
            MotionStyle.Alarm => AlarmPeriod * Math.Max(2, colors), MotionStyle.Storm => StormPeriod * 2,
            MotionStyle.Dawn => DawnPeriod, MotionStyle.Disco => DiscoPeriod * 8, MotionStyle.Energy => EnergyPeriod, MotionStyle.Aurora => 14, MotionStyle.Steps or MotionStyle.Drift => Math.Max(2, colors), _ => 5,
        };
    }

    const double BlendPeriod = 3, BreathPeriod = 4, BeatPeriod = 1.4, AlarmPeriod = .6, StormPeriod = 6, DawnPeriod = 16, DiscoPeriod = .6, EnergyPeriod = 6;

    /// <summary>Un momento de muestra, para las miniaturas.</summary>
    public static byte[] Still(MotionOptions options, double time) => FollowsKeys(options.Style) ? At(options, time, ExamplePresses(2.12), time) : At(options, time);

    /// <summary>El informe de un momento, con la velocidad normal.</summary>
    /// <param name="recent">Lo que se acaba de teclear.</param>
    /// <param name="turns">Solo cuando cada tecla cambia el color: por cuál va.</param>
    public static byte[] At(MotionOptions options, double time, KeyPress[]? recent = null, double turns = 0)
    {
        recent ??= [];
        var pace = Rate(options);
        if (!IsFigure(options.Style))
        {
            var light = KeyColors.ToLight(Vector3.Clamp(ColorAt(options.Style, options.Colors ?? Rainbow, options.Style is MotionStyle.Steps or MotionStyle.Drift ? turns : time) * (options.Style == MotionStyle.Drift ? (float)(.35 + .65 * Excitement(recent)) : 1), Vector3.Zero, Vector3.One));
            return Protocol.ScreenColor(Level(light[0]), Level(light[1]), Level(light[2]));
            byte Level(byte value) => (byte)(value * options.Brightness / 4);
        }
        Span<byte> bands = stackalloc byte[Protocol.BandCount];
        if (options.Style < MotionStyle.Curtain)
            for (var column = 0; column < bands.Length; column++) bands[column] = Steps(HeightAt(options.Style, column, time, recent, pace), Protocol.BandMax);
        else
            for (var row = 0; row < KeyMap.Rows; row++)
                Protocol.SetRow(bands, row, Steps(LengthAt(options.Style, row, time, recent, pace), options.Style >= MotionStyle.Race ? LongestRow : HalfRow));
        if (options.Wasd) Protocol.KeepWasd(bands, Layout(options.Style));
        return Protocol.Bands(bands);
        static byte Steps(double level, int most) => (byte)Math.Round(Math.Clamp(level, 0, 1) * most);
    }

    /// <summary>Cuánto se está tecleando, de 0 a 1. Sube y baja despacio para que la luz no parpadee.</summary>
    static double Excitement(KeyPress[] recent) => Math.Min(1, recent.Sum(p => .3 * Math.Min(1, p.Age / .3) * Fade((p.Age - .3) / 2.4)));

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
            case MotionStyle.Dawn:
                // Del primer color, muy bajito, a los demás con toda la luz, y vuelta.
                var sun = Swell(time / DawnPeriod);
                return Mix(colors.Length == 1 ? [colors[0], Vector3.Lerp(colors[0], Vector3.One, .5f)] : colors, sun * (Math.Max(2, colors.Length) - 1.001)) * (float)(.08 + .92 * sun);
            case MotionStyle.Aurora:
                // Va y viene sin prisa entre los colores, como cortinas de luz.
                return Mix(colors.Length == 1 ? [colors[0], colors[0] * .35f] : colors, Noise(time * .4, 11) * (Math.Max(2, colors.Length) - 1.001) * 1.25 % Math.Max(2, colors.Length)) * (float)(.5 + .5 * Noise(time * .6, 12));
            case MotionStyle.Disco:
                // Cada golpe, otro color sin seguir el orden, que se va apagando un poco.
                var (hit, after) = ((int)Math.Floor(time / DiscoPeriod), time / DiscoPeriod % 1);
                return colors[(hit * 2 + hit / colors.Length) % colors.Length] * (float)(.3 + .7 * Math.Pow(1 - after, 1.5));
            case MotionStyle.Energy:
                // Se carga pasando por los colores, suelta todo de golpe y vuelve a empezar.
                var load = time / EnergyPeriod % 1;
                return load < .82 ? Mix(colors.Length == 1 ? [colors[0], colors[0]] : colors, load / .82 * (Math.Max(2, colors.Length) - 1.001)) * (float)(.05 + .95 * Math.Pow(load / .82, 1.7))
                    : Vector3.Lerp(colors[^1], Vector3.One, .4f) * (float)(.05 + .95 * Math.Exp(-(load - .82) * 26));
            case MotionStyle.Steps or MotionStyle.Drift:
                return Mix(colors.Length == 1 ? [colors[0], colors[0] * .3f] : colors, time);
            default:
                var window = Math.Floor(time / StormPeriod);
                var since = time - window * StormPeriod - Hash((int)window, 4) * StormPeriod / 2;
                var flash = since < 0 ? 0 : Math.Max(Math.Exp(-since * 8), since < .34 ? 0 : .8 * Math.Exp(-(since - .34) * 5));
                return Vector3.Lerp(colors[0] * (float)(.25 + .15 * Noise(time * .8, 5)), colors.Length is 1 or 6 ? Vector3.One : colors[^1], (float)flash);
        }
    }

    /// <summary>La altura de una columna, de 0 a 1.</summary>
    static double HeightAt(MotionStyle style, int column, double time, KeyPress[] recent, double pace)
    {
        switch (style)
        {
            case MotionStyle.Tide:
                return .08 + .92 * Swell(time / 7) + .13 * Math.Sin(time * 2.1 - column * .7);
            case MotionStyle.Domino:
                // Caen una tras otra y se levantan igual.
                var fall = (time / 4.4 % 1 * 2 - 1) * 26 + 5 - column;
                return fall < 0 ? 1 - Math.Clamp((fall + 26) / 5, 0, 1) : Math.Clamp(fall / 5, 0, 1);
            case MotionStyle.Hills:
                double Hill(double center) => Math.Exp(-Math.Pow((column - center) / 2.6, 2));
                return .05 + Math.Max(Hill(Swell(time / 6) * 15), Hill(15 - Swell(time / 6) * 15));
            case MotionStyle.Hole:
                // Una columna se llena desde abajo: al bajarla justo hasta la tecla pulsada, las de debajo siguen encendidas.
                return recent.Where(p => p.Column == column).Select(p => double.Lerp(Under(p) / KeyMap.Rows, 1, 1 - Fade((p.Released * pace - .06) / .2))).DefaultIfEmpty(1).Min();
            case MotionStyle.Wake:
                return 1 - recent.Select(p => Fade(p.Age * pace / 1.2) * Math.Exp(-Math.Pow((Math.Abs(p.Column - column) - p.Age * pace * 13) / 1.5, 2)) * 1.3).DefaultIfEmpty().Max();
            case MotionStyle.Trace:
                // Sube justo hasta la tecla y se va apagando sin prisa.
                return recent.Where(p => p.Column == column).Select(p => (Under(p) + 1) / KeyMap.Rows * Fade((p.Released * pace - .5) / 2.6)).DefaultIfEmpty().Max();
            case MotionStyle.Twin:
                return recent.Select(p => (Math.Min(Math.Abs(p.Column - column), Math.Abs(15 - p.Column - column)) switch { 0 => 1, 1 => .6, 2 => .25, _ => 0 }) * Fade(p.Released * pace / .8)).DefaultIfEmpty().Max();
            case MotionStyle.Fountain:
                // Un chorro en el centro que cae hacia los dos lados.
                var far = Math.Abs(column - 7.5);
                double Splash(double part) => 1.35 * (1 - .55 * part) * Math.Exp(-Math.Pow((far - part * 9) / 1.7, 2));
                return Math.Max((.85 + .3 * Noise(time * 5, 50)) * Math.Exp(-Math.Pow(far / 1.5, 2)), Math.Max(Splash(time / 1.9 % 1), Splash((time / 1.9 + .5) % 1)));
            case MotionStyle.Pulse:
                // La línea de un monitor del corazón.
                var line = column - (time / 2.8 % 1 * 23 - 3);
                return .17 + Math.Exp(-Math.Pow(line / .8, 2)) + .45 * Math.Exp(-Math.Pow((line + 3.4) / .9, 2));
            case MotionStyle.Horde:
                // Entran por los dos lados, se juntan en el centro y caen.
                var raid = time / 5 % 1;
                return Math.Clamp((raid / .72 * 11 - Math.Min(column, 15 - column)) / 3, 0, 1) * (.62 + .5 * Noise(time * 3.2, column + 60)) * Fade((raid - .84) / .14);
            case MotionStyle.City:
                // Ocho edificios que cambian de altura cada uno a su ritmo.
                var building = column / 2;
                var floor = time / 3.4 + Hash(building, 20);
                double Tall(int number) => .2 + .8 * Hash(building + 16 * number, 21);
                return double.Lerp(Tall((int)floor), Tall((int)floor + 1), 1 - Fade((floor % 1 - .7) / .3));
            case MotionStyle.Blocks:
                // Las columnas se llenan de una en una, salteadas, y al completarse se vacía todo.
                var placed = time / .3 % 21;
                return Math.Clamp((placed - column * 7 % 16) * 1.4, 0, 1) * Fade((placed - 18) / 2);
            case MotionStyle.Jump:
                return recent.Select(p => (Math.Abs(p.Column - column) switch { 0 => 1, 1 => .6, 2 => .25, _ => 0 }) * Fade(p.Released * pace / .8)).DefaultIfEmpty().Max();
            case MotionStyle.Ripple:
                return recent.Select(p => Fade(p.Age * pace / 1.1) * Math.Exp(-Math.Pow((Math.Abs(p.Column - column) - p.Age * pace * 15) / 1.4, 2)) * 1.3).DefaultIfEmpty().Max();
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
    static double LengthAt(MotionStyle style, int row, double time, KeyPress[] recent, double pace) => style switch
    {
        MotionStyle.Hourglass => 1.35 * Swell(time / 3.4) - (2.5 - Math.Abs(row - 2.5)) * .24 * (1 - Swell(time / 6.8)),
        MotionStyle.Drum => 1.2 * Math.Max(Bump(time % 1.6 * .5, .1), .75 * Bump(time % 1.6 * .5, .32)) + .12 - Math.Abs(row - 2.5) * .07,
        MotionStyle.Burst => recent.Select(p => (Math.Abs(p.Row - row) switch { 0 => 1, 1 => .55, 2 => .2, _ => 0 }) * Fade(p.Released * pace / .7)).DefaultIfEmpty().Max(),
        // Mira quieto, respira un poco y parpadea.
        MotionStyle.Eye => (1.25 + .12 * Math.Sin(time * 1.7) - Math.Abs(row - 2.5) * .36) * (1 - Math.Max(Bump(time % 5 * .45, .7), Bump(time % 5 * .45, 1.9))),
        MotionStyle.Lift => 1.25 - Math.Abs(row - Swell(time / 3.8) * (KeyMap.Rows - 1)) * .75,
        MotionStyle.Loader => Math.Clamp(time / .7 % 8.4 - (KeyMap.Rows - 1 - row), 0, 1) * Fade((time / .7 % 8.4 - 6.8) / 1.3),
        MotionStyle.Zipper => Swell(time / 3.4 + row % 2 * .5),
        // Cada tecla gasta y al parar se recarga. Se vacía desde la fila de arriba.
        MotionStyle.Ammo => KeyMap.Rows * (1 - recent.Sum(p => .11 * Fade((p.Age * pace - 1) / .9))) - (KeyMap.Rows - 1 - row),
        MotionStyle.Stairs => 1.5 * Swell(time / 4.2) - (KeyMap.Rows - 1 - row) * .1,
        // Cada tecla suma y el tiempo resta: teclear seguido llena el teclado.
        MotionStyle.Combo => recent.Sum(p => .15 * Fade(p.Age * pace / 3.2)) * (.55 + .09 * row) + .06,
        MotionStyle.Curtain => 1.1 * Swell(time / 3.2 - row * .045),
        MotionStyle.Diamond => 1.45 * Swell(time / 2.6) - Math.Abs(row - 2.5) * .18,
        _ => Swell(time / (2.2 + 1.3 * Hash(row, 9)) + Hash(row, 10)),
    };

    /// <summary>Sube y baja suave una vez por vuelta, desde 0.</summary>
    static double Swell(double turns) => .5 - .5 * Math.Cos(2 * Math.PI * turns);
    /// <summary>Cuántas filas hay debajo de la tecla.</summary>
    static double Under(KeyPress press) => KeyMap.Rows - 1 - press.Row;
    /// <summary>De 1 a 0.</summary>
    static double Fade(double part) => 1 - Math.Clamp(part, 0, 1);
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
