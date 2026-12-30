using EitoRgb.Core;
using Xunit;

namespace EitoRgb.Tests;

/// <summary>Efectos, imágenes guardadas y vuelta atrás, contra un teclado simulado que falla de todas las formas previstas.</summary>
public sealed class LightingTests : IDisposable
{
    const int Slot5 = Protocol.EitoSlot;
    static readonly byte[] Original = [15, 2, 4, 8, 250, 255, 250], Meteors = [18, 1, 4, 8, 250, 255, 250], Outside = [4, 1, 3, 8, 1, 2, 3];
    static readonly byte[] Black = new byte[Protocol.PictureLength];
    readonly string _folder = Path.Combine(Path.GetTempPath(), "eito-pruebas-" + Guid.NewGuid().ToString("N"));
    readonly SimulatedKeyboard _keyboard = new();
    LightingService _service;

    public LightingTests() => _service = NewService();
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    SimulatedKeyboard.State Device => _keyboard.Data;
    BackupStore Backups => new(_folder);
    LightingService NewService() => new(_keyboard, Backups, Pacer.None);
    string[] History => Directory.Exists(Path.Combine(_folder, "Historial")) ? Directory.GetFiles(Path.Combine(_folder, "Historial")) : [];

    static byte[] Picture(byte seed = 1)
    {
        var picture = new byte[Protocol.PictureLength];
        foreach (var slot in Protocol.KeySlots)
            for (var c = 0; c < 3; c++) picture[slot * 3 + c] = (byte)(seed + slot * 2 + c);
        return picture;
    }

    KeyboardStatus Save(byte[] picture, int slot = Slot5, List<Progress>? progress = null)
    {
        var (status, plan) = _service.Prepare(restore: false);
        Assert.True(plan is not null, $"{status.Lighting} {status.Problem}");
        return _service.Save(plan.Id, slot, picture, progress is null ? null : progress.Add);
    }

    KeyboardStatus Restore(bool keepMode = false, List<Progress>? progress = null)
    {
        var (status, plan) = _service.Prepare(restore: true);
        Assert.True(plan is not null, $"{status.Lighting} {status.Problem}");
        return _service.Restore(plan.Id, keepMode, progress is null ? null : progress.Add);
    }

    static byte[][] Copy(byte[][] pictures) => [.. pictures.Select(p => p.ToArray())];

    void AssertDevice(byte[] mode, params (int Slot, byte[] Picture)[] pictures)
    {
        Assert.Equal(mode, Device.Mode);
        var expected = new SimulatedKeyboard.State().Pictures;
        foreach (var (slot, picture) in pictures) expected[slot] = picture;
        for (var slot = 0; slot < 5; slot++) Assert.Equal(expected[slot], Device.Pictures[slot]);
    }

    void AssertOriginal()
    {
        AssertDevice(Original);
        Assert.Null(Backups.ReadActive());
    }

    [Fact]
    public void Query_reads_without_writing()
    {
        var status = _service.Query();
        Assert.Equal((Connection.Ready, Lighting.Original, true, false, LiveState.Off), (status.Connection, status.Lighting, status.CanWrite, status.CanRestore, status.Live));
        Assert.Equal(1, status.Profile);
        Assert.Equal(Original, status.Mode);
        Assert.Equal(Device.Pictures, status.Pictures);
        Assert.NotNull(_service.Prepare(false).Plan);
        Assert.Null(_service.Prepare(true).Plan);
        Assert.Equal(0, Device.Writes);
        Assert.False(Directory.Exists(_folder));
    }

    [Fact]
    public void An_effect_is_one_write_and_the_first_light_is_remembered()
    {
        var status = _service.Show(Meteors);
        Assert.Equal((Lighting.Ours, true, true), (status.Lighting, status.CanWrite, status.CanRestore));
        Assert.Equal(1, Device.Writes);
        Assert.Equal(Meteors, status.Mode);
        byte[] snow = [17, 0, 4, 7, 0, 90, 255];
        _service.Show(snow);
        _service.Show(snow); // Ya está puesto: no se escribe otra vez.
        Assert.Equal(2, Device.Writes);
        AssertDevice(snow);
        Assert.Equal(Original, Backups.ReadActive()!.Mode);
        Assert.Equal(snow, Backups.ReadActive()!.Last);

        _service = NewService(); // Como cerrar y volver a abrir la aplicación.
        Assert.Equal(Lighting.Ours, _service.Query().Lighting);
        Assert.Equal(Lighting.Original, Restore().Lighting);
        AssertOriginal();
        Assert.Equal(3, Device.Writes);
        Assert.Single(History);
    }

