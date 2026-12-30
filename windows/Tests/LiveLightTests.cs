using System.Collections.Concurrent;
using EitoRgb.Core;
using Xunit;

namespace EitoRgb.Tests;

/// <summary>La luz en vivo de la aplicación: empieza, se corta de todas las formas previstas y siempre devuelve la luz de antes.</summary>
public sealed class LiveLightTests : IDisposable
{
    static readonly byte[] Original = [15, 2, 4, 8, 250, 255, 250], Meteors = [18, 1, 4, 8, 250, 255, 250];
    readonly string _folder = Path.Combine(Path.GetTempPath(), "eito-pruebas-" + Guid.NewGuid().ToString("N"));
    readonly SimulatedKeyboard _keyboard = new();
    readonly ConcurrentQueue<(LiveState State, string? Reason)> _events = new();
    LightingService _service;

    public LiveLightTests() => _service = NewService();

    public void Dispose()
    {
        Device.Discovery = Discovery.Single;
        _service.Shutdown();
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    SimulatedKeyboard.State Device => _keyboard.Data;
    BackupStore Backups => new(_folder);
    string LiveFile => Path.Combine(_folder, "en-vivo.json");

    LightingService NewService(double check = .05)
    {
        var service = new LightingService(_keyboard, Backups, Pacer.None) { CheckPeriod = check };
        service.LiveChanged += (state, reason) => _events.Enqueue((state, reason));
        return service;
    }

    static readonly byte[] Bars = Protocol.MusicMode(0, 4, null);

    /// <summary>Un color, o unas alturas si el modo es de música, que cambia cada vez salvo que se fije.</summary>
    sealed class Counter(byte[]? mode = null, byte? fixedValue = null, Action<int>? onNext = null) : ILiveSource
    {
        public int Asked;
        public volatile bool Closed;
        volatile byte[] _mode = mode ?? Protocol.ScreenMode;
        public string? Problem => null;
        public byte[] Mode { get => _mode; set => _mode = value; }
        public byte[] Next(double seconds)
        {
            Assert.False(Closed);
            Asked++;
            onNext?.Invoke(Asked);
            return _mode[0] == 21 ? Protocol.ScreenColor(fixedValue ?? (byte)(100 + Asked % 100), 0, 0)
                : Protocol.Bands([.. Enumerable.Repeat(fixedValue ?? (byte)(1 + Asked % 6), 16)]);
        }
        public void Dispose()
        {
            Assert.False(Closed);
            Closed = true;
        }
    }

    static void Until(Func<bool> condition)
    {
        Assert.True(SpinWait.SpinUntil(condition, 5000), "No llegó a pasar.");
    }

    static byte[] Picture(byte value)
    {
        var picture = new byte[Protocol.PictureLength];
        foreach (var slot in Protocol.KeySlots) picture[slot * 3] = value;
        return picture;
    }

    void AssertOver(byte[] mode, int writes)
    {
        Assert.Equal(mode, Device.Mode);
        Assert.Equal(writes, Device.Writes);
        Assert.False(File.Exists(LiveFile));
        Assert.Equal(LiveState.Off, _events.Last().State);
    }

    [Fact]
    public void Live_light_only_changes_the_mode_and_gives_it_back()
    {
        var source = new Counter();
        var status = _service.StartLive(source);
        Assert.Equal((Lighting.Original, LiveState.On), (status.Lighting, status.Live));
        Assert.Equal(Original, status.Mode); // Lo que se ve debajo, no el modo temporal.
        Until(() => Device.Live > 10);
        Assert.Equal(Protocol.ScreenMode, Device.Mode);
        Assert.True(File.Exists(LiveFile));
        Assert.Null(Backups.ReadActive());

        var colors = new byte[KeyColors.Length];
        Assert.True(_service.TryGetLive(colors, out var problem));
        Assert.Null(problem);
        Assert.All(Enumerable.Range(0, 80), key => Assert.True(colors[key * 3] > 100 && colors[key * 3] == colors[0] && colors[key * 3 + 1] == 0));

        status = _service.StopLive();
        Assert.Equal((Lighting.Original, LiveState.Off), (status.Lighting, status.Live));
        Assert.True(source.Closed);
        Assert.False(_service.TryGetLive(colors, out _));
        AssertOver(Original, 2);
        Assert.Equal(0, Device.IgnoredLive);
        Assert.Equal([LiveState.On, LiveState.Off], _events.Select(e => e.State));
        Assert.All(_events, e => Assert.Null(e.Reason));
        Assert.Equal(new SimulatedKeyboard.State().Pictures, Device.Pictures);
    }

    [Fact]
    public void It_sends_fifty_times_per_second_and_rests_when_nothing_changes()
    {
        _service.StartLive(new Counter());
        Until(() => Device.Live >= 5);
        double Rate()
        {
            var (first, clock) = (Device.Live, System.Diagnostics.Stopwatch.StartNew());
            Thread.Sleep(1000);
            return (Device.Live - first) / clock.Elapsed.TotalSeconds;
        }
        Assert.InRange(Rate(), 40, 52);
        Assert.True(_service.SwapLive(new Counter(fixedValue: 200)));
        Until(() => Device.Color[0] == 200);
        Assert.InRange(Rate(), 7, 11);
    }

    /// <summary>El modo se guarda en el teclado, así que mover un control muchas veces lo escribe una sola.</summary>
    [Fact]
    public void Moving_a_control_writes_the_mode_once_when_it_stops()
    {
        var source = new Counter(Bars);
        _service.StartLive(source);
        Until(() => Device.Live > 2);
        Assert.Equal(Bars, Device.Mode);
        for (var n = 0; n < 12; n++)
        {
            source.Mode = Protocol.MusicMode(n % 3, 1 + n % 4, [(byte)(n * 20), 0, 9]);
            Thread.Sleep(50);
        }
        Assert.Equal((1, 0), (Device.Writes, Device.IgnoredLive));
        Until(() => Device.Mode.AsSpan().SequenceEqual(source.Mode));
        var seen = Device.Live;
        Until(() => Device.Live > seen + 5);
        Assert.Equal(2, Device.Writes);
        source.Mode = Bars;
        source.Mode = Protocol.MusicMode(2, 4, [220, 0, 9]); // Volver a lo que ya está puesto no escribe nada.
        Thread.Sleep(600);
        Assert.Equal(2, Device.Writes);
        _service.StopLive();
        AssertOver(Original, 3);
    }

    [Fact]
    public void Music_and_screen_take_turns_with_one_write_each()
    {
        _service.StartLive(new Counter());
        Until(() => Device.Live > 2);
        Assert.True(_service.SwapLive(new Counter(Bars)));
        Until(() => Device.Mode[0] == 22 && Device.Bands[0] > 0);
        Assert.True(_service.SwapLive(new Counter(fixedValue: 77)));
        Until(() => Device.Mode[0] == 21 && Device.Color[0] == 77);
        Assert.Equal(3, Device.Writes);
        Assert.Equal(0, Device.IgnoredLive); // Los datos de una nunca llegan con el modo de la otra.
        _service.StopLive();
        AssertOver(Original, 4);
    }

    [Fact]
    public void It_goes_on_when_the_profile_changes_with_the_keyboard()
    {
        _service.StartLive(new Counter());
        Until(() => Device.Live > 2);
        Device.Profile = 2;
        Assert.True(_service.SwapLive(new Counter(Bars)));
        Until(() => Device.Mode[0] == 22 && Device.Bands[0] > 0);
        Assert.Equal((Lighting.Original, LiveState.Off), (_service.StopLive().Lighting, _service.Query().Live));
        Assert.Equal(Original, Device.Mode);
        Assert.False(File.Exists(LiveFile));
    }

    [Fact]
    public void Unplugging_while_changing_the_mode_is_not_written_again()
    {
        var source = new Counter(Bars);
        _service.StartLive(source);
        Until(() => Device.Live > 2);
        Device.UnplugAtWrite = 2;
        source.Mode = Protocol.MusicMode(1, 4, null);
        Until(() => _events.Any(e => e.State == LiveState.Waiting));
        source.Mode = Bars; // Al volver, el teclado conserva lo de antes.
        Device.Mode = Bars;
        Device.Discovery = Discovery.Single;
        _service.DeviceChanged();
        var seen = Device.Live;
        Until(() => Device.Live > seen + 5);
        Assert.Equal(2, Device.Writes);
        _service.StopLive();
        AssertOver(Original, 3);
    }

    [Fact]
    public void A_new_style_after_choosing_an_effect_with_Fn_writes_nothing()
    {
        _service = NewService(check: 60);
        var source = new Counter(Bars);
        _service.StartLive(source);
        Until(() => Device.Live > 2);
        Device.Mode = [.. Meteors];
        source.Mode = Protocol.MusicMode(1, 4, null);
        Until(() => _events.Any(e => e.State == LiveState.Off));
        AssertOver(Meteors, 1);
    }

    [Theory]
    [InlineData(21)]
    [InlineData(22)]
    public void Both_modes_come_back_after_a_crash(byte effect)
    {
        Crash();
        Device.Mode = effect == 21 ? Protocol.ScreenMode : Protocol.MusicMode(1, 2, [1, 2, 3]);
        Assert.Equal(LiveState.Left, _service.Query().Live);
        Assert.Equal(LiveState.Off, _service.StopLive().Live);
        Assert.Equal(Original, Device.Mode);
        Assert.Equal(1, Device.Writes);
        Assert.False(File.Exists(LiveFile));
    }

    /// <summary>La 2.0.0 usaba el modo de música. Si se cerró de golpe, la luz de antes también se recupera.</summary>
    [Fact]
    public void A_light_left_by_the_previous_version_comes_back()
    {
        Crash();
        Device.Mode = [22, 0, 4, 0, 250, 255, 250];
        Assert.Equal(LiveState.Left, _service.Query().Live);
        Assert.Equal(LiveState.Off, _service.StopLive().Live);
        Assert.Equal(Original, Device.Mode);
        Assert.Equal(1, Device.Writes);
        Assert.False(File.Exists(LiveFile));
    }

    [Fact]
    public void The_source_changes_without_writing()
    {
        var (first, second) = (new Counter(), new Counter());
        Assert.False(_service.SwapLive(second));
        _service.StartLive(first);
        Until(() => first.Asked > 3);
        Assert.True(_service.SwapLive(second));
        Until(() => second.Asked > 3);
        Assert.True(first.Closed);
        Assert.Equal(1, Device.Writes);
        _service.StopLive();
        AssertOver(Original, 2);
    }

    [Fact]
    public void Choosing_an_effect_with_Fn_ends_it_without_writing()
    {
        _service.StartLive(new Counter());
        Until(() => Device.Live > 2);
        Device.Mode = [.. Meteors];
        Until(() => _events.Any(e => e.State == LiveState.Off));
        Assert.Contains("con el teclado", _events.Last().Reason);
        AssertOver(Meteors, 1);
        var status = _service.Query();
        Assert.Equal((Lighting.Original, LiveState.Off), (status.Lighting, status.Live));
        Assert.Equal(Meteors, status.Mode);
        Assert.Contains("en-vivo", Assert.Single(Directory.GetFiles(Path.Combine(_folder, "Historial"))));
    }

    [Fact]
    public void Brightness_changed_with_Fn_does_not_end_it()
    {
        _service.StartLive(new Counter());
        Device.Mode = [21, 4, 1, 0, 250, 255, 250];
        var seen = Device.Live;
        Until(() => Device.Live > seen + 8);
        _service.StopLive();
        AssertOver(Original, 2);
    }

    [Fact]
    public void It_waits_for_the_keyboard_and_goes_on()
    {
        Device.UnplugAtLive = 5;
        var source = new Counter();
        _service.StartLive(source);
        Until(() => _events.Any(e => e.State == LiveState.Waiting));
        Assert.Equal((Connection.Absent, LiveState.Waiting), (_service.Query().Connection, _service.Query().Live));
        Device.Discovery = Discovery.Single;
        _service.DeviceChanged();
        Until(() => Device.Live > 10);
        Assert.Equal([LiveState.On, LiveState.Waiting, LiveState.On], _events.Select(e => e.State));
        Assert.False(source.Closed);
        Assert.Equal(1, Device.Writes); // Al volver solo envía colores.
        _service.StopLive();
        AssertOver(Original, 2);
    }

    [Fact]
    public void Stopping_while_unplugged_leaves_the_way_back_for_later()
    {
        Device.UnplugAtLive = 5;
        _service.StartLive(new Counter());
        Until(() => _events.Any(e => e.State == LiveState.Waiting));
        Assert.Equal(Connection.Absent, _service.StopLive().Connection);
        Assert.True(File.Exists(LiveFile));

        Device.Discovery = Discovery.Single;
        _service = NewService();
        var status = _service.Query();
        Assert.Equal((Lighting.Original, LiveState.Left), (status.Lighting, status.Live));
        Assert.Equal(Original, status.Mode);
        Assert.Equal(1, Device.Writes); // Al abrir solo se lee.
        Assert.Equal(LiveState.Off, _service.StopLive().Live);
        AssertOver(Original, 2);
    }

    /// <summary>La aplicación se cerró de golpe: el teclado espera colores y el registro sigue en disco.</summary>
    void Crash(byte[]? before = null)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(LiveFile, new LiveRecord(1, before ?? Original).ToJson());
        Device.Mode = Protocol.ScreenMode;
    }

