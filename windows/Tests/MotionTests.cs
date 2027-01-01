using System.Numerics;
using EitoRgb.Core;
using Xunit;

namespace EitoRgb.Tests;

public sealed class MotionTests
{
    static readonly Vector3 Red = new(1, 0, 0), Gold = new(1, .8f, .28f), White = Vector3.One;
    static MotionOptions Options(MotionStyle style, Vector3[]? colors = null, int speed = 5, int brightness = 4) => new(style, colors ?? [Red, Gold], speed, brightness);
    public static TheoryData<MotionStyle> Styles => [.. Enum.GetValues<MotionStyle>()];

    [Theory, MemberData(nameof(Styles))]
    public void Every_style_moves_with_reports_the_keyboard_does_not_store(MotionStyle style)
    {
        foreach (var colors in new Vector3[]?[] { null, [Red], [Red, Gold, White, Red] })
            foreach (var speed in new[] { 1, 10 })
            {
                using var source = new MotionSource(new(style, colors, speed, 3), example: true);
                Assert.True(Protocol.ExpectsLive(source.Mode));
                var seen = new HashSet<string>();
                for (var n = 0; n < 1000; n++)
                {
                    var report = source.Next(n * .02);
                    Assert.Equal(ReportKind.Live, Protocol.Classify(report));
                    Assert.Equal(source.Mode[0] == 22 ? Protocol.SetBands : Protocol.SetScreenColor, report[0]);
                    seen.Add(Convert.ToHexString(report));
                }
                Assert.True(seen.Count > 6, $"{style} casi no se mueve");
            }
    }

    [Theory, MemberData(nameof(Styles))]
    public void Changing_the_speed_does_not_jump(MotionStyle style)
    {
        using var steady = new MotionSource(Options(style), example: true);
        using var changed = new MotionSource(Options(style), example: true);
        for (var n = 0; n < 500; n++) Assert.Equal(steady.Next(n * .02), changed.Next(n * .02));
        changed.Options = Options(style, speed: 10);
        var (before, after) = (steady.Next(10), changed.Next(10));
        for (var n = 1; n < 24; n++) if (n != 7) Assert.InRange(Math.Abs(before[n] - after[n]), 0, 90);
    }

    /// <summary>Más de tres destellos por segundo pueden provocar crisis a personas con epilepsia fotosensible.</summary>
    [Theory, MemberData(nameof(Styles))]
    public void Nothing_flashes_more_than_three_times_per_second(MotionStyle style)
    {
        if (MotionSource.IsFigure(style)) return;
        foreach (var colors in new Vector3[][] { [White], [White, Vector3.Zero], [White, Vector3.Zero, White, Vector3.Zero] })
        {
            using var source = new MotionSource(Options(style, colors, speed: 10), example: true);
            // Un destello son dos cambios seguidos, subir y bajar, de más de una décima de la luz.
            var turns = new List<double>();
            double extreme = 0;
            var rising = true;
            for (var n = 0; n < 6000; n++)
            {
                var light = source.Next(n * .02)[1] / 255.0;
                if (rising ? light > extreme : light < extreme) extreme = light;
                else if (Math.Abs(light - extreme) > .1) (extreme, rising) = (light, !rising);
                else continue;
                if (turns.Count % 2 == (rising ? 1 : 0)) turns.Add(n * .02);
            }
            if (style != MotionStyle.Dawn) Assert.True(turns.Count > 6); // El amanecer es demasiado lento para contar destellos.
            for (var n = 6; n < turns.Count; n++) Assert.True(turns[n] - turns[n - 6] >= 1, $"{style}: más de tres destellos en {turns[n] - turns[n - 6]:0.00} s");
        }
    }

    [Fact]
    public void Figures_take_the_first_color_and_the_rest_take_all()
    {
        using var wave = new MotionSource(Options(MotionStyle.Wave, brightness: 2));
        Assert.Equal([22, 4, 2, 4, 255, 0, 0], wave.Mode);
        using var curtain = new MotionSource(new(MotionStyle.Curtain, null, 5, 4));
        Assert.Equal(0x10, curtain.Mode[3]);
        Assert.Equal(Protocol.ScreenMode, new MotionSource(Options(MotionStyle.Blend)).Mode);
        Assert.Equal(Protocol.ScreenColor(255, 0, 0), MotionSource.At(Options(MotionStyle.Blend), 0));
        Assert.Equal(KeyColors.ToLight(Gold), MotionSource.At(Options(MotionStyle.Blend), 3)[1..4]);
        Assert.Equal(Protocol.ScreenColor(127, 0, 0), MotionSource.At(Options(MotionStyle.Blend, brightness: 2), 0));
    }

