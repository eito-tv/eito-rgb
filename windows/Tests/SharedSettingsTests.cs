using EitoRgb.Core;
using Xunit;

namespace EitoRgb.Tests;

/// <summary>Fn, macros, frecuencia y perfiles, contra el teclado simulado.</summary>
public sealed class SharedSettingsTests : IDisposable
{
    const int F5 = 30, F12 = 72, W = 14, Q = 8, Esc = 0;
    static readonly byte[] Sleep = [2, 0x82, 0, 0], Shutdown = [2, 0x81, 0, 0], Off = [0, 0, 0, 0], FirstMacro = [9, 0, 0, 0], Program = [0, 0xE0, 0xE2, 0x68], NextProfile = [8, 0, 3, 0];
    readonly string _folder = Path.Combine(Path.GetTempPath(), "eito-pruebas-" + Guid.NewGuid().ToString("N"));
    readonly SimulatedKeyboard _keyboard = new();
    LightingService _service;

    public SharedSettingsTests() => _service = NewService();

    LightingService NewService() => new(_keyboard, new(_folder), Pacer.None);

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    SimulatedKeyboard.State Device => _keyboard.Data;
    static SimulatedKeyboard.State Original => new();
    static Macro Tap(byte key, int repeat = 1, int delay = 30) => new(repeat, [new(key, true, delay), new(key, false, delay)]);
    string[] Files() => Directory.Exists(_folder) ? [.. Directory.GetFiles(_folder).Select(f => Path.GetFileName(f)!)] : [];

    // Informes.

    [Fact]
    public void Reports_match_what_GearHub_sends()
    {
        Assert.Equal([3, 0, 3, 0, 0, 0, 0, 0xF9], Protocol.RateReport(3)[..8]);
        Assert.Equal([4, 2, 0, 0, 0, 0, 0, 0xF9], Protocol.ProfileReport(2)[..8]);
        Assert.Equal([0x90, 0, 1, 255, 7, 0, 0, 0x68], Protocol.FnQuery(1, 7)[..8]);
        Assert.Equal([0x10, 0, 0, F5, 0, 0, 0, 0xD1, 2, 0x82, 0, 0, 0], Protocol.FnReport(0, F5, Sleep)[..13]);
        // Al leer, de dos en dos; al escribir, de una en una.
        Assert.Equal([0x8B, 1, 6, 0, 0, 0, 0, 0x6D], Protocol.MacroQuery(3, 2)[..8]);
        Assert.Equal([0x0B, 3, 0, 56, 0, 0, 0, 0xB9, 1, 0, 4, 0x9E, 4, 0x1E, 0], Protocol.MacroBlock(3, Tap(4).ToBytes(), 0)[..15]);
        Assert.Equal([0x0B, 3, 4, 56, 1, 0, 0, 0xB4, 0], Protocol.MacroBlock(3, Tap(4).ToBytes(), 4)[..9]);
    }

    [Fact]
    public void Only_exact_reports_pass()
    {
        Assert.Equal(ReportKind.Rate, Protocol.Classify(Protocol.RateReport(0)));
        Assert.Equal(ReportKind.Profile, Protocol.Classify(Protocol.ProfileReport(3)));
        Assert.Equal(ReportKind.Fn, Protocol.Classify(Protocol.FnReport(1, Esc, Off)));
        Assert.Equal(ReportKind.Macros, Protocol.Classify(Protocol.MacroBlock(7, Tap(4).ToBytes(), 4)));
        foreach (var query in new[] { Protocol.Query(Protocol.GetRate), Protocol.Query(Protocol.GetOptions), Protocol.FnQuery(0, 0), Protocol.MacroQuery(7, 3) })
            Assert.Equal(ReportKind.Read, Protocol.Classify(query));

        Forbidden(Changed(Protocol.RateReport(0), 2, 7));
        Forbidden(Changed(Protocol.RateReport(0), 1, 1));
        Forbidden(Changed(Protocol.ProfileReport(0), 1, 4));
        Forbidden(Changed(Protocol.FnReport(0, F5, Sleep), 1, 1)); // El juego de Mac.
        Forbidden(Changed(Protocol.FnReport(0, F5, Sleep), 3, 255)); // Todas de una vez.
        Forbidden(Changed(Protocol.FnReport(0, F5, Sleep), 3, KeyActions.FnSlot));
        Forbidden(Changed(Protocol.FnReport(0, F5, Sleep), 8, 77));
        Forbidden(Changed(Protocol.MacroBlock(0, Tap(4).ToBytes(), 0), 1, Macro.Count));
        Forbidden(Changed(Protocol.MacroBlock(0, Tap(4).ToBytes(), 0), 4, 1));
        Forbidden(Changed(Protocol.MacroBlock(0, Tap(4).ToBytes(), 4), 60, 1)); // Fuera de los 256 bytes.
        Forbidden(Changed(Protocol.MacroQuery(0, 0), 1, Macro.Count / 2));
        // El reinicio, el borrado y la calibración no existen aquí.
        foreach (var command in new byte[] { 0x01, 0x02, 0x09, 0x1B, 0x1C, 0x1E, 0x7F, 0xAC }) Forbidden([command, .. new byte[6], (byte)(255 - command), .. new byte[56]]);

        static void Forbidden(byte[] report) => Assert.Equal(ReportKind.Forbidden, Protocol.Classify(report));
        // Con la suma bien hecha, para que solo falle por lo que dice.
        static byte[] Changed(byte[] report, int at, byte value)
        {
            report[at] = value;
            report[7] = (byte)(255 - Protocol.Sum(report.AsSpan(0, 7)));
            return report;
        }
    }