    [Theory]
    [InlineData("efecto")]
    [InlineData("imagen")]
    [InlineData("en vivo")]
    [InlineData("restaurar")]
    public void After_a_crash_any_operation_gives_the_light_back_first(string operation)
    {
        if (operation == "restaurar") _service.Show(Meteors);
        var writes = Device.Writes;
        Crash(operation == "restaurar" ? Meteors : Original);
        _service = NewService();
        Assert.Equal(LiveState.Left, _service.Query().Live);
        switch (operation)
        {
            case "efecto":
                _service.Show(Meteors);
                Assert.Equal(Original, Backups.ReadActive()!.Mode);
                break;
            case "imagen":
                Assert.Equal(Lighting.Ours, _service.Save(_service.Prepare(false).Plan!.Id, 4, Picture(9)).Lighting);
                Assert.Equal(Original, Backups.ReadActive()!.Mode);
                break;
            case "en vivo":
                _service.StartLive(new Counter());
                Until(() => Device.Live > 2);
                _service.StopLive();
                break;
            case "restaurar":
                _service.Restore(_service.Prepare(true).Plan!.Id, keepMode: false);
                break;
        }
        Assert.False(File.Exists(LiveFile));
        if (Backups.ReadActive() is not null) _service.Restore(_service.Prepare(true).Plan!.Id, keepMode: false);
        Assert.Equal(Original, Device.Mode);
        Assert.Equal(new SimulatedKeyboard.State().Pictures, Device.Pictures);
        Assert.True(Device.Writes > writes);
    }

