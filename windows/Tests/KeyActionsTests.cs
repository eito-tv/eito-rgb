using EitoRgb.Core;
using Xunit;

namespace EitoRgb.Tests;

/// <summary>Qué hace cada tecla, contra el teclado simulado.</summary>
public sealed class KeyActionsTests : IDisposable
{
    const int Caps = 3, W = 14, K = 45;
    static readonly byte[] Escape = [0, 0, 0x29, 0], Copy = [0, 0xE0, 0x06, 0], Mute = [3, 0, 0xE2, 0], Off = [0, 0, 0, 0];
    readonly string _folder = Path.Combine(Path.GetTempPath(), "eito-pruebas-" + Guid.NewGuid().ToString("N"));
    readonly SimulatedKeyboard _keyboard = new();
    LightingService _service;

    public KeyActionsTests() => _service = new(_keyboard, new(_folder), Pacer.None);

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    SimulatedKeyboard.State Device => _keyboard.Data;
    static byte[][] Original => new SimulatedKeyboard.State().Actions;
    /// <summary>Bloq Mayús: Esc al tocarla y Ctrl al mantenerla.</summary>
    static readonly KeyDuty Both = new([0, 0, 0xE0, 0], KeyRole.TapHold, Escape, 200);
    static Dictionary<byte, byte[]> OriginalKeys => new SimulatedKeyboard.State().Keys;
    static Dictionary<int, KeyDuty> Change(int slot, KeyDuty duty) => new() { [slot] = duty };

    void AssertKeys(byte[][] expected)
    {
        for (var profile = 0; profile < 4; profile++)
        {
            Assert.Equal(expected[profile], Device.Actions[profile]);
            Assert.Equal(expected[profile], Device.SavedActions[profile]);
        }
    }

    [Fact]
    public void Factory_keys_match_the_real_reading()
    {
        Assert.Equal([0, 0, 0x1A, 0], KeyActions.Factory(W));
        Assert.Equal([10, 1, 0, 0], KeyActions.Factory(KeyActions.FnSlot));
        Assert.Equal([0, 0, 0x4F, 0], KeyActions.Factory(89));
        Assert.All(Protocol.KeySlots, slot => Assert.NotEqual(Off, KeyActions.Factory(slot)));
        Assert.Equal(80, Protocol.KeySlots.Select(slot => Convert.ToHexString(KeyActions.Factory(slot))).Distinct().Count());
    }