    [Fact]
    public void The_effect_that_is_already_there_changes_nothing()
    {
        Assert.Equal(Lighting.Original, _service.Show(Original).Lighting);
        Assert.Equal(0, Device.Writes);
        Assert.False(Directory.Exists(_folder));
        Assert.All(new byte[] { 21, 22 }, id => Assert.Throws<ArgumentException>(() => _service.Show([id, 4, 4, 0, 250, 255, 250])));
        Assert.Throws<ArgumentException>(() => _service.Show([20, 0, 4, 0, 0, 0, 0]));
    }

    [Fact]
    public void Choosing_the_first_effect_again_leaves_only_the_backup_to_close()
    {
        _service.Show(Meteors);
        var status = _service.Show(Original);
        Assert.Equal((Lighting.AlreadyRestored, true), (status.Lighting, status.CanRestore));
        var writes = Device.Writes;
        Restore();
        AssertOriginal();
        Assert.Equal(writes, Device.Writes);
    }

    [Fact]
    public void Save_and_restore_after_restart()
    {
        var progress = new List<Progress>();
        var status = Save(Picture(), progress: progress);
        Assert.Equal((Lighting.Ours, true, true), (status.Lighting, status.CanWrite, status.CanRestore));
        AssertDevice(Protocol.PictureMode(Slot5), (Slot5, Picture()));
        Assert.Equal(8, Device.Writes);
        Assert.Equal(progress[^1].Total, progress[^1].Step);
        var backup = Backups.ReadActive()!;
        Assert.Equal(Original, backup.Mode);
        Assert.Equal(Device.Pictures[0], backup.UserPicture);
        Assert.Equal(Black, backup.Picture(Slot5)!.Before);

        _service = NewService();
        Assert.Equal(Lighting.Ours, _service.Query().Lighting);
        progress.Clear();
        Assert.Equal(Lighting.Original, Restore(progress: progress).Lighting);
        Assert.Equal(progress[^1].Total, progress[^1].Step);
        AssertOriginal();
        Assert.Single(History);
    }

    [Fact]
    public void Several_pictures_and_effects_go_back_together()
    {
        Device.Pictures[2] = Picture(40); // El patrón 3 ya tenía algo.
        Save(Picture(1));
        Save(Picture(2), slot: 2);
        _service.Show(Meteors);
        Save(Picture(3), slot: 1);
        _service.Show(Protocol.PictureMode(2));
        AssertDevice(Protocol.PictureMode(2), (1, Picture(3)), (2, Picture(2)), (4, Picture(1)));
        Assert.Equal(Original, Backups.ReadActive()!.Mode);
        Assert.Equal(Picture(40), Backups.ReadActive()!.Picture(2)!.Before);
        Assert.Empty(History);
        Restore();
        AssertDevice(Original, (2, Picture(40)));
        Assert.Null(Backups.ReadActive());
    }

    [Fact]
    public void Replacing_restores_first_and_keeps_the_true_original()
    {
        Save(Picture());
        var (writes, progress) = (Device.Writes, new List<Progress>());
        Assert.Equal(Lighting.Ours, Save(Picture(9), progress: progress).Lighting);
        Assert.Equal(progress[^1].Total, progress[^1].Step);
        AssertDevice(Protocol.PictureMode(Slot5), (Slot5, Picture(9)));
        Assert.Equal(Original, Backups.ReadActive()!.Mode);
        Assert.Equal(Black, Backups.ReadActive()!.Picture(Slot5)!.Before);
        Assert.Equal(1 + 7 + 7 + 1, Device.Writes - writes); // Luz de antes, patrón vacío, imagen nueva y mostrarla.
        Restore();
        AssertOriginal();
    }