    [Fact]
    public void Figures_reach_from_one_side_to_the_other()
    {
        static int[] Most(MotionStyle style)
        {
            var most = new int[Protocol.BandCount];
            for (var n = 0; n < 2000; n++)
            {
                var report = MotionSource.At(Options(style), n * .02);
                for (var band = 0; band < most.Length; band++) most[band] = Math.Max(most[band], report[8 + band]);
            }
            return most;
        }
        Assert.All(Most(MotionStyle.Wave), h => Assert.Equal(6, h));
        Assert.All(Most(MotionStyle.Scanner), h => Assert.Equal(6, h));
        Assert.All(Most(MotionStyle.Flames), h => Assert.InRange(h, 4, 6));
        Assert.All(Most(MotionStyle.Drops), h => Assert.InRange(h, 5, 6));
        Assert.All(Most(MotionStyle.Curtain)[..12], h => Assert.Equal(4, h));
        Assert.All(Most(MotionStyle.Diamond)[..12], h => Assert.Equal(4, h));
        Assert.All(Most(MotionStyle.Race)[..12], h => Assert.Equal(6, h));
        Assert.All(Most(MotionStyle.Tide), h => Assert.Equal(6, h));
        Assert.All(Most(MotionStyle.Domino), h => Assert.Equal(6, h));
        Assert.All(Most(MotionStyle.Hills), h => Assert.InRange(h, 5, 6));
        Assert.All(Most(MotionStyle.Hourglass)[..12], h => Assert.Equal(4, h));
        Assert.All(Most(MotionStyle.Drum)[..12], h => Assert.InRange(h, 3, 4));
        foreach (var style in new[] { MotionStyle.Horde, MotionStyle.Pulse, MotionStyle.Blocks, MotionStyle.City }) Assert.All(Most(style), h => Assert.InRange(h, 5, 6));
        Assert.All(Most(MotionStyle.Fountain), h => Assert.InRange(h, 3, 6));
        foreach (var style in new[] { MotionStyle.Loader, MotionStyle.Zipper }) Assert.All(Most(style)[..12], h => Assert.Equal(6, h));
        Assert.All(Most(MotionStyle.Lift)[..12], h => Assert.Equal(4, h));
        Assert.All(Most(MotionStyle.Stairs)[..12], h => Assert.InRange(h, 5, 6));
    }

    static int[] Heights(MotionSource source, double at) => [.. source.Next(at)[8..24].Select(b => (int)b)];

    [Fact]
    public void Lights_that_follow_the_keys_answer_where_you_type()
    {
        var now = 0.0;
        var presses = new KeyPresses(() => now);
        const int KeyA = 9, KeyL = 57; // Columnas 1 y 9.
        using var hole = new MotionSource(Options(MotionStyle.Hole), presses);
        using var jump = new MotionSource(Options(MotionStyle.Jump), presses);
        using var burst = new MotionSource(Options(MotionStyle.Burst), presses);
        using var combo = new MotionSource(Options(MotionStyle.Combo), presses);
        Assert.All(Heights(hole, now), h => Assert.Equal(6, h));
        Assert.All(Heights(jump, now), h => Assert.Equal(0, h));

        presses.Down(KeyA);
        presses.Down(KeyA); // Windows repite el aviso mientras se mantiene.
        Assert.Equal(1, presses.Total);
        var column = Assert.Single(presses.Recent()).Column;
        now = 3; // Sigue pulsada: sigue apagada.
        var (off, up) = (Heights(hole, now), Heights(jump, now));
        Assert.Equal(2, off[column]); // La A y las de encima se apagan; las dos de debajo, no.
        Assert.Equal(15, off.Count(h => h == 6)); // Las columnas vecinas siguen igual.
        Assert.Equal(6, off[column + 4]);
        Assert.Equal(6, up[column]);
        Assert.Equal(0, up[column + 4]);
        var rows = Heights(burst, now);
        Assert.Equal(8, rows[6] + rows[7]);
        Assert.Equal(0, rows[0] + rows[1]);

        presses.Up(KeyA);
        now = 3.2;
        Assert.InRange(Heights(hole, now)[column], 3, 6);
        now = 4;
        Assert.Equal(6, Heights(hole, now)[column]);
        var before = Heights(combo, now)[0];
        for (var n = 0; n < 10; n++) { presses.Tap(KeyL); now += .1; }
        Assert.True(Heights(combo, now)[0] > before + 2);
        now += 10;
        Assert.Empty(presses.Recent()); // No queda nada de lo que se tecleó.
        Assert.Equal(11, presses.Total);
    }

    [Fact]
    public void The_new_lights_that_follow_the_keys_answer_where_you_type()
    {
        var now = 0.0;
        var presses = new KeyPresses(() => now);
        MotionSource Follow(MotionStyle style) => new(Options(style), presses);
        using var trace = Follow(MotionStyle.Trace);
        using var twin = Follow(MotionStyle.Twin);
        using var wake = Follow(MotionStyle.Wake);
        using var ammo = Follow(MotionStyle.Ammo);
        Assert.All(Heights(trace, now), h => Assert.Equal(0, h));
        Assert.All(Heights(wake, now), h => Assert.Equal(6, h));
        Assert.All(Heights(ammo, now)[..12], h => Assert.Equal(6, h));
        presses.Down(9); // A
        var column = presses.Recent()[0].Column;
        var lit = Heights(trace, now);
        Assert.Equal(3, lit[column]); // Justo hasta la A.
        Assert.Equal(3, lit.Sum());
        Assert.Equal((6, 6), (Heights(twin, now)[column], Heights(twin, now)[15 - column]));
        Assert.True(Heights(wake, now)[column] < 2);
        for (var n = 0; n < 10; n++) { presses.Tap(57); now += .08; }
        Assert.True(Heights(ammo, now).Sum() < 50);
        now += 5;
        Assert.All(Heights(ammo, now)[..12], h => Assert.Equal(6, h));
    }

