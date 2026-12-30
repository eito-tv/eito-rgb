using System.Numerics;

namespace EitoRgb.Core;

public enum ScreenStyle
{
    /// <summary>El color que más destaca.</summary>
    Standout,
    /// <summary>La mezcla de toda la pantalla.</summary>
    Average,
}

/// <param name="Screen">Qué pantalla, por su nombre en Windows. Null es la principal.</param>
/// <param name="Vividness">De 0 (tal cual) a 1 (muy vivos).</param>
/// <param name="Smoothness">De 0 (al instante) a 1 (muy suave).</param>
/// <param name="Brightness">De 0 a 1.</param>
public sealed record ScreenOptions(ScreenStyle Style, string? Screen, double Vividness, double Smoothness, double Brightness);

/// <summary>
/// El teclado sigue el color de la pantalla con su propio modo de color de pantalla, que ilumina todas las teclas igual.
/// </summary>
public sealed class ScreenSource : ILiveSource
{
    /// <summary>Unas 30 lecturas por segundo. El color se suaviza entre una y otra.</summary>
    const double ReadPeriod = .03, RetryPeriod = 1;

    readonly Func<string?, IScreenInput> _open;
    volatile ScreenOptions _options;
    Vector3 _wanted, _shown;
    IScreenInput? _input;
    string? _screen;
    ScreenImage? _image;
    ScreenOptions? _used;
    double _last = -1, _read, _retry;

    public ScreenSource(ScreenOptions options, Func<string?, IScreenInput>? open = null) =>
        (_options, _open) = (Check(options), open ?? (screen => new ScreenCapture(screen)));

    /// <summary>Se puede cambiar desde otro hilo.</summary>
    public ScreenOptions Options { get => _options; set => _options = Check(value); }
    public byte[] Mode => Protocol.ScreenMode;

    static ScreenOptions Check(ScreenOptions options) =>
        Enum.IsDefined(options.Style) && options.Vividness is >= 0 and <= 1 && options.Smoothness is >= 0 and <= 1 && options.Brightness is >= 0 and <= 1
            ? options : throw new ArgumentException("Opciones de pantalla incorrectas.");

    public string? Problem { get; private set; }

    public byte[] Next(double seconds)
    {
        var elapsed = _last < 0 ? 1.0 / 50 : Math.Clamp(seconds - _last, 0, .25);
        _last = seconds;
        var options = _options;
        Look(seconds, options);
        if (_image is not null && options != _used) _wanted = Aim(_image, options);
        _used = options;
        _shown += (_wanted - _shown) * (float)(options.Smoothness == 0 ? 1 : 1 - Math.Exp(-elapsed / (.6 * options.Smoothness)));
        var light = KeyColors.ToLight(_shown * (float)options.Brightness);
        return Protocol.ScreenColor(light[0], light[1], light[2]);
    }

    void Look(double seconds, ScreenOptions options)
    {
        if (seconds < _read) return;
        _read = seconds + ReadPeriod;
        try
        {
            if (_input is not null && _screen != options.Screen)
            {
                Close();
                _retry = 0;
            }
            if (_input is null)
            {
                if (seconds < _retry) return;
                _retry = seconds + RetryPeriod;
                _screen = options.Screen;
                _input = _open(_screen);
                Problem = null;
            }
            if (_input.Read() is not { } image) return;
            var first = _image is null;
            _image = image;
            _wanted = Aim(image, options);
            if (first) _shown = _wanted; // Empieza con el color ya puesto, sin subir desde negro.
        }
        catch (InvalidOperationException e)
        {
            // Cambió la resolución, se bloqueó el equipo o un juego tomó la pantalla. Lo normal es que vuelva enseguida.
            Problem = _input is null ? e.Message : null;
            if (_input is not null) _retry = seconds + ReadPeriod;
            Close();
        }
    }

    /// <summary>El color al que hay que llegar.</summary>
    static Vector3 Aim(ScreenImage image, ScreenOptions options) => Vivid(Mix(image, standout: options.Style == ScreenStyle.Standout), options.Vividness);

    static Vector3 Pixel(ScreenImage image, int x, int y)
    {
        var at = (y * image.Width + x) * 4;
        return new Vector3(image.Pixels[at + 2], image.Pixels[at + 1], image.Pixels[at]) / 255;
    }

    /// <param name="standout">Las zonas vivas cuentan mucho más que las grises.</param>
    static Vector3 Mix(ScreenImage image, bool standout)
    {
        var (sum, total) = (Vector3.Zero, 0f);
        for (var y = 0; y < image.Height; y++)
            for (var x = 0; x < image.Width; x++)
            {
                var color = Pixel(image, x, y);
                var strongest = Math.Max(color.X, Math.Max(color.Y, color.Z));
                var weight = !standout ? 1 : .02f + strongest * (strongest - Math.Min(color.X, Math.Min(color.Y, color.Z)));
                sum += color * weight;
                total += weight;
            }
        return sum / total;
    }

    /// <summary>La mezcla de muchos puntos sale siempre más gris que lo que se ve: se le devuelve el color.</summary>
    static Vector3 Vivid(Vector3 color, double vividness)
    {
        var grey = new Vector3((color.X + color.Y + color.Z) / 3);
        return Vector3.Clamp(grey + (color - grey) * (float)(1 + 2 * vividness), Vector3.Zero, Vector3.One);
    }

    void Close()
    {
        _input?.Dispose();
        _input = null;
    }

    public void Dispose() => Close();
}
