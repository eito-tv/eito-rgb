using EitoRgb.Core;
using Xunit;

namespace EitoRgb.Tests;

/// <summary>Música y pantalla con sonidos e imágenes inventados: no se escucha ni se mira nada de verdad.</summary>
public sealed class MusicAndScreenTests
{
    const int Rate = 48000, Red = 0xFF0000;

    static float[] Tone(double frequency, double from, double seconds, double volume = .5) =>
        [.. Enumerable.Range(0, (int)(seconds * Rate)).Select(n => (float)(volume * Math.Sin(2 * Math.PI * frequency * (from + n / (double)Rate))))];

    /// <summary>Un bombo dos veces por segundo, con una nota de fondo.</summary>
    static float[] Rhythm(double from, double seconds, double volume) => [.. Enumerable.Range(0, (int)(seconds * Rate)).Select(n =>
    {
        var time = from + n / (double)Rate;
        var hit = time % .5;
        return (float)(volume * (.8 * Math.Sin(2 * Math.PI * 60 * hit) * Math.Exp(-hit * 12) + .1 * Math.Sin(2 * Math.PI * 440 * time)));
    })];

    static MusicAnalyzer Hear(double seconds, Func<double, double, float[]> sound, Action<MusicAnalyzer>? each = null)
    {
        var analyzer = new MusicAnalyzer(Rate);
        for (var n = 0; n < seconds * 30; n++)
        {
            analyzer.Add(sound(n / 30.0, 1 / 30.0));
            analyzer.Update(1 / 30.0);
            each?.Invoke(analyzer);
        }
        return analyzer;
    }

    [Theory]
    [InlineData(60)]
    [InlineData(250)]
    [InlineData(1000)]
    [InlineData(4000)]
    [InlineData(11000)]
    public void Each_tone_lights_its_own_band(double frequency)
    {
        var levels = Hear(1, (from, length) => Tone(frequency, from, length)).Levels.ToArray();
        var expected = (int)(16 * Math.Log(frequency / 40) / Math.Log(14000 / 40.0));
        Assert.InRange(Array.IndexOf(levels, levels.Max()), expected - 1, expected + 1);
        Assert.True(levels.Max() > .9);
        Assert.Equal(0, levels.Where((_, band) => Math.Abs(band - expected) > 4).Max(), 1.0);
        Assert.True(levels.Where((_, band) => Math.Abs(band - expected) > 4).Max() < .25);
    }

    [Fact]
    public void Quiet_and_loud_songs_move_the_same()
    {
        double Average(double volume)
        {
            var (sum, count) = (0.0, 0);
            Hear(8, (from, length) => Rhythm(from, length, volume), a => { if (count++ > 90) sum += a.Volume; });
            return sum / (count - 90);
        }
        var loud = Average(1);
        Assert.InRange(loud, .1, .9);
        Assert.InRange(Average(.02), loud - .05, loud + .05);
    }

    [Fact]
    public void Beats_are_counted_and_a_steady_note_is_not_a_beat()
    {
        Assert.InRange(Hear(10, (from, length) => Rhythm(from, length, .7)).Beats, 18, 21);
        Assert.InRange(Hear(10, (from, length) => Tone(300, from, length)).Beats, 0, 1);
        Assert.Equal(0, Hear(3, (_, length) => new float[(int)(length * Rate)]).Beats);
    }

    [Fact]
    public void Silence_turns_everything_down()
    {
        var analyzer = Hear(3, (from, length) => from < 1 ? Rhythm(from, length, .7) : new float[(int)(length * Rate)]);
        Assert.InRange(analyzer.Quiet, 1.8, 2.05);
        Assert.All(analyzer.Levels.ToArray(), level => Assert.InRange(level, 0, .001));
        Assert.True(analyzer.Pulse < .001);
    }

    sealed class Sound(Func<double, double, float[]?> play) : IAudioInput
    {
        public double Now;
        public bool Lost, Closed;
        public int SampleRate => Rate;
        public void Read(Action<ReadOnlySpan<float>> receive)
        {
            if (Lost) throw new InvalidOperationException("Cambió la salida de sonido.");
            if (play(Now, 1 / 30.0) is { } samples) receive(samples);
            Now += 1 / 30.0;
        }
        public void Dispose() => Closed = true;
    }

    static MusicOptions Options(MusicStyle style = MusicStyle.Bars) => new(style, null, 1, 4);