    [Fact]
    public void Typing_makes_the_colors_pass_faster_and_brighter()
    {
        var now = 0.0;
        var presses = new KeyPresses(() => now);
        using var source = new MotionSource(Options(MotionStyle.Drift, [White]), presses);
        double calm = 0, busy = 0;
        for (; now < 4; now += .02) calm = Math.Max(calm, source.Next(now)[1]);
        for (var n = 0; now < 8; now += .02) { if (n++ % 10 == 0) presses.Tap(9); busy = Math.Max(busy, source.Next(now)[1]); }
        Assert.True(calm > 0 && busy > 3 * calm, $"{calm} {busy}");
    }

    /// <summary>Con la opción puesta, W, A, S y D están encendidas en todos los momentos de todas las figuras que lo admiten.</summary>
    [Theory, MemberData(nameof(Styles))]
    public void Wasd_never_goes_dark_if_you_ask(MotionStyle style)
    {
        using var source = new MotionSource(Options(style) with { Wasd = true }, example: true);
        if (!MotionSource.IsFigure(style) || source.Mode[3] >> 4 == 1) return;
        var keys = KeyMap.Keys.Select((k, n) => (k.Slot, n)).Where(k => k.Slot is 9 or 14 or 15 or 21).Select(k => k.n).ToArray();
        var colors = new byte[KeyColors.Length];
        for (var n = 0; n < 900; n++)
        {
            var report = source.Next(n * .02);
            Assert.Equal(ReportKind.Live, Protocol.Classify(report));
            LivePicture.Paint(source.Mode, report, n * .02, colors);
            Assert.All(keys, k => Assert.NotEqual(0, colors[k * 3]));
        }
    }

    [Fact]
    public void Typing_fast_does_not_flash_the_whole_keyboard()
    {
        var now = 0.0;
        var presses = new KeyPresses(() => now);
        using var source = new MotionSource(Options(MotionStyle.Steps, [White, Vector3.Zero], speed: 10), presses);
        var (changes, last) = (0, source.Next(0)[1] > 127);
        for (var n = 1; n <= 1000; n++)
        {
            now = n * .02;
            if (n % 4 == 0) presses.Tap(9); // Más de doce teclas por segundo.
            var bright = source.Next(now)[1] > 127;
            if (bright != last) (changes, last) = (changes + 1, bright);
        }
        Assert.InRange(changes, 20, 60);
    }

    [Theory]
    [InlineData(0x1E, false, 9)]    // A
    [InlineData(0x11, false, 14)]   // W
    [InlineData(0x39, false, 41)]   // Espacio
    [InlineData(0x01, false, 0)]    // Esc
    [InlineData(0x4B, true, 77)]    // Flecha izquierda
    [InlineData(0x48, true, 82)]    // Flecha arriba
    [InlineData(0x4B, false, null)] // 4 del bloque numérico, que no está
    [InlineData(0x2A, true, null)]  // Aviso que Windows añade con las flechas
    [InlineData(0, false, null)]
    [InlineData(0x145, true, null)]
    public void A_position_from_Windows_is_the_key_of_the_drawing(int code, bool extended, int? slot) => Assert.Equal(slot, KeyPresses.SlotOf(code, extended));

    [Theory]
    [InlineData(@"\\?\HID#VID_3151&PID_502D&MI_00#x#{884b96c3-56ef-11d1-bc8c-00a0c91405dd}", true)]
    [InlineData(@"\\?\HID#VID_046D&PID_502D&MI_00#x#{884b96c3-56ef-11d1-bc8c-00a0c91405dd}", false)]
    [InlineData("", false)]
    public void Only_this_keyboard_counts(string name, bool mine) => Assert.Equal(mine, HidTransport.IsBoard(name));

    [Fact]
    public void Every_key_but_Fn_has_a_position()
    {
        var found = Enumerable.Range(1, 255).SelectMany(code => new[] { KeyPresses.SlotOf(code, false), KeyPresses.SlotOf(code, true) }).OfType<int>().ToHashSet();
        Assert.Equal(KeyMap.Keys.Select(k => k.Slot).Where(s => s != KeyActions.FnSlot).Order(), found.Order());
    }

    [Fact]
    public void Wrong_options_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => new MotionSource(Options((MotionStyle)99)));
        Assert.Throws<ArgumentException>(() => new MotionSource(Options(MotionStyle.Wave, [])));
        Assert.Throws<ArgumentException>(() => new MotionSource(Options(MotionStyle.Wave, [Red, Red, Red, Red, Red])));
        Assert.Throws<ArgumentException>(() => new MotionSource(Options(MotionStyle.Wave, speed: 0)));
        Assert.Throws<ArgumentException>(() => new MotionSource(Options(MotionStyle.Wave, brightness: 5)));
    }
}