    [Fact]
    public void Keys_change_in_the_current_profile_and_can_be_undone()
    {
        Device.Profile = 2;
        Assert.Equal(KeyActions.Factory(Caps), _service.QueryKeys().Actions!.At(Caps));
        var status = _service.ChangeActions(new Dictionary<int, KeyDuty> { [Caps] = new(Escape), [K] = new(Copy), [W] = new(Off), [0] = new(Mute) });
        Assert.Equal((null, 3, 1, 4), (status.Problem, status.Profile, Device.ActionSaves, Device.Writes));
        Assert.Equal(Copy, status.Actions!.At(K));
        var expected = Original;
        foreach (var (slot, action) in new[] { (Caps, Escape), (K, Copy), (W, Off), (0, Mute) }) action.CopyTo(expected[2], slot * 4);
        AssertKeys(expected);
        Assert.Equal(new SimulatedKeyboard.State().Keys[0], Device.Keys[0]);
        Assert.NotNull(status.Table);

        _service = new(_keyboard, new(_folder), Pacer.None); // Otro día.
        _service.QueryKeys();
        Assert.Null(_service.ChangeActions(new Dictionary<int, KeyDuty> { [Caps] = new(Mute) }).Problem);
        status = _service.RestoreActions();
        Assert.Equal((null, null), (status.Problem, status.ActionBackup));
        AssertKeys(Original);
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public void A_key_can_type_a_symbol_or_be_the_mouse()
    {
        // La arroba en español es Alt Gr + Q. También con Fn.
        _service.QueryKeys();
        byte[] at = [0, 0xE6, 0x14, 0], click = [1, 0, 0xF0, 0], up = [1, 0, 0xF5, 1], down = [1, 0, 0xF5, 255];
        var status = _service.ChangeActions(new Dictionary<int, KeyDuty> { [Caps] = new(at), [K] = new(click), [W] = new(down) });
        Assert.Null(status.Problem);
        Assert.Equal([at, click, down], new[] { Caps, K, W }.Select(slot => status.Actions!.At(slot).ToArray()));
        Assert.Null(_service.ChangeFn(new Dictionary<int, byte[]> { [13] = at, [19] = up }).Problem);
        Assert.Equal(at, Device.Fn[0][(13 * 4)..(14 * 4)]);
        // Mover el puntero no se ofrece, y un clic no se puede quedar pulsado.
        foreach (var wrong in new KeyDuty[] { new([1, 0, 0xF6, 5]), new([1, 0, 0xF5, 2]), new([1, 1, 0xF0, 0]), new(click, KeyRole.Latch), new(click, KeyRole.Repeat) })
            Assert.False(wrong.IsOffered(K), Convert.ToHexString(wrong.Action));
    }

    [Fact]
    public void An_action_set_by_another_program_comes_back()
    {
        byte[] macro = [9, 0, 3, 0];
        foreach (var set in new[] { Device.Actions, Device.SavedActions }) macro.CopyTo(set[0], K * 4);
        _service.QueryKeys();
        Assert.Null(_service.ChangeActions(new Dictionary<int, KeyDuty> { [K] = new(Escape) }).Problem);
        Assert.Null(_service.RestoreActions().Problem);
        Assert.Equal(macro, Device.SavedActions[0][(K * 4)..(K * 4 + 4)]);
    }

    [Fact]
    public void Only_listed_actions_are_accepted_and_fn_stays()
    {
        _service.QueryKeys();
        foreach (var bad in new byte[][] { [9, 3, 0, 0], [9, 0, 8, 0], [2, 0x83, 0, 0], [0, 0, 1, 0], [0, 0, 0xF0, 0], [0, 4, 5, 0], [0, 0xE0, 0xE0, 0], [3, 0, 0x30, 0], [10, 1, 0, 0], [0, 0, 4] })
            Assert.Throws<ArgumentException>(() => _service.ChangeActions(new Dictionary<int, KeyDuty> { [W] = new(bad) }));
        Assert.Throws<ArgumentException>(() => _service.ChangeActions(new Dictionary<int, KeyDuty> { [10] = new(Escape) }));
        Assert.Contains("Fn", _service.ChangeActions(new Dictionary<int, KeyDuty> { [KeyActions.FnSlot] = new(Escape) }).Problem);
        Assert.Equal(0, Device.Writes);
        Assert.Equal(ReportKind.Forbidden, Protocol.Classify(Changed(Protocol.ActionReport(0, W, Escape, true), 8, 77)));
        Assert.Equal(ReportKind.Forbidden, Protocol.Classify(Changed(Protocol.ActionReport(0, W, Escape, true), 20, 1)));
        Assert.Equal(ReportKind.Actions, Protocol.Classify(Protocol.ActionReport(0, W, Escape, true)));

        static byte[] Changed(byte[] report, int at, byte value) { report[at] = value; return report; }
    }

    [Fact]
    public void Problems_stop_it_and_keep_the_backup()
    {
        Assert.Contains("no se guardó nada", _service.ChangeActions(new Dictionary<int, KeyDuty> { [W] = new(Off) }).Problem);
        Device.Actions[0][K * 4 + 2] = 5;
        Assert.Contains("cambiaron", _service.ChangeActions(new Dictionary<int, KeyDuty> { [W] = new(Off) }).Problem);
        Assert.Equal(0, Device.Writes);
        Device.Actions[0][K * 4 + 2] = 0x0D;
        _service.QueryKeys();
        Device.UnplugAtWrite = 2;
        var status = _service.ChangeActions(new Dictionary<int, KeyDuty> { [W] = new(Off), [Caps] = new(Off), [K] = new(Off) });
        Assert.True(status.Unverified);
        Device.Discovery = Discovery.Single;
        AssertKeys(Original);
        Assert.NotNull(_service.QueryKeys().ActionBackup);
        Assert.Null(_service.RestoreActions().Problem);
        _service.QueryKeys();
        Device.DamageKeys = true;
        Assert.True(_service.ChangeActions(new Dictionary<int, KeyDuty> { [W] = new(Off) }).Unverified);
        Device.DamageKeys = false;
        _service.QueryKeys();
        Assert.Null(_service.RestoreActions().Problem);
        AssertKeys(Original);
        File.WriteAllText(Path.Combine(_folder, "acciones-perfil-1.json"), "{");
        Assert.Contains("no es válido", _service.QueryKeys().Problem);
    }

    [Fact]
    public void A_key_can_do_one_thing_when_tapped_and_another_when_held()
    {
        _service.QueryKeys();
        var status = _service.ChangeActions(Change(Caps, Both));
        Assert.Null(status.Problem);
        Assert.Equal((KeyRole.TapHold, 200, KeyRole.TapHold), (status.Actions!.RoleAt(Caps), status.Actions.HoldTimeAt(Caps), status.Table!.RoleAt(Caps)));
        Assert.Equal(Both.Action, Device.SavedActions[0][(Caps * 4)..(Caps * 4 + 4)]);       // Mantener.
        Assert.Equal(Escape, Device.SavedActions[0][(512 + Caps * 4)..(512 + Caps * 4 + 4)]); // Tocar.
        Assert.Equal((3, 20, 1, 1), (Device.SavedKeys[7][Caps], Device.SavedKeys[5][Caps], Device.ActionSaves, Device.KeySaves));
        Assert.All(OriginalKeys.Where(c => c.Key is not (5 or 7)), c => Assert.Equal(c.Value, Device.SavedKeys[c.Key]));

        Assert.Null(_service.ChangeActions(Change(Caps, Both with { HoldTime = 300 })).Problem); // Solo el tiempo.
        Assert.Equal((30, 1, 2), (Device.SavedKeys[5][Caps], Device.ActionSaves, Device.KeySaves));
        Assert.Null(_service.ChangeActions(Change(Caps, new(Escape))).Problem);
        Assert.Equal((0, 0), (Device.SavedKeys[7][Caps], Device.SavedActions[0][512 + Caps * 4 + 2]));

        Assert.Null(_service.ChangeActions(Change(Caps, Both)).Problem);
        _service = new(_keyboard, new(_folder), Pacer.None); // Otro día.
        _service.QueryKeys();
        Assert.Null(_service.RestoreActions().Problem);
        AssertKeys(Original);
        Assert.All(OriginalKeys, c => Assert.Equal(c.Value, Device.SavedKeys[c.Key]));
    }

    [Fact]
    public void A_key_can_stay_pressed_and_keeps_its_rapid_trigger()
    {
        _service.QueryKeys();
        Assert.Null(_service.ChangeActions(new Dictionary<int, KeyDuty> { [W] = new(KeyActions.Factory(W), KeyRole.Latch), [K] = new(KeyActions.Factory(K), KeyRole.Repeat) }).Problem);
        Assert.Equal((0x84, 5, 0, 1), (Device.SavedKeys[7][W], Device.SavedKeys[7][K], Device.ActionSaves, Device.KeySaves)); // Lo que hacen no cambió.
        // Cambiar la pulsación no le quita la función, y volver a la de antes tampoco.
        var setting = _service.QueryKeys().Table!.At(W);
        Assert.Null(_service.ChangeKeys(new Dictionary<int, KeySetting> { [W] = setting with { Press = 60, Release = 60 } }).Problem);
        Assert.Equal((0x84, 60), (Device.SavedKeys[7][W], Device.SavedKeys[0][W * 2]));
        Assert.Null(_service.RestoreKeys().Problem);
        Assert.Equal((0x84, 90), (Device.SavedKeys[7][W], Device.SavedKeys[0][W * 2]));
        Assert.Null(_service.RestoreActions().Problem);
        Assert.All(OriginalKeys, c => Assert.Equal(c.Value, Device.SavedKeys[c.Key]));
    }

    [Fact]
    public void Special_functions_have_limits()
    {
        const int a = 9;
        _service.QueryKeys();
        foreach (var bad in new KeyDuty[] { Both with { Tap = null }, Both with { HoldTime = 90 }, Both with { HoldTime = 1010 }, Both with { HoldTime = 205 }, Both with { Action = Off, Tap = Off },
                     new(Escape, KeyRole.Normal, Escape), new(Escape, KeyRole.Latch, Escape), new(Off, KeyRole.Latch), new(Mute, KeyRole.Repeat), new(Escape, KeyRole.Snap), new(Escape, KeyRole.Travel) })
            Assert.Throws<ArgumentException>(() => _service.ChangeActions(Change(Caps, bad)));
        Assert.Contains("SnapKey", _service.ChangeActions(Change(a, Both)).Problem);
        Assert.Contains("Fn", _service.ChangeActions(Change(KeyActions.FnSlot, new(KeyActions.Factory(KeyActions.FnSlot), KeyRole.TapHold, Escape, 200))).Problem);
        foreach (var set in new[] { Device.Keys, Device.SavedKeys }) set[7][K] = 2; // Varias acciones según el recorrido, puestas con GearHub.
        _service.QueryKeys();
        Assert.Contains("GearHub", _service.ChangeActions(Change(K, new(Escape))).Problem);
        Assert.Equal(0, Device.Writes);
        Assert.False(File.Exists(Path.Combine(_folder, "acciones-perfil-1.json")));
        // A usa SnapKey, y aun así puede hacer de otra tecla.
        Assert.Null(_service.ChangeActions(Change(a, new(Escape))).Problem);
        Assert.Equal((0x87, 21), (Device.SavedKeys[7][a], Device.SavedKeys[9][a]));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(6)]
    public void Unplugging_between_the_two_parts_can_be_undone(int write)
    {
        _service.QueryKeys();
        Device.UnplugAtWrite = write;
        Assert.True(_service.ChangeActions(Change(Caps, Both)).Unverified);
        Assert.Equal(write, Device.Writes);
        Device.Discovery = Discovery.Single;
        Assert.NotNull(_service.QueryKeys().ActionBackup);
        Assert.Null(_service.RestoreActions().Problem);
        AssertKeys(Original);
        Assert.All(OriginalKeys, c => Assert.Equal(c.Value, Device.SavedKeys[c.Key]));
    }

    [Fact]
    public void A_backup_from_an_older_version_still_works()
    {
        _service.QueryKeys();
        Assert.Null(_service.ChangeActions(Change(Caps, new(Escape))).Problem);
        // La 3.2 solo anotaba la primera capa.
        var file = Path.Combine(_folder, "acciones-perfil-1.json");
        var text = File.ReadAllText(file).Replace("acciones-2", "acciones-1");
        File.WriteAllText(file, System.Text.RegularExpressions.Regex.Replace(text, "(\"(?:antes|puesto)\":\"[0-9A-F]{1024})[0-9A-F]*", "$1"));
        foreach (var set in new[] { Device.Keys, Device.SavedKeys }) set[7][K] = 4; // Ya estaba puesto con GearHub.
        _service = new(_keyboard, new(_folder), Pacer.None);
        Assert.Null(_service.QueryKeys().Problem);
        Assert.Null(_service.ChangeActions(Change(Caps, Both)).Problem);
        Assert.Contains("acciones-2", File.ReadAllText(file));
        Assert.Null(_service.RestoreActions().Problem);
        AssertKeys(Original);
        Assert.Equal((0, 4), (Device.SavedKeys[7][Caps], Device.SavedKeys[7][K]));
    }
}