    [Fact]
    public void The_same_picture_is_only_shown()
    {
        Save(Picture());
        _service.Show(Meteors);
        var (writes, progress) = (Device.Writes, new List<Progress>());
        Save(Picture(), progress: progress);
        Assert.Equal(1, Device.Writes - writes);
        Assert.Equal(progress[^1].Total, progress[^1].Step);
        AssertDevice(Protocol.PictureMode(Slot5), (Slot5, Picture()));
        Restore();
        AssertOriginal();
    }

    /// <summary>El usuario ya mostraba su propia imagen en el patrón que se va a usar.</summary>
    [Fact]
    public void A_picture_on_display_is_hidden_while_it_changes_and_comes_back()
    {
        byte[] mine = [13, 4, 2, Slot5 << 4, 0, 200, 200];
        Device.Pictures[Slot5] = Picture(50);
        Device.Mode = [.. mine];
        Save(Picture());
        AssertDevice(Protocol.PictureMode(Slot5), (Slot5, Picture()));
        Assert.Equal(1 + 7 + 1, Device.Writes);
        Save(Picture(2));
        Assert.Equal(mine, Backups.ReadActive()!.Mode);
        Assert.Equal(Picture(50), Backups.ReadActive()!.Picture(Slot5)!.Before);
        Restore();
        AssertDevice(mine, (Slot5, Picture(50)));
        Assert.Null(Backups.ReadActive());
    }

    [Fact]
    public void Stored_pictures_can_be_shown_but_not_an_empty_one()
    {
        var status = _service.Show(Protocol.PictureMode(0));
        Assert.Equal((Lighting.Ours, 1), (status.Lighting, Device.Writes));
        status = _service.Show(Protocol.PictureMode(3));
        Assert.Contains("vacío", status.Problem);
        Assert.Equal(1, Device.Writes);
        Restore();
        AssertOriginal();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void Pattern_1_is_never_written(int slot)
    {
        var plan = _service.Prepare(false).Plan!;
        Assert.Throws<ArgumentOutOfRangeException>(() => _service.Save(plan.Id, slot, Picture()));
        Assert.Equal(0, Device.Writes);
    }

    [Fact]
    public void A_plan_works_once_and_only_for_its_purpose()
    {
        var plan = _service.Prepare(false).Plan!;
        _service.Save(plan.Id, Slot5, Picture());
        var writes = Device.Writes;
        Assert.Contains("caducó", _service.Save(plan.Id, Slot5, Picture(2)).Problem);
        Assert.Contains("caducó", _service.Save(Guid.NewGuid(), Slot5, Picture(2)).Problem);
        Assert.Contains("caducó", _service.Restore(_service.Prepare(false).Plan!.Id, false).Problem);
        Assert.Contains("caducó", _service.Save(_service.Prepare(true).Plan!.Id, Slot5, Picture(2)).Problem);
        foreach (var interruption in new Action[] { _service.Discard, () => _service.Query() })
        {
            plan = _service.Prepare(false).Plan!;
            interruption();
            Assert.Contains("caducó", _service.Save(plan.Id, Slot5, Picture(2)).Problem);
        }
        Assert.Equal(writes, Device.Writes);
    }

    [Fact]
    public void A_plan_expires()
    {
        var clock = new Clock();
        var service = new LightingService(_keyboard, Backups, Pacer.None, clock);
        var plan = service.Prepare(false).Plan!;
        clock.Now += TimeSpan.FromMinutes(6);
        Assert.Contains("caducó", service.Save(plan.Id, Slot5, Picture()).Problem);
        Assert.Equal(0, Device.Writes);
    }

    sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Theory]
    [InlineData(Discovery.Absent, Connection.Absent)]
    [InlineData(Discovery.Multiple, Connection.Multiple)]
    [InlineData(Discovery.Incompatible, Connection.Incompatible)]
    public void Without_a_single_R82_nothing_is_sent(Discovery found, Connection expected)
    {
        Device.Discovery = found;
        foreach (var status in new[] { _service.Query(), _service.Show(Meteors), _service.StopLive() })
        {
            Assert.Equal((expected, false, false), (status.Connection, status.CanWrite, status.CanRestore));
            Assert.NotNull(status.Problem);
        }
        Assert.Null(_service.Prepare(false).Plan);
        Assert.Equal(0, Device.Reads + Device.Writes);
    }