    // Macros.

    [Fact]
    public void A_macro_keeps_its_steps()
    {
        var macro = new Macro(3, [new(0xE0, true, 12), new(6, true, 0), new(6, false, 127), new(0xE0, false, 128), new(0xF0, true, 60_000), new(0xF0, false, 1)]);
        var data = macro.ToBytes();
        Assert.Equal([3, 0, 0xE0, 0x8C, 6, 0x80, 0, 0, 6, 0x7F, 0xE0, 0, 128, 0, 0xF0, 0x80, 0x60, 0xEA, 0xF0, 1, 0, 0], data[..22]);
        var back = Macro.Parse(data)!;
        Assert.Equal(3, back.Repeat);
        Assert.Equal(macro.Steps, back.Steps);
        // Las de ejemplo del teclado.
        var abc = Macro.Parse(Original.Macros.AsSpan(0, 256))!;
        Assert.Equal((5, 8, new MacroStep(4, true, 30)), (abc.Repeat, abc.Steps.Count, abc.Steps[0]));
        Assert.Equal(Original.Macros[..256], abc.ToBytes());
        Assert.All(new[] { new byte[256], [.. Enumerable.Repeat((byte)0xFF, 256)] }, empty => Assert.True(Macro.IsEmpty(empty) && Macro.Parse(empty) is null));
        Assert.Null(Macro.Parse([1, 0, 0xF9, 5, 3, 3, .. new byte[250]])); // Mover el mouse, que aquí no existe.
    }

    [Fact]
    public void A_macro_never_leaves_a_key_down()
    {
        MacroStep a = new(4, true, 5), up = new(4, false, 5);
        foreach (var bad in new MacroStep[][] { [], [a], [up, a], [a, a, up, up], [a, up, new(3, true, 5), new(3, false, 5)], [new(4, true, -1), up], [new(4, true, 60_001), up], [new(0xF5, true, 5), new(0xF5, false, 5)] })
            Assert.Throws<ArgumentException>(() => new Macro(1, bad));
        Assert.Throws<ArgumentException>(() => new Macro(0, [a, up]));
        Assert.Throws<ArgumentException>(() => new Macro(1001, [a, up]));
        MacroStep[] Many(int pairs) => [.. Enumerable.Range(0, pairs).SelectMany(_ => new[] { a, up })];
        Assert.Equal(Many(62), Macro.Parse(new Macro(1, Many(62)).ToBytes())!.Steps);
        Assert.Throws<ArgumentException>(() => new Macro(1, Many(63)));
    }

    [Fact]
    public void Macros_are_saved_one_by_one_and_can_be_undone()
    {
        var status = _service.QueryMacros();
        Assert.Equal((null, 8, 0), (status.Problem, status.Macros!.Count, Device.Writes));
        // La 0 ya tenía algo; la 5 es memoria sin usar.
        status = _service.ChangeMacros(new Dictionary<int, Macro?> { [0] = Tap(0x1A, 9), [5] = Tap(0xF1) });
        Assert.Equal((null, 2, 10), (status.Problem, Device.MacroSaves, Device.Writes));
        var expected = Original.Macros;
        Tap(0x1A, 9).ToBytes().CopyTo(expected, 0);
        Tap(0xF1).ToBytes().CopyTo(expected, 5 * 256);
        Assert.Equal(expected, Device.Macros);
        Assert.Contains("macros.json", Files());

        _service = NewService(); // Otro día.
        _service.QueryMacros();
        Assert.Null(_service.ChangeMacros(new Dictionary<int, Macro?> { [1] = null }).Problem);
        status = _service.RestoreMacros();
        Assert.Equal((null, null), (status.Problem, status.Backup));
        expected = Original.Macros;
        expected.AsSpan(5 * 256, 256).Clear(); // Sin usar y vacía son lo mismo.
        Assert.Equal(expected, Device.Macros);
        Assert.Empty(Files());
    }

