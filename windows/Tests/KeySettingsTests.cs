using EitoRgb.Core;
using Xunit;

namespace EitoRgb.Tests;

/// <summary>Activación y Rapid Trigger contra el teclado simulado, que empieza con los valores leídos en el de Eito.</summary>
public sealed class KeySettingsTests : IDisposable
{
    const int W = 14, A = 9, D = 21, E = 20;
    static readonly KeySetting Letter = new(118, 202, false, 0, 0, 0, 60);
    readonly string _folder = Path.Combine(Path.GetTempPath(), "eito-pruebas-" + Guid.NewGuid().ToString("N"));
    readonly SimulatedKeyboard _keyboard = new();
    LightingService _service;

    public KeySettingsTests() => _service = NewService();

    public void Dispose()
    {
        Device.Discovery = Discovery.Single;
        _service.Shutdown();
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    SimulatedKeyboard.State Device => _keyboard.Data;
    BackupStore Backups => new(_folder);
    LightingService NewService() => new(_keyboard, Backups, Pacer.None) { CheckPeriod = .05 };
    string[] History => Directory.Exists(Path.Combine(_folder, "Historial")) ? Directory.GetFiles(Path.Combine(_folder, "Historial")) : [];

    static Dictionary<int, KeySetting> Change(KeySetting setting, params int[] slots) => slots.ToDictionary(slot => slot, _ => setting);

    void AssertKeys(Dictionary<byte, byte[]> expected)
    {
        Assert.All(expected, column => Assert.Equal(column.Value, Device.Keys[column.Key]));
        Assert.All(expected, column => Assert.Equal(column.Value, Device.SavedKeys[column.Key]));
    }

    [Fact]
    public void Reading_changes_nothing_and_shows_what_the_keyboard_has()
    {
        var status = _service.QueryKeys();
        Assert.Equal((Connection.Ready, 1, null), (status.Connection, status.Profile, status.Backup));
        Assert.Equal(Letter, status.Table!.At(E));
        Assert.Equal(new KeySetting(90, 90, true, 30, 30, 0, 60), status.Table.At(W));
        Assert.Equal((D, A), (status.Table.At(A).Partner, status.Table.At(D).Partner));
        Assert.Equal((KeyRole.Snap, KeyRole.Snap, KeyRole.Normal), (status.Table.RoleAt(A), status.Table.RoleAt(D), status.Table.RoleAt(W)));
        Assert.Equal(0, Device.Writes);
        Assert.False(Directory.Exists(_folder));
    }

    [Fact]
    public void A_change_only_touches_the_chosen_keys_and_can_be_undone()
    {
        var original = new SimulatedKeyboard.State().Keys;
        _service.QueryKeys();
        var setting = new KeySetting(40, 40, true, 20, 24, 4, 30);
        var status = _service.ChangeKeys(new Dictionary<int, KeySetting> { [E] = setting, [A] = setting with { Partner = D } });
        Assert.Null(status.Problem);
        Assert.Equal((setting, setting with { Partner = D }, KeyRole.Snap), (status.Table!.At(E), status.Table.At(A), status.Table.RoleAt(A)));
        Assert.Equal((1, 5 * 5 + 2 * 3), (Device.KeySaves, Device.Writes)); // Siete columnas enteras, guardadas una vez.
        Assert.Equal(135, Device.Keys[7][A]);
        Assert.Equal(128, Device.Keys[7][E]);
        foreach (var (column, before) in original)
        {
            var (width, now) = (KeyTable.WidthOf((KeyColumn)column), Device.SavedKeys[column]);
            for (var at = 0; at < now.Length; at++)
                if (at / width is not (E or A)) Assert.Equal(before[at], now[at]); // También las posiciones que no son teclas.
        }
        AssertKeys(Device.Keys);
        Assert.True(File.Exists(Path.Combine(_folder, "teclas-perfil-1.json")));
        Assert.Equal(new SimulatedKeyboard.State().Mode, Device.Mode);

        _service.ChangeKeys(Change(Letter, W)); // Otro cambio no olvida lo del principio.
        Assert.Equal(90, status.Backup!.Before.At(W).Press);
        _service = NewService();
        Assert.Equal(Letter, _service.QueryKeys().Backup!.Before.At(E));
        status = _service.RestoreKeys();
        Assert.Equal((null, null), (status.Problem, status.Backup));
        AssertKeys(original);
        Assert.False(File.Exists(Path.Combine(_folder, "teclas-perfil-1.json")));
        Assert.Contains("teclas-restauradas", Assert.Single(History));
    }

    [Fact]
    public void Snap_pairs_are_added_removed_and_undone()
    {
        const int S = 15;
        var original = new SimulatedKeyboard.State().Keys;
        KeySetting At(int slot) => _service.QueryKeys().Table!.At(slot);
        Dictionary<int, KeySetting> Pair(int a, int? b, int c, int? d) => new() { [a] = At(a) with { Partner = b }, [c] = At(c) with { Partner = d } };
        Assert.Null(_service.ChangeKeys(Pair(W, S, S, W)).Problem);
        Assert.Equal((0x87, 0x87, S, W), (Device.SavedKeys[7][W], Device.SavedKeys[7][S], Device.SavedKeys[9][W], Device.SavedKeys[9][S]));
        Assert.Equal((1, 2 + 3), (Device.KeySaves, Device.Writes)); // Las dos parejas, tecla por tecla, y la función.
        Assert.Null(_service.ChangeKeys(Pair(A, null, D, null)).Problem);
        Assert.Equal((0, 0, 255, 255), (Device.SavedKeys[7][A] & 7, Device.SavedKeys[7][D] & 7, Device.SavedKeys[9][A], Device.SavedKeys[9][D]));

        // Una pareja a medias no se guarda.
        var writes = Device.Writes;
        Assert.Contains("dos teclas", _service.ChangeKeys(new Dictionary<int, KeySetting> { [E] = At(E) with { Partner = W } }).Problem);
        Assert.Contains("dos teclas", _service.ChangeKeys(new Dictionary<int, KeySetting> { [W] = At(W) with { Partner = null } }).Problem);
        Assert.Contains("dos teclas", _service.ChangeKeys(new Dictionary<int, KeySetting> { [E] = At(E) with { Partner = E } }).Problem);
        Assert.Contains("dos teclas", _service.ChangeKeys(Pair(E, KeyActions.FnSlot, KeyActions.FnSlot, E)).Problem);
        Assert.Contains("dos teclas", _service.ChangeKeys(Pair(W, E, E, W)).Problem); // S seguiría esperando a W.
        foreach (var set in new[] { Device.Keys, Device.SavedKeys }) set[7][E] = 3;
        Assert.Contains("otra función", _service.ChangeKeys(Pair(E, A, A, E)).Problem);
        foreach (var set in new[] { Device.Keys, Device.SavedKeys }) set[7][E] = 0;
        Assert.Equal(writes, Device.Writes);

        _service.QueryKeys();
        Assert.Null(_service.RestoreKeys().Problem);
        AssertKeys(original);
    }

    [Fact]
    public void Undoing_does_not_leave_half_a_pair()
    {
        Dictionary<int, KeySetting> alone = new() { [A] = _service.QueryKeys().Table!.At(A) with { Partner = null }, [D] = _service.QueryKeys().Table!.At(D) with { Partner = null } };
        Assert.Null(_service.ChangeKeys(alone).Problem);
        byte[] control = [0, 0, 0xE0, 0], escape = [0, 0, 0x29, 0];
        Assert.Null(_service.ChangeActions(new Dictionary<int, KeyDuty> { [A] = new(control, KeyRole.TapHold, escape, 200) }).Problem);
        Assert.Null(_service.RestoreKeys().Problem);
        Assert.Equal((0x83, 0x80, 255), (Device.SavedKeys[7][A], Device.SavedKeys[7][D], Device.SavedKeys[9][D])); // A conserva sus dos funciones.
    }

    [Fact]
    public void Only_the_columns_that_change_are_sent()
    {
        _service.QueryKeys();
        _service.ChangeKeys(Change(Letter with { Press = 100 }, E));
        Assert.Equal((1, 5), (Device.KeySaves, Device.Writes));
        var status = _service.ChangeKeys(Change(Letter with { Press = 100 }, E)); // Ya está así.
        Assert.Null(status.Problem);
        Assert.Equal(5, Device.Writes);
    }

    [Fact]
    public void Nothing_is_written_without_a_recent_reading()
    {
        Assert.Contains("no se guardó nada", _service.ChangeKeys(Change(Letter, W)).Problem);
        Device.Keys[0][E * 2] = 77; // GearHub cambió algo después de la lectura.
        var status = _service.ChangeKeys(Change(Letter, W));
        Assert.Contains("cambiaron", status.Problem);
        Assert.Equal(77, status.Table!.At(E).Press); // Se enseña lo nuevo, y ahora sí se puede.
        Assert.Equal(0, Device.Writes);
        Assert.False(File.Exists(Path.Combine(_folder, "teclas-perfil-1.json")));
        Assert.Null(_service.ChangeKeys(Change(Letter, W)).Problem);
        Assert.Contains("Cambió", new KeyboardException(Fault.Changed, "Cambió").Message);
    }

    [Fact]
    public void Impossible_values_are_rejected_before_writing()
    {
        _service.QueryKeys();
        foreach (var bad in new[] { Letter with { Press = 19 }, Letter with { Press = 661 }, Letter with { Release = 5 }, Letter with { Rapid = true },
                     Letter with { Rapid = true, RapidPress = 1, RapidRelease = 30 }, Letter with { RapidPress = 401 }, Letter with { BottomDeadZone = 201 },
                     Letter with { TopDeadZone = -1 }, Letter with { TopDeadZone = 118 }, Letter with { Press = 601, Release = 601 } })
            Assert.False(string.IsNullOrEmpty(_service.ChangeKeys(Change(bad, W)).Problem), bad.ToString());
        Assert.Throws<ArgumentException>(() => _service.ChangeKeys(Change(Letter, 10))); // No es una tecla.
        Assert.Equal(0, Device.Writes);
        Assert.False(Directory.Exists(_folder));
        Assert.Null(_service.ChangeKeys(Change(Letter with { Press = 20, Release = 660, BottomDeadZone = 0 }, W)).Problem);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(10)]
    public void Unplugging_in_the_middle_keeps_the_backup_and_never_retries(int write)
    {
        var original = new SimulatedKeyboard.State().Keys;
        _service.QueryKeys();
        Device.UnplugAtWrite = write;
        var status = _service.ChangeKeys(Change(new(40, 40, false, 0, 0, 0, 60), E, W));
        Assert.True(status.Unverified);
        Assert.Contains("conexión", status.Problem);
        Assert.Equal(write, Device.Writes);
        Device.Discovery = Discovery.Single;
        AssertKeys(original); // Sin la última página, el teclado vuelve a lo guardado.
        status = _service.QueryKeys();
        Assert.Equal(90, status.Backup!.Before.At(W).Press);
        Assert.Null(_service.RestoreKeys().Problem);
        AssertKeys(original);
    }

    [Fact]
    public void A_wrong_result_is_reported_and_can_be_undone()
    {
        var original = new SimulatedKeyboard.State().Keys;
        _service.QueryKeys();
        Device.DamageKeys = true;
        var status = _service.ChangeKeys(Change(Letter, W));
        Assert.True(status.Unverified);
        Assert.Contains("No quedó como se envió", status.Problem);
        Assert.Null(status.Table);
        Device.DamageKeys = false;
        Assert.Contains("cambiaron", _service.RestoreKeys().Problem); // Primero hay que ver cómo quedó.
        Assert.Null(_service.RestoreKeys().Problem);
        AssertKeys(original);
        Assert.Equal(2, History.Length); // Lo que no era nuestro también quedó guardado.
    }

    [Fact]
    public void Each_profile_has_its_own_backup()
    {
        _service.QueryKeys();
        _service.ChangeKeys(Change(Letter, W));
        Device.Profile = 1;
        Assert.Null(_service.QueryKeys().Backup);
        Assert.Contains("No hay ajustes", _service.RestoreKeys().Problem);
        _service.ChangeKeys(Change(Letter with { Partner = D }, A));
        Assert.Equal(2, Directory.GetFiles(_folder, "teclas-perfil-*.json").Length);
        Assert.Equal((2, true), (_service.QueryKeys().Backup!.Profile, _service.QueryKeys().Backup!.Before.At(A).Rapid));
    }

    [Fact]
    public void Another_scale_a_busy_keyboard_or_a_damaged_backup_stop_it()
    {
        Device.Precision = 0;
        Assert.Equal(Connection.Incompatible, _service.QueryKeys().Connection);
        Device.Precision = 1;
        Device.Interference = true;
        Assert.Equal(Connection.Busy, _service.QueryKeys().Connection);
        Device.Interference = false;
        Directory.CreateDirectory(_folder);
        var file = Path.Combine(_folder, "teclas-perfil-1.json");
        foreach (var bad in new[] { "", "{", "null", "{}" })
        {
            File.WriteAllText(file, bad);
            Assert.Contains("no es válido", _service.QueryKeys().Problem);
            Assert.Contains("no es válido", _service.ChangeKeys(Change(Letter, W)).Problem);
        }
        Assert.Equal(0, Device.Writes);
        Assert.Equal("{}", File.ReadAllText(file));
    }

    [Fact]
    public void The_live_light_goes_on_while_the_keys_change()
    {
        _service.StartLive(new ScreenSource(new(ScreenStyle.Average, null, 0, 0, 1), _ => throw new InvalidOperationException("sin pantalla")));
        Assert.True(SpinWait.SpinUntil(() => Device.Live > 2, 5000));
        _service.QueryKeys();
        Assert.Null(_service.ChangeKeys(Change(Letter, W)).Problem);
        var seen = Device.Live;
        Assert.True(SpinWait.SpinUntil(() => Device.Live > seen + 3, 5000));
        Assert.Equal(118, Device.SavedKeys[0][W * 2]);
        _service.StopLive();
        Assert.Equal(new SimulatedKeyboard.State().Mode, Device.Mode);
        Assert.Null(_service.RestoreKeys().Problem);
    }
}