    [Fact]
    public void Busy_or_wrong_firmware_is_reported()
    {
        Device.Busy = true;
        Assert.Equal(Connection.Busy, _service.Query().Connection);
        Device.Busy = false;
        Device.Model = 27;
        Assert.Equal(Connection.Incompatible, _service.Query().Connection);
        Assert.Equal(Connection.Incompatible, _service.Show(Meteors).Connection);
        Assert.Null(_service.Prepare(false).Plan);
        Assert.Equal(0, Device.Writes);
    }

    [Fact]
    public void Mixed_answers_from_another_program_are_noticed()
    {
        Device.Interference = true;
        for (var n = 0; n < 7; n++)
        {
            foreach (var status in new[] { _service.Query(), _service.Show(Meteors) })
            {
                Assert.Equal((Connection.Busy, false), (status.Connection, status.CanWrite));
                Assert.Contains("GearHub", status.Problem);
            }
            Device.Reads = n;
        }
        Assert.Equal(0, Device.Writes);
    }

    [Fact]
    public void Unsupported_active_mode_blocks_writing()
    {
        Device.Mode = [20, 0, 4, 0, 0, 0, 0];
        var status = _service.Query();
        Assert.Equal((Lighting.UnsupportedMode, false), (status.Lighting, status.CanWrite));
        _service.Show(Meteors);
        Assert.Null(_service.Prepare(false).Plan);
        Assert.Equal(0, Device.Writes);
    }

    [Fact]
    public void Changes_between_preparing_and_confirming_cancel()
    {
        foreach (var change in new Action[] { () => Device.Profile = 1, () => { Device.Profile = 0; Device.Mode[2] = 1; },
                     () => { Device.Mode[2] = 4; Device.Pictures[4][0] = 7; }, () => { Device.Pictures[4][0] = 0; Device.Pictures[2][9] = 7; } })
        {
            var plan = _service.Prepare(false).Plan!;
            change();
            var status = _service.Save(plan.Id, Slot5, Picture());
            Assert.Equal((Connection.Failed, Lighting.Unknown), (status.Connection, status.Lighting));
        }
        Assert.Equal(0, Device.Writes);
        Assert.Null(Backups.ReadActive());
    }

    /// <summary>El cable se suelta en cada una de las escrituras de cada operación, y siempre se puede volver al principio.</summary>
    [Theory]
    [InlineData("guardar", 8)]
    [InlineData("guardar sobre la que se ve", 9)]
    [InlineData("reemplazar", 16)]
    [InlineData("efecto", 1)]
    [InlineData("restaurar", 15)]
    public void Unplugging_at_any_write_can_be_undone(string operation, int writes)
    {
        byte[] mine = [13, 4, 2, Slot5 << 4, 0, 200, 200];
        var shown = operation == "guardar sobre la que se ve";
        for (var at = 1; at <= writes; at++)
        {
            Device.Mode = [.. shown ? mine : Original];
            Device.Pictures = new SimulatedKeyboard.State().Pictures;
            if (shown) Device.Pictures[Slot5] = Picture(50);
            _service = NewService();
            var before = (Mode: Device.Mode.ToArray(), Pictures: Copy(Device.Pictures));
            if (operation is "reemplazar" or "restaurar") Save(Picture());
            if (operation == "restaurar") Save(Picture(3), slot: 2);

            Device.UnplugAtWrite = Device.Writes + at;
            var failed = operation switch { "efecto" => _service.Show(Meteors), "restaurar" => Restore(), "reemplazar" => Save(Picture(9)), _ => Save(Picture()) };
            Assert.Equal((Connection.Failed, Lighting.Unverified, false), (failed.Connection, failed.Lighting, failed.CanWrite));
            Assert.Null(Device.UnplugAtWrite);
            Assert.NotNull(Backups.ReadActive());
            Assert.Equal(Connection.Absent, _service.Query().Connection);

            Device.Discovery = Discovery.Single;
            _service = NewService();
            var status = _service.Query();
            Assert.True(status.CanRestore, $"{at}: {status.Lighting}");
            Assert.NotEqual(Lighting.ChosenOutside, status.Lighting);
            Restore();
            Assert.Equal(before.Mode, Device.Mode);
            Assert.Equal(before.Pictures, Device.Pictures);
            Assert.Null(Backups.ReadActive());
        }
        // Una escritura más ya no existe: la operación termina.
        Device.UnplugAtWrite = null;
    }