    /// <summary>Pide informes 30 veces por segundo y devuelve los 16 datos del último, que siempre pasan la lista cerrada.</summary>
    static byte[] Draw(ILiveSource source, double from, double seconds, Action<byte[]>? each = null)
    {
        byte[] data = [];
        for (var n = 0; n < seconds * 30; n++)
        {
            var report = source.Next(from + n / 30.0);
            Assert.Equal(ReportKind.Live, Protocol.Classify(report));
            data = report[0] == Protocol.SetBands ? report[8..24] : report[1..4];
            each?.Invoke(data);
        }
        return data;
    }

    static int[] RowLengths(byte[] bands) => [.. Enumerable.Range(0, 6).Select(row => bands[row * 2] + bands[row * 2 + 1])];

    [Fact]
    public void Bars_go_from_low_to_high_notes()
    {
        var low = Draw(new MusicSource(Options(), () => new Sound((from, length) => Tone(70, from, length))), 0, 1);
        var high = Draw(new MusicSource(Options(), () => new Sound((from, length) => Tone(9000, from, length))), 0, 1);
        Assert.True(low[..4].Max() == 6 && low[8..].Max() == 0, string.Join(' ', low));
        Assert.True(high[12..].Max() == 6 && high[..9].Max() == 0, string.Join(' ', high));
        var half = Draw(new MusicSource(Options() with { Sensitivity = .5 }, () => new Sound((from, length) => Tone(70, from, length))), 0, 1);
        Assert.InRange(half.Max(), 3, 4);
    }

    [Theory]
    [InlineData(MusicStyle.Bars, 0, 6)]
    [InlineData(MusicStyle.Mirror, 1, 8)]
    [InlineData(MusicStyle.Rows, 2, 12)]
    [InlineData(MusicStyle.Beat, 1, 8)]
    [InlineData(MusicStyle.Mountain, 0, 6)]
    [InlineData(MusicStyle.Echo, 0, 6)]
    [InlineData(MusicStyle.Meter, 2, 12)]
    [InlineData(MusicStyle.Valley, 0, 6)]
    [InlineData(MusicStyle.Peaks, 0, 6)]
    [InlineData(MusicStyle.Carve, 0, 6)]
    [InlineData(MusicStyle.Sparks, 0, 6)]
    [InlineData(MusicStyle.Swell, 0, 6)]
    [InlineData(MusicStyle.Party, 0, 6)]
    [InlineData(MusicStyle.Gem, 1, 8)]
    public void Every_style_moves_with_the_music(MusicStyle style, int layout, int longest)
    {
        using var source = new MusicSource(Options(style), () => new Sound((from, length) => Rhythm(from, length, .5)));
        Assert.Equal([22, 4, 4, (byte)(layout << 4), 250, 255, 250], source.Mode);
        var sizes = new List<int>();
        Draw(source, 0, 4, bands =>
        {
            var rows = RowLengths(bands);
            sizes.Add(layout == 0 ? (style switch { MusicStyle.Bars or MusicStyle.Peaks or MusicStyle.Carve or MusicStyle.Party or MusicStyle.Valley => bands[..3], MusicStyle.Sparks or MusicStyle.Swell => bands, _ => bands[7..9] }).Max() : rows[style == MusicStyle.Gem ? 2 : 5]); // El bombo. La nota de fondo no se mueve.
            if (style == MusicStyle.Beat) Assert.Single(rows.Distinct()); // Todas las filas se abren a la vez.
        });
        Assert.Equal(longest, sizes.Skip(30).Max());
        Assert.True(sizes.Skip(30).Min() <= (style == MusicStyle.Peaks ? 4 : longest / 3), string.Join(' ', sizes));
        Assert.Null(source.Problem);
        Assert.False(source.Quiet);
    }

    [Fact]
    public void Each_beat_changes_the_color_without_flashing()
    {
        // Seis golpes por segundo: el color no cambia más de tres veces.
        foreach (var (every, least, most) in new[] { (.5, 6, 9), (.16, 4, 12) })
        {
            using var source = new MusicSource(Options(MusicStyle.Colors), () => new Sound((from, length) => Rhythm(from, length, every)));
            Assert.Equal(Protocol.ScreenMode, source.Mode);
            var hues = new List<string>();
            Draw(source, 0, 4, light =>
            {
                var top = Math.Max(1, (int)light.Max());
                var hue = string.Join(' ', light.Select(v => (int)Math.Round(3.0 * v / top)));
                if (hues.Count == 0 || hues[^1] != hue) hues.Add(hue);
            });
            Assert.InRange(hues.Count, least, most + 1);
        }
    }