    [Fact]
    public void Macros_stop_when_something_is_not_right()
    {
        var change = new Dictionary<int, Macro?> { [2] = Tap(4) };
        Assert.Contains("no se guardó nada", _service.ChangeMacros(change).Problem); // Sin haberlas leído.
        Device.Macros[2 * 256] = 1;
        (Device.Macros[2 * 256 + 2], Device.Macros[2 * 256 + 3]) = (0xF9, 5);
        _service.QueryMacros();
        Assert.Contains("otro programa", _service.ChangeMacros(change).Problem);
        Device.Macros[3 * 256] = 7;
        Assert.Contains("cambiaron", _service.ChangeMacros(new Dictionary<int, Macro?> { [4] = Tap(4) }).Problem);
        Assert.Equal(0, Device.Writes);
        Assert.Throws<ArgumentException>(() => _service.ChangeMacros(new Dictionary<int, Macro?> { [8] = Tap(4) }));

        _service.QueryMacros();
        Device.UnplugAtWrite = 3;
        var status = _service.ChangeMacros(new Dictionary<int, Macro?> { [4] = Tap(4) });
        Assert.True(status.Unverified);
        Assert.True(Macro.IsEmpty(Device.Macros.AsSpan(4 * 256, 256))); // Nada a medias.
        Device.Discovery = Discovery.Single;
        Assert.NotNull(_service.QueryMacros().Backup);
        Device.DamageKeys = true;
        Assert.True(_service.ChangeMacros(new Dictionary<int, Macro?> { [4] = Tap(4) }).Unverified);
        Assert.Contains("macros.json", Files());
    }

    // Fn.

    [Fact]
    public void Fn_functions_change_and_can_be_undone()
    {
        var status = _service.QueryKeys();
        Assert.Equal((null, null), (status.Problem, status.FnBackup));
        Assert.All(Protocol.KeySlots, slot => Assert.Equal(FnKeys.Factory(slot), status.Fn!.At(slot)));
        status = _service.ChangeFn(new Dictionary<int, byte[]> { [F5] = Sleep, [F12] = Shutdown, [W] = FirstMacro, [Q] = Program, [Esc] = Off });
        Assert.Equal((null, 5), (status.Problem, Device.Writes));
        var expected = Original.Fn[0];
        foreach (var (slot, action) in new[] { (F5, Sleep), (F12, Shutdown), (W, FirstMacro), (Q, Program), (Esc, Off) }) action.CopyTo(expected, slot * 4);
        Assert.Equal(expected, Device.Fn[0]);
        Assert.Equal(Original.Fn[1], Device.Fn[1]);
        Assert.Equal(Original.Actions[0], Device.Actions[0]);
        Assert.NotNull(status.Table);

        _service = NewService();
        _service.QueryKeys();
        Assert.Null(_service.ChangeFn(new Dictionary<int, byte[]> { [F5] = NextProfile }).Problem);
        status = _service.RestoreFn();
        Assert.Equal((null, null), (status.Problem, status.FnBackup));
        Assert.Equal(Original.Fn[0], Device.Fn[0]);
        Assert.Empty(Files());
    }

    [Fact]
    public void Fn_uses_the_set_that_is_on_and_respects_mac()
    {
        Device.FnLayer = 1;
        _service.QueryKeys();
        Assert.Null(_service.ChangeFn(new Dictionary<int, byte[]> { [F5] = Sleep }).Problem);
        Assert.Equal(Original.Fn[0], Device.Fn[0]);
        Assert.Equal(Sleep, Device.Fn[1][(F5 * 4)..(F5 * 4 + 4)]);
        Assert.Contains("fn-2.json", Files());
        Device.FnLayer = 0; // Cambió con el teclado: es otro juego, así que hay que volver a mirarlo.
        Assert.Contains("cambiaron", _service.ChangeFn(new Dictionary<int, byte[]> { [F5] = Off }).Problem);
        Device.System = 1;
        Assert.Null(_service.QueryKeys().Fn);
        Assert.Contains("Mac", _service.ChangeFn(new Dictionary<int, byte[]> { [F5] = Off }).Problem);
        Assert.Equal(1, Device.Writes);
    }