    [Fact]
    public void After_a_crash_an_effect_chosen_with_Fn_stays()
    {
        Crash();
        Device.Mode = [.. Meteors];
        var status = _service.StopLive();
        Assert.Equal((Lighting.Original, LiveState.Off), (status.Lighting, status.Live));
        Assert.Equal(Meteors, status.Mode);
        Assert.Equal(0, Device.Writes);
        Assert.False(File.Exists(LiveFile));
    }

    [Fact]
    public void A_live_light_left_on_another_profile_is_not_forgotten()
    {
        Crash();
        (Device.Profile, Device.Mode) = (1, [.. Meteors]);
        var status = _service.Query();
        Assert.Equal((Lighting.OtherProfile, false), (status.Lighting, status.CanWrite));
        Assert.Equal(Lighting.OtherProfile, _service.Show(Original).Lighting);
        Assert.True(File.Exists(LiveFile));
        Assert.Equal(0, Device.Writes);
        (Device.Profile, Device.Mode) = (0, Protocol.ScreenMode);
        Assert.Equal(LiveState.Off, _service.StopLive().Live);
        Assert.Equal(Original, Device.Mode);
    }

    [Fact]
    public void A_damaged_record_is_set_aside()
    {
        Crash();
        File.WriteAllText(LiveFile, "{");
        var status = _service.Query();
        Assert.Equal((Lighting.Original, LiveState.Off, true), (status.Lighting, status.Live, status.CanWrite));
        Assert.False(File.Exists(LiveFile));
        foreach (var bad in new[] { "", "null", "[]", "{}", new LiveRecord(1, Original).ToJson().Replace("vivo-1", "vivo-2"), new LiveRecord(7, Original).ToJson(), new LiveRecord(1, [20, 0, 0, 0, 0, 0, 0]).ToJson() })
            Assert.Null(LiveRecord.Parse(bad));
        Assert.Equal(Original, LiveRecord.Parse(new LiveRecord(1, Original).ToJson())!.Mode);
    }