    [Fact]
    public void A_partially_stored_image_is_recognised()
    {
        Save(Picture());
        Picture()[..112].CopyTo(Device.Pictures[Slot5], 0);
        Array.Clear(Device.Pictures[Slot5], 112, Protocol.PictureLength - 112);
        var status = NewService().Query();
        Assert.Equal((Lighting.Incomplete, false, true), (status.Lighting, status.CanWrite, status.CanRestore));
        Restore();
        AssertOriginal();
    }

    [Fact]
    public void Wrong_readback_never_shows_the_image_and_keeps_the_backup()
    {
        Device.CorruptReads = true;
        var status = Save(Picture());
        Assert.Equal((Lighting.Unverified, false, false), (status.Lighting, status.CanWrite, status.CanRestore));
        Assert.Equal(7, Device.Writes); // Sin mostrarla y sin reintentos.
        Assert.Equal(Original, Device.Mode);
        Assert.NotNull(Backups.ReadActive());
        Device.CorruptReads = false;
        Assert.True(_service.Query().CanRestore);
        Restore();
        AssertOriginal();
    }

    [Fact]
    public void Damage_to_another_pattern_is_detected()
    {
        var user = Device.Pictures[0].ToArray();
        Device.DamageUserPicture = true;
        var status = Save(Picture());
        Assert.Equal(Lighting.Unverified, status.Lighting);
        Assert.Contains("patrón 1", status.Problem);
        Assert.Equal(user, Backups.ReadActive()!.UserPicture);
    }

    [Fact]
    public void Brightness_or_color_changed_with_Fn_is_not_another_effect()
    {
        Save(Picture());
        Device.Mode[2] = 1;
        Assert.Equal(Lighting.Ours, _service.Query().Lighting);
        _service.Show(Meteors);
        Device.Mode = [18, 4, 1, 7, 0, 0, 255];
        Assert.Equal(Lighting.Ours, _service.Query().Lighting);
        Restore();
        AssertOriginal();
    }