    [Fact]
    public void Fn_only_accepts_what_the_app_offers()
    {
        _service.QueryKeys();
        foreach (var bad in new byte[][] { [2, 0x83, 0, 0], [9, 3, 0, 0], [9, 0, 8, 0], [10, 1, 0, 0], [8, 0, 1, 0], [13, 9, 0, 0] })
            Assert.Throws<ArgumentException>(() => _service.ChangeFn(new Dictionary<int, byte[]> { [F5] = bad }));
        Assert.Contains("Fn", _service.ChangeFn(new Dictionary<int, byte[]> { [KeyActions.FnSlot] = Off }).Problem);
        // Restablecer el teclado solo está donde venía.
        Assert.Throws<ArgumentException>(() => _service.ChangeFn(new Dictionary<int, byte[]> { [F5] = [10, 2, 0, 0] }));
        Assert.Equal(0, Device.Writes);
    }

    [Fact]
    public void A_bare_key_only_turns_the_pc_off_when_held()
    {
        _service.QueryKeys();
        Dictionary<int, KeyDuty> With(KeyDuty duty) => new() { [F12] = duty };
        Assert.Throws<ArgumentException>(() => _service.ChangeActions(With(new(Shutdown))));
        Assert.Throws<ArgumentException>(() => _service.ChangeActions(With(new(KeyActions.Factory(F12), KeyRole.TapHold, Shutdown, 500))));
        Assert.Throws<ArgumentException>(() => _service.ChangeActions(With(new(FirstMacro, KeyRole.TapHold, KeyActions.Factory(F12), 500))));
        Assert.Throws<ArgumentException>(() => _service.ChangeActions(With(new(FirstMacro, KeyRole.Repeat))));
        Assert.Null(_service.ChangeActions(With(new(Shutdown, KeyRole.TapHold, KeyActions.Factory(F12), 1000))).Problem);
        Assert.Null(_service.ChangeActions(new Dictionary<int, KeyDuty> { [W] = new([9, 2, 7, 0]), [Q] = new(Program) }).Problem);
        Assert.Null(_service.RestoreActions().Problem);
        Assert.Equal(Original.Actions[0], Device.Actions[0]);
    }

    // Frecuencia.

    [Fact]
    public void The_rate_changes_and_remembers_the_first_one()
    {
        Assert.Equal(1, _service.QueryKeys().Rate);
        var status = _service.ChangeRate(0); // 8000 contesta igual que la pregunta.
        Assert.Equal((null, 0, (byte)0), (status.Problem, status.Rate, Device.Rate));
        status = _service.ChangeRate(3);
        Assert.Equal((null, 3, (byte)1), (status.Problem, status.Rate, status.RateBackup!.Before[0]));
        status = _service.ChangeRate(1);
        Assert.Equal((null, 1), (status.Problem, status.Rate));
        Assert.Null(status.RateBackup);
        Assert.Equal(3, Device.Writes);
        Assert.Null(_service.ChangeRate(1).Problem);
        Assert.Equal(3, Device.Writes);
        Device.DamageKeys = true;
        Assert.True(_service.ChangeRate(2).Unverified);
        Assert.Throws<ArgumentOutOfRangeException>(() => _service.ChangeRate(7));
    }

    // Perfiles.

    static Dictionary<int, KeySetting> Slow => new() { [W] = new(300, 300, false, 0, 0, 0, 60) };

    [Fact]
    public void Each_profile_keeps_its_keys()
    {
        _service.QueryKeys();
        Assert.Null(_service.ChangeKeys(Slow).Problem);
        Assert.Null(_service.ChangeActions(new Dictionary<int, KeyDuty> { [Q] = new(Off) }).Problem);
        var status = _service.ChangeProfile(3);
        Assert.Equal((null, 3, Lighting.Original), (status.Problem, status.Profile, status.Lighting));
        Assert.Contains("no se guardó nada", _service.ChangeActions(new Dictionary<int, KeyDuty> { [Q] = new(Off) }).Problem);
        var keys = _service.QueryKeys();
        Assert.Equal((3, 90, null, null), (keys.Profile, keys.Table!.At(W).Press, keys.Backup, keys.ActionBackup));
        Assert.Equal(KeyActions.Factory(Q), keys.Actions!.At(Q));
        Assert.Equal(1, _service.ChangeProfile(1).Profile);
        keys = _service.QueryKeys();
        Assert.Equal((1, 300), (keys.Profile, keys.Table!.At(W).Press));
        Assert.Equal(Off, keys.Actions!.At(Q));
        Assert.NotNull(keys.Backup);
        Assert.Throws<ArgumentOutOfRangeException>(() => _service.ChangeProfile(5));
    }