    [Fact]
    public void A_picture_can_be_prepared_live_and_saving_ends_it()
    {
        _service.StartLive(new Counter());
        Until(() => Device.Live > 2);
        var (status, plan) = _service.Prepare(restore: false);
        Assert.Equal((Lighting.Original, LiveState.On), (status.Lighting, status.Live));
        Assert.Equal(Original, status.Mode);
        var seen = Device.Live;
        Until(() => Device.Live > seen + 3); // Sigue viva mientras se decide.
        status = _service.Save(plan!.Id, 4, Picture(9));
        Assert.Equal((Lighting.Ours, LiveState.Off), (status.Lighting, status.Live));
        Assert.Equal(1 + 1 + 8, Device.Writes);
        Assert.Equal(Protocol.PictureMode(4), Device.Mode);
        Assert.Equal(Original, Backups.ReadActive()!.Mode);

        // Desde una imagen guardada, la luz en vivo vuelve a esa imagen y no a la luz del principio.
        _service.StartLive(new Counter());
        Until(() => Device.Live > seen + 5);
        _service.StopLive();
        AssertOver(Protocol.PictureMode(4), 12);
    }

    [Fact]
    public void Reading_does_not_end_it()
    {
        _service.StartLive(new Counter());
        for (var n = 0; n < 5; n++) Assert.Equal((Connection.Ready, LiveState.On), (_service.Query().Connection, _service.Query().Live));
        Device.Interference = true; // Otro programa pregunta: la comprobación del modo no decide nada con eso.
        var seen = Device.Live;
        Until(() => Device.Live > seen + 10);
        Device.Interference = false;
        Assert.Equal(LiveState.On, _service.Query().Live);
        _service.StopLive();
        AssertOver(Original, 2);
    }

