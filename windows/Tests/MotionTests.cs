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
                using var source = new MotionSource(new(style, colors, speed, 3));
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
        using var steady = new MotionSource(Options(style));
        using var changed = new MotionSource(Options(style));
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
            using var source = new MotionSource(Options(style, colors, speed: 10));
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
            Assert.True(turns.Count > 6);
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