    [Fact]
    public void The_light_and_its_backup_follow_the_profile()
    {
        byte[] effect = [4, 2, 4, 8, 250, 255, 250];
        Assert.Equal(Lighting.Ours, _service.Show(effect).Lighting);
        var status = _service.ChangeProfile(2);
        Assert.Equal((Lighting.Ours, true, true, 2), (status.Lighting, status.CanWrite, status.CanRestore, status.Backup!.Profile));
        var (_, plan) = _service.Prepare(restore: true);
        Assert.Null(_service.Restore(plan!.Id, keepMode: false).Problem);
        Assert.Equal(Original.Mode, Device.Mode);
    }

    [Fact]
    public void If_each_profile_had_its_own_light_the_backup_stays_with_its_profile()
    {
        Device.LightPerProfile = true;
        Assert.Equal(Lighting.Ours, _service.Show([4, 2, 4, 8, 250, 255, 250]).Lighting);
        var status = _service.ChangeProfile(2);
        Assert.Equal((Lighting.OtherProfile, false, 1), (status.Lighting, status.CanWrite, status.Backup!.Profile));
    }

    [Fact]
    public void A_profile_changed_with_the_keyboard_is_noticed()
    {
        _service.QueryKeys();
        Device.Profile = 1;
        Assert.Contains("perfil", _service.ChangeKeys(Slow).Problem);
        Assert.Contains("perfil", _service.ChangeFn(new Dictionary<int, byte[]> { [F5] = Off }).Problem);
        Assert.Contains("perfil", _service.ChangeRate(3).Problem);
        Assert.Equal(0, Device.Writes);
        // Al perfil que ya está puesto no se escribe nada.
        Assert.Equal((null, 2), (_service.ChangeProfile(2).Problem, Device.Profile + 1));
        Assert.Equal(0, Device.Writes);
    }

    [Fact]
    public void The_next_profile_key_in_the_middle_of_a_change_never_reaches_the_other_profile()
    {
        _service.QueryKeys();
        Device.NextProfileAtWrite = 1;
        var problem = _service.ChangeActions(new Dictionary<int, KeyDuty> { [Q] = new([0, 0, 41, 0], KeyRole.Latch) });
        Assert.Contains("perfil", problem.Problem);
        Assert.True(problem.Unverified);
        Assert.Equal((1, 0, 1), (Device.Profile, Device.KeySaves, Device.Writes));
        Assert.True(File.Exists(Path.Combine(_folder, "acciones-perfil-1.json")));
    }

    [Fact]
    public void Keys_with_something_unknown_are_not_touched()
    {
        Device.Fn[0][F5 * 4] = 77;
        Device.Actions[0][Q * 4] = 77;
        _service.QueryKeys();
        Assert.Contains("otro programa", _service.ChangeFn(new Dictionary<int, byte[]> { [F5] = Off }).Problem);
        Assert.Contains("otro programa", _service.ChangeActions(new Dictionary<int, KeyDuty> { [Q] = new(Off) }).Problem);
        Assert.Equal((0, 0), (Device.Writes, Files().Length));
    }

    [Fact]
    public void Damaged_backups_stop_every_change()
    {
        _service.QueryKeys();
        _service.QueryMacros();
        Directory.CreateDirectory(_folder);
        foreach (var name in new[] { "fn-1", "macros", "frecuencia" }) File.WriteAllText(Path.Combine(_folder, name + ".json"), "{}");
        Assert.Contains("respaldo", _service.ChangeFn(new Dictionary<int, byte[]> { [F5] = Off }).Problem);
        Assert.Contains("respaldo", _service.ChangeMacros(new Dictionary<int, Macro?> { [0] = null }).Problem);
        Assert.Contains("respaldo", _service.ChangeRate(3).Problem);
        File.WriteAllText(Path.Combine(_folder, "activo.json"), "{}");
        Assert.NotNull(_service.ChangeProfile(2).Problem);
        Assert.Equal(0, Device.Writes);
    }
}