    /// <summary>Con GearHub preguntando a la vez, una respuesta de cada cinco no corresponde. Se repite la consulta, nunca la escritura.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void A_wrong_answer_while_ending_does_not_leave_the_light_frozen(int phase)
    {
        _service = NewService(check: 60);
        _service.StartLive(new Counter());
        Until(() => Device.Live > 2);
        (Device.Reads, Device.Interference) = (phase, true);
        _service.Shutdown();
        Device.Interference = false;
        AssertOver(Original, 2);
        Assert.Null(_events.Last().Reason);
    }

    [Fact]
    public void A_failure_in_the_source_gives_the_light_back()
    {
        var source = new Counter(onNext: n => { if (n == 4) throw new InvalidDataException("sin pantalla"); });
        _service.StartLive(source);
        Until(() => _events.Any(e => e.State == LiveState.Off));
        Assert.Contains("sin pantalla", _events.Last().Reason);
        Assert.True(source.Closed);
        AssertOver(Original, 2);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Unplugging_when_it_starts_or_ends_can_be_undone(int write)
    {
        Device.UnplugAtWrite = write;
        var source = new Counter();
        var status = _service.StartLive(source);
        if (write == 2)
        {
            Until(() => Device.Live > 1);
            status = _service.StopLive();
        }
        Assert.Equal((Connection.Failed, Lighting.Unverified), (status.Connection, status.Lighting));
        Assert.True(source.Closed);
        Device.Discovery = Discovery.Single;
        _service = NewService();
        Assert.Equal(LiveState.Off, _service.StopLive().Live);
        Assert.Equal(Original, Device.Mode);
        Assert.False(File.Exists(LiveFile));
    }

    [Fact]
    public void It_does_not_start_when_it_could_not_go_back()
    {
        var source = new Counter();
        Device.Mode = [20, 0, 4, 0, 0, 0, 0];
        Assert.Equal((Lighting.UnsupportedMode, LiveState.Off), (_service.StartLive(source).Lighting, _service.Query().Live));
        Assert.True(source.Closed);
        Device.Mode = [.. Original];
        File.WriteAllText(_folder, "ocupa el lugar de la carpeta");
        try { Assert.Contains("no se modificó", _service.StartLive(new Counter()).Problem); }
        finally { File.Delete(_folder); }
        Assert.Equal(0, Device.Writes + Device.Live + Device.IgnoredLive);
        Assert.Empty(_events);
    }

    [Fact]
    public void Closing_the_application_gives_the_light_back()
    {
        _service.StartLive(new Counter());
        Until(() => Device.Live > 2);
        _service.Shutdown();
        AssertOver(Original, 2);
        _service.Shutdown();
        Assert.Equal(2, Device.Writes);
    }
}