    [Fact]
    public void The_tone_chooses_the_color()
    {
        var low = Draw(new MusicSource(Options(MusicStyle.Tone), () => new Sound((from, length) => Tone(60, from, length))), 0, 3);
        var high = Draw(new MusicSource(Options(MusicStyle.Tone), () => new Sound((from, length) => Tone(9000, from, length))), 0, 3);
        Assert.True(low[0] > 60 && low[2] < 20, string.Join(' ', low));
        Assert.True(high[2] > 40 && high[1] < 20, string.Join(' ', high));
    }

    [Fact]
    public void Wasd_stays_lit_only_while_something_plays()
    {
        using var source = new MusicSource(Options() with { Wasd = true }, () => new Sound((from, length) => from < 2 ? Tone(9000, from, length) : new float[(int)(length * Rate)]));
        var lit = Draw(source, 0, 1.5);
        Assert.True(lit.Count(h => h >= 3) >= 3, string.Join(' ', lit));
        Assert.All(Draw(source, 1.5, 6), h => Assert.Equal(0, h));
    }

    [Fact]
    public void A_palette_only_shows_its_colors()
    {
        // Verde y azul, sin nada de rojo, en los tres estilos de un solo color.
        foreach (var style in new[] { MusicStyle.Colors, MusicStyle.Tone, MusicStyle.Drift })
        {
            var seen = new HashSet<string>();
            using var source = new MusicSource(Options(style) with { Color = [255, 0, 0], Palette = [[0, 255, 0], [0, 0, 255]] }, () => new Sound((from, length) => Rhythm(from, length, .5)));
            Assert.Equal(Protocol.ScreenMode, source.Mode);
            Draw(source, 0, 8, light => { Assert.Equal(0, light[0]); seen.Add(Convert.ToHexString(light)); });
            Assert.True(seen.Count > 10, style.ToString());
        }
        Assert.Throws<ArgumentException>(() => new MusicSource(Options() with { Palette = [[1, 2, 3]] }));
    }

    [Fact]
    public void Low_notes_open_the_bottom_rows()
    {
        var rows = RowLengths(Draw(new MusicSource(Options(MusicStyle.Mirror), () => new Sound((from, length) => Tone(60, from, length))), 0, 1));
        Assert.True(rows[5] >= 6 && rows[0] == 0 && rows[1] == 0, string.Join(' ', rows));
    }

    [Fact]
    public void Without_music_everything_is_down_or_an_example_plays()
    {
        foreach (var silence in new Func<double, double, float[]?>[] { (_, _) => null, (_, length) => new float[(int)(length * Rate)] })
        {
            using var source = new MusicSource(Options(), () => new Sound(silence));
            Draw(source, 0, 3, bands => Assert.All(bands, height => Assert.Equal(0, height)));
            Assert.True(source.Quiet);
        }
        var totals = new List<int>();
        using var example = new MusicSource(Options(), () => new Sound((_, _) => null), example: true);
        Draw(example, 0, 4, bands => totals.Add(bands.Sum(c => c)));
        Assert.True(totals.Skip(30).Max() > 2 * totals.Skip(30).Min());
    }

    [Fact]
    public void Sound_is_opened_again_when_the_output_changes()
    {
        var opened = new List<Sound>();
        var fail = true;
        var source = new MusicSource(Options(), () =>
        {
            if (fail) throw new InvalidOperationException("No hay altavoces.");
            opened.Add(new Sound((from, length) => Tone(70, from, length)));
            return opened[^1];
        });
        Assert.All(Draw(source, 0, .5), height => Assert.Equal(0, height));
        Assert.Equal("No hay altavoces.", source.Problem);
        fail = false;
        Draw(source, .5, 1);
        Assert.Null(source.Problem);
        Assert.Single(opened);
        opened[0].Lost = true; // Se conectaron unos audífonos.
        Draw(source, 1.5, 1.2);
        Assert.True(opened[0].Closed);
        Assert.Equal(2, opened.Count);
        Assert.Null(source.Problem);
        source.Dispose();
        Assert.True(opened[1].Closed);
    }