    [Fact]
    public void Effect_chosen_outside_can_be_kept_or_replaced()
    {
        Save(Picture());
        Device.Mode = [.. Outside];
        Assert.Equal(Lighting.ChosenOutside, _service.Query().Lighting);
        Restore(keepMode: true);
        AssertDevice(Outside);

        Device.Mode = [.. Original];
        Save(Picture());
        Device.Mode = [.. Outside];
        Restore();
        AssertOriginal();

        // Si nadie eligió otro efecto, pedir que se conserve no deja nuestra imagen puesta.
        Save(Picture());
        Restore(keepMode: true);
        AssertOriginal();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void What_you_choose_outside_becomes_what_is_recovered(bool effect)
    {
        Save(Picture());
        Device.Mode = [.. Outside];
        if (effect) _service.Show(Meteors); else Save(Picture(5));
        Assert.Equal(Outside, Backups.ReadActive()!.Mode);
        Assert.Contains("reemplazado", Assert.Single(History)); // La luz del principio queda en el historial.
        Assert.Equal(Original, Backup.Parse(File.ReadAllText(History[0])).Mode);
        Restore();
        AssertDevice(Outside);
    }

    [Fact]
    public void Our_own_picture_chosen_with_Fn_is_not_the_original()
    {
        Save(Picture());
        Save(Picture(2), slot: 3);
        Device.Mode = Protocol.PictureMode(Slot5); // Con Fn se vuelve a la otra imagen nuestra.
        Assert.Equal(Lighting.Ours, _service.Query().Lighting);
        _service.Show(Meteors);
        Restore();
        AssertOriginal();
    }

    [Fact]
    public void A_pattern_changed_by_another_program_is_left_alone()
    {
        Save(Picture());
        Save(Picture(2), slot: 3);
        Device.Pictures[Slot5][100] ^= 1; // GearHub retoca nuestra imagen.
        var touched = Device.Pictures[Slot5].ToArray();
        Assert.True(_service.Query().CanRestore);
        Restore();
        AssertDevice(Original, (Slot5, touched));

        // Al guardar encima, lo que puso el otro programa pasa a ser lo que se recupera.
        Save(Picture());
        Device.Pictures[Slot5][100] ^= 1;
        Save(Picture(7));
        Assert.Equal(touched, Backups.ReadActive()!.Picture(Slot5)!.Before);
        Restore();
        AssertDevice(Original, (Slot5, touched));
    }

    [Fact]
    public void Another_profile_with_another_light_blocks_everything()
    {
        Save(Picture());
        (Device.Profile, Device.Mode) = (2, [.. Meteors]);
        var status = _service.Query();
        Assert.Equal((Lighting.OtherProfile, false, false, 1), (status.Lighting, status.CanWrite, status.CanRestore, status.Backup!.Profile));
        var writes = Device.Writes;
        Assert.Equal(Lighting.OtherProfile, _service.Show(Original).Lighting);
        Assert.Equal(writes, Device.Writes);
    }

    [Fact]
    public void The_same_light_on_another_profile_keeps_its_backup()
    {
        Save(Picture());
        Device.Profile = 2;
        var status = _service.Query();
        Assert.Equal((Lighting.Ours, true, true, 3), (status.Lighting, status.CanWrite, status.CanRestore, status.Backup!.Profile));
        Restore();
        AssertDevice(Original);
    }

    [Fact]
    public void Damaged_backup_blocks_and_can_be_replaced_by_a_good_one()
    {
        Save(Picture());
        var active = Path.Combine(_folder, "activo.json");
        var good = File.ReadAllText(active);
        File.WriteAllText(active, good[..200]);
        var status = _service.Query();
        Assert.Equal((Lighting.DamagedBackup, false, false), (status.Lighting, status.CanWrite, status.CanRestore));
        Assert.Null(_service.Prepare(true).Plan);
        var writes = Device.Writes;
        Assert.Equal(Lighting.DamagedBackup, _service.Show(Meteors).Lighting);
        Assert.Equal(writes, Device.Writes);
        Backups.Import(Backup.Parse(good));
        Assert.Contains("dañado", Assert.Single(History));
        Restore();
        AssertOriginal();
    }

    [Fact]
    public void Backup_must_reach_the_disk_before_writing()
    {
        File.WriteAllText(_folder, "ocupa el lugar de la carpeta");
        try
        {
            foreach (var status in new[] { Save(Picture()), _service.Show(Meteors) })
            {
                Assert.Contains("no se modificó", status.Problem);
                Assert.Equal(Lighting.Unknown, status.Lighting);
            }
            Assert.Equal(0, Device.Writes);
        }
        finally { File.Delete(_folder); }
    }

    /// <summary>El respaldo que hoy tiene Eito en su PC lo escribió la versión 1.1.0.</summary>
    [Fact]
    public void Backups_from_version_1_and_the_web_editor_still_work()
    {
        var user = string.Join(',', Device.Pictures[0]);
        var web = $$"""{"format":"eito-r82-2844-0507/1","profile":1,"mode":[15,2,4,8,250,255,250],"pic":[{{string.Join(',', Black)}}],"target":[{{string.Join(',', Picture())}}]}""";
        foreach (var text in new[] { web, web[..^1] + $$""","creado":"2026-12-27T23:20:05","patron1":[{{user}}]}""" })
        {
            Device.Pictures[Slot5] = Picture();
            Device.Mode = Protocol.PictureMode(Slot5);
            Directory.CreateDirectory(_folder);
            File.WriteAllText(Path.Combine(_folder, "activo.json"), text);
            _service = NewService();
            Assert.Equal((Lighting.Ours, true, true), (_service.Query().Lighting, _service.Query().CanWrite, _service.Query().CanRestore));
            _service.Show(Meteors);
            Save(Picture(3), slot: 2);
            Assert.Equal(Original, Backups.ReadActive()!.Mode);
            Assert.Empty(History);
            Restore();
            AssertOriginal();
            Directory.Delete(_folder, true);
        }

        Backups.Import(Backup.Parse(web));
        Assert.Throws<KeyboardException>(() => Backups.Import(Backup.Parse(web)));
        foreach (var bad in new[] { "", "{}", "null", "[]", web.Replace("0507/1", "0507/2"), web.Replace("0507/1", "0507/3"), web.Replace("[15,", "[20,"),
                     web.Replace("\"profile\":1", "\"profile\":5"), web.Replace("\"pic\":[0", "\"pic\":[1"), web.Replace("\"target\":[1,", "\"target\":[300,"),
                     web.Replace("\"pic\"", "\"otro\""), web.Replace("\"target\"", "\"otro\"") })
            Assert.Throws<KeyboardException>(() => Backup.Parse(bad));
    }

    [Fact]
    public void Backups_survive_the_disk_and_reject_nonsense()
    {
        var backup = Backup.Create(new(3, Original, 0), Meteors) with { UserPicture = Picture(8) };
        backup = backup.With(new(1, Black, Picture())).With(new(4, Picture(2), Picture(3)));
        var text = backup.ToJson();
        Assert.Equal(text, Backup.Parse(text).ToJson());
        foreach (var bad in new[] { text.Replace("\"patron\":2", "\"patron\":1"), text.Replace("\"patron\":2", "\"patron\":6"), text.Replace("\"patron\":2", "\"patron\":5"),
                     text.Replace("\"imagenes\"", "\"otras\""), text.Replace("\"puesto\"", "\"otro\""), text.Replace("\"antes\":[0,", "\"antes\":["), text.Replace("\"imagenes\":[{", "\"imagenes\":[null,{") })
            Assert.Throws<KeyboardException>(() => Backup.Parse(bad));
        Assert.False(backup.Keeps(backup with { Mode = Meteors }));
        Assert.False(backup.With(new(4, Black, Picture(3))).Keeps(backup));
        Assert.True(backup.With(new(3, Black, Picture(3))).Keeps(backup));
    }

    [Fact]
    public void Images_without_light_or_outside_the_keys_are_rejected()
    {
        var plan = _service.Prepare(false).Plan!;
        Assert.Contains("no tiene luz", _service.Save(plan.Id, Slot5, Black).Problem);
        var outside = Picture();
        outside[10 * 3] = 1; // El índice 10 no corresponde a ninguna tecla.
        Assert.Throws<ArgumentException>(() => _service.Save(_service.Prepare(false).Plan!.Id, Slot5, outside));
        Assert.Throws<ArgumentException>(() => _service.Save(_service.Prepare(false).Plan!.Id, Slot5, new byte[10]));
        Assert.Equal(0, Device.Writes);
        Assert.False(_service.Writing);
    }

    [Fact]
    public void Each_session_sends_only_what_it_may()
    {
        using var read = new KeyboardSession(_keyboard.Open(), Pacer.None);
        Assert.Throws<InvalidOperationException>(() => read.WritePicture(Slot5, Picture()));
        Assert.Throws<InvalidOperationException>(() => read.WriteMode([.. Original]));
        Assert.Throws<InvalidOperationException>(() => read.SendLive(Protocol.ScreenColor(1, 2, 3)));
        var keys = read.ReadKeys();
        var other = keys.WithSettingsOf(keys.With(new Dictionary<int, KeySetting> { [14] = new(40, 40, false, 0, 0, 0, 60) }));
        Assert.Throws<InvalidOperationException>(() => read.WriteKeys(keys, other));
        using var live = new KeyboardSession(_keyboard.Open(), Pacer.None, ReportKind.Live);
        live.SendLive(Protocol.ScreenColor(1, 2, 3));
        Assert.Throws<InvalidOperationException>(() => live.WriteKeys(keys, other));
        Assert.Throws<InvalidOperationException>(() => live.WritePicture(Slot5, Picture()));
        Assert.Throws<InvalidOperationException>(() => live.WriteMode([.. Original]));
        Assert.Equal(0, Device.Writes);
        Assert.False(live.Wrote);

        // Cambiar la luz no permite cambiar las teclas, ni al revés.
        using var light = new KeyboardSession(_keyboard.Open(), Pacer.None, ReportKind.Write);
        Assert.Throws<InvalidOperationException>(() => light.WriteKeys(keys, other));
        using var typing = new KeyboardSession(_keyboard.Open(), Pacer.None, ReportKind.Keys);
        Assert.Throws<InvalidOperationException>(() => typing.WriteMode([.. Original]));
        Assert.Equal(0, Device.Writes);
    }
}