    /// <summary>Lo que se dibuja en la ventana, contra lo que hace el firmware simulado de un teclado de la misma familia.</summary>
    [Fact]
    public void The_window_draws_what_the_keyboard_draws()
    {
        byte[] Paint(byte[] mode, byte[] report)
        {
            var colors = new byte[KeyColors.Length];
            LivePicture.Paint(mode, report, 0, colors);
            return colors;
        }
        string Rows(byte[] colors) => string.Join('/', Enumerable.Range(0, 6).Select(row => string.Concat(Enumerable.Range(0, 80)
            .Where(key => KeyMap.Keys[key].Row == row).Select(key => colors.AsSpan(key * 3, 3).IndexOfAnyExcept((byte)0) < 0 ? '.' : '#'))));
        byte[] red = [255, 0, 0], bands = [6, 0, 5, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1];
        Assert.Equal("#............./#.#............/##............./##............/.#.........../#.......#",
            Rows(Paint(Protocol.MusicMode(0, 4, red), Protocol.Bands(bands))));
        // Desde el centro: la fila de arriba, 4 columnas a cada lado; la siguiente, 5; y la de abajo, 2.
        Assert.Equal("...#######..../...##########../.............../............../............./...#.....",
            Rows(Paint(Protocol.MusicMode(1, 4, red), Protocol.Bands([4, 0, 5, 0, 0, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0, 0]))));
        // Desde la izquierda, con las dos alturas sumadas.
        Assert.Equal("............../###............/.............../###########.../............./.........",
            Rows(Paint(Protocol.MusicMode(2, 4, red), Protocol.Bands([0, 0, 3, 0, 0, 0, 6, 6, 0, 0, 0, 0, 6, 6, 6, 6]))));
        var screen = Paint(Protocol.ScreenMode, Protocol.ScreenColor(255, 56, 0));
        for (var key = 0; key < 80; key++) Assert.Equal([255, 128, 0], screen[(key * 3)..(key * 3 + 3)]);
        Assert.All(Paint(Protocol.ScreenMode, []), c => Assert.Equal(0, c));
    }

    [Fact]
    public void Wrong_options_are_rejected()
    {
        foreach (var bad in new[] { Options((MusicStyle)99), Options() with { Brightness = 0 }, Options() with { Brightness = 5 }, Options() with { Sensitivity = 0 },
                     Options() with { Sensitivity = double.NaN }, Options() with { Color = [] }, Options() with { Color = [1, 2] } })
            Assert.Throws<ArgumentException>(() => new MusicSource(bad));
        foreach (var bad in new[] { Screen((ScreenStyle)5), Screen() with { Vividness = -1 }, Screen() with { Smoothness = 2 }, Screen() with { Brightness = double.NaN } })
            Assert.Throws<ArgumentException>(() => new ScreenSource(bad));
    }

    static ScreenOptions Screen(ScreenStyle style = ScreenStyle.Average, double smooth = 0) => new(style, null, 0, smooth, 1);

    static ScreenImage Image(Func<double, double, int> color, int width = 60, int height = 37)
    {
        var pixels = new byte[width * height * 4];
        for (var n = 0; n < width * height; n++)
        {
            var rgb = color((n % width + .5) / width, (n / width + .5) / height);
            (pixels[n * 4], pixels[n * 4 + 1], pixels[n * 4 + 2]) = ((byte)rgb, (byte)(rgb >> 8), (byte)(rgb >> 16));
        }
        return new(width, height, pixels);
    }

    sealed class Display(params ScreenImage?[] images) : IScreenInput
    {
        public int Reads;
        public bool Lost, Closed;
        public ScreenImage? Read()
        {
            if (Lost) throw new InvalidOperationException("Cambió la pantalla.");
            return Reads < images.Length ? images[Reads++] : null;
        }
        public void Dispose() => Closed = true;
    }

    static byte[] Seen(int rgb) => KeyColors.ToLight(new((rgb >> 16) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f));

    [Theory]
    [InlineData(60, 37)]
    [InlineData(33, 60)]
    [InlineData(1, 1)]
    public void The_average_mixes_the_whole_screen(int width, int height)
    {
        var plain = Draw(new ScreenSource(Screen(), _ => new Display(Image((_, _) => 0x20C040, width, height))), 0, .1);
        Assert.Equal(Seen(0x20C040), plain);
        if (width == 1) return;
        var halves = Draw(new ScreenSource(Screen(), _ => new Display(Image((x, _) => x < .5 ? 0xFF0000 : 0x0000FF, width, height))), 0, .1);
        Assert.InRange(halves[0], 50, 60);
        Assert.InRange(halves[2], 50, 60);
    }

    [Fact]
    public void The_standout_color_wins_over_the_grey()
    {
        var image = Image((x, y) => x is > .4 and < .6 && y is > .3 and < .7 ? 0xFF8000 : 0x606060);
        var light = Draw(new ScreenSource(Screen(ScreenStyle.Standout) with { Vividness = 1 }, _ => new Display(image)), 0, .1);
        Assert.True(light[0] > 200 && light[1] is > 15 and < 110 && light[2] < 10, string.Join(' ', light));
        Assert.All(Draw(new ScreenSource(Screen(ScreenStyle.Standout), _ => new Display(Image((_, _) => 0))), 0, .1), c => Assert.Equal(0, c));
    }

    [Fact]
    public void Changes_blend_and_the_first_image_is_immediate()
    {
        var display = new Display(Image((_, _) => 0x404040), Image((_, _) => 0xFFFFFF));
        var values = new List<int>();
        Draw(new ScreenSource(Screen(smooth: 1), _ => display), 0, 4, light => values.Add(light[0]));
        Assert.Equal(Seen(0x404040)[0], values[0]);
        Assert.Equal(values.Order(), values);
        Assert.InRange(values[30], Seen(0xB4B4B4)[0], Seen(0xF0F0F0)[0]);
        Assert.Equal(255, values[^1]);
        Assert.Equal(2, display.Reads);
    }

    /// <summary>Mover un control no vuelve a abrir nada, y se nota aunque la pantalla esté quieta.</summary>
    [Fact]
    public void Options_change_while_running()
    {
        var screens = new List<string?>();
        var source = new ScreenSource(Screen(), screen => { screens.Add(screen); return new Display(Image((_, _) => 0x804040)); });
        Assert.Equal(Seen(0x804040), Draw(source, 0, .2));
        source.Options = source.Options with { Vividness = 1 };
        Assert.Equal(Seen(0xD51515), Draw(source, .2, .2));
        source.Options = source.Options with { Brightness = 0 };
        Assert.Equal([0, 0, 0], Draw(source, .4, .2));
        Assert.Single(screens);
        source.Options = source.Options with { Screen = "otra" };
        Draw(source, .6, .2);
        Assert.Equal([null, "otra"], screens);
        Assert.Throws<ArgumentException>(() => source.Options = source.Options with { Vividness = 3 });
        Assert.Equal(Protocol.ScreenMode, source.Mode);

        var opened = 0;
        using var music = new MusicSource(Options(), () => { opened++; return new Sound((_, _) => null); });
        Draw(music, 0, .2);
        music.Options = music.Options with { Style = MusicStyle.Rows, Color = [9, 8, 7], Brightness = 2 };
        Assert.Equal([22, 4, 2, 0x24, 9, 8, 7], music.Mode);
        Draw(music, .2, .2);
        Assert.Equal(1, opened);
    }

    [Fact]
    public void The_screen_is_read_at_most_once_per_frame()
    {
        var display = new Display([.. Enumerable.Repeat(Image((_, _) => Red), 100)]);
        Draw(new ScreenSource(Screen(), _ => display), 0, 2);
        Assert.InRange(display.Reads, 45, 61);
    }

    [Fact]
    public void Losing_the_screen_keeps_the_color_and_opens_it_again()
    {
        var opened = new List<Display>();
        var fail = false;
        var source = new ScreenSource(Screen(), _ =>
        {
            if (fail) throw new InvalidOperationException("Equipo bloqueado.");
            opened.Add(new Display(Image((_, _) => opened.Count == 0 ? Red : 0x00FF00)));
            return opened[^1];
        });
        Draw(source, 0, .5);
        opened[0].Lost = true;
        Assert.Equal([0, 255, 0], Draw(source, .5, .5)); // Un cambio de resolución se recupera enseguida.
        Assert.True(opened[0].Closed);
        Assert.Null(source.Problem);

        (opened[1].Lost, fail) = (true, true);
        Assert.Equal([0, 255, 0], Draw(source, 1, 2));
        Assert.Equal("Equipo bloqueado.", source.Problem);
        fail = false;
        Draw(source, 3, 1.2);
        Assert.Null(source.Problem);
        source.Dispose();
        Assert.True(opened[2].Closed);
    }

    /// <summary>La imagen que da Windows en una pantalla girada, puesta derecha. La cuenta contraria es la del ejemplo de Microsoft.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Turned_screens_are_put_upright(int rotation)
    {
        const int width = 5, height = 3; // La imagen ya derecha.
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var (column, row) = ScreenCapture.Turned(rotation, width, height, x, y);
                Assert.Equal((x, y), rotation switch { 2 => (width - 1 - row, column), 3 => (width - 1 - column, height - 1 - row), 4 => (row, height - 1 - column), _ => (column, row) });
                Assert.InRange(column, 0, (rotation is 2 or 4 ? height : width) - 1);
                Assert.InRange(row, 0, (rotation is 2 or 4 ? width : height) - 1);
            }
    }
}
