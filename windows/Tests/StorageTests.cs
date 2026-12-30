using EitoRgb.Core;
using Xunit;

namespace EitoRgb.Tests;

public sealed class StorageTests : IDisposable
{
    const string Design = """{"format":"eito-rgb/3","model":"R82HE"}""";
    readonly string _folder = Path.Combine(Path.GetTempPath(), "eito-pruebas-" + Guid.NewGuid().ToString("N"));
    readonly DesignStore _store;

    public StorageTests() => _store = new(Path.Combine(_folder, "Perfiles"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    [Theory]
    [InlineData("L4D2")]
    [InlineData("Año nuevo · ñandú")]
    [InlineData("50% rojo / azul: ¿sí? <*> \"x\" | \\")]
    [InlineData("CON")]
    [InlineData("com1.prueba")]
    [InlineData("termina en punto.")]
    [InlineData("..\\..\\fuera")]
    [InlineData("🎮 juego")]
    public void Names_survive_the_file_system(string name)
    {
        _store.Save(name, Design, replace: false);
        Assert.Equal([new StoredDesign(name, Design)], _store.List([]));
        Assert.Single(Directory.GetFiles(_store.Folder));
        Assert.Throws<IOException>(() => _store.Save(name, Design, replace: false));
        _store.Save(name, Design + " ", replace: true);
        _store.Rename(name, "Otro");
        Assert.Equal("Otro", _store.List([]).Single().Name);
        _store.Delete("Otro");
        Assert.Empty(_store.List([]));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" espacio")]
    [InlineData("línea\nnueva")]
    [InlineData("12345678901234567890123456789012345678901")]
    public void Bad_names_are_rejected(string name) => Assert.Throws<ArgumentException>(() => _store.Save(name, Design, false));

    [Fact]
    public void Half_a_surrogate_pair_is_not_a_name() => Assert.False(DesignStore.IsValidName("a" + (char)0xD83C));

    [Fact]
    public void Renaming_never_overwrites_and_can_change_case()
    {
        _store.Save("uno", Design, false);
        _store.Save("dos", Design, false);
        Assert.Throws<IOException>(() => _store.Rename("uno", "dos"));
        _store.Rename("uno", "UNO");
        Assert.Equal(["dos", "UNO"], _store.List([]).Select(d => d.Name));
    }

    [Fact]
    public void Damaged_files_are_listed_and_left_alone()
    {
        _store.Save("bueno", Design, false);
        var bad = Path.Combine(_store.Folder, "malo.json");
        File.WriteAllText(bad, "{");
        File.WriteAllText(Path.Combine(_store.Folder, "resto.json.12345678.tmp"), "x");
        var damaged = new List<string>();
        Assert.Single(_store.List(damaged));
        Assert.Equal(["malo.json"], damaged);
        Assert.Equal("{", File.ReadAllText(bad));
    }

    [Fact]
    public void Only_v3_designs_are_saved()
    {
        foreach (var bad in new[] { "[]", "{", "null", """{"format":"eito-rgb/2","model":"R82HE"}""", """{"format":3,"model":"R82HE"}""", """{"format":"eito-rgb/3","model":"X68"}""", new string(' ', 40000) })
            Assert.Throws<InvalidDataException>(() => _store.Save("x", bad, true));
    }

    [Fact]
    public void Failed_replacement_keeps_the_previous_file()
    {
        _store.Save("fijo", Design, false);
        var path = Directory.GetFiles(_store.Folder).Single();
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.ThrowsAny<Exception>(() => _store.Save("fijo", Design + "  ", true));
        Assert.Equal(Design, File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(_store.Folder)); // Sin temporales olvidados.
    }

    [Fact]
    public void Settings_survive_and_tolerate_damage()
    {
        var path = Path.Combine(_folder, "ajustes.json");
        var settings = new SettingsStore(path);
        settings.Update(s => s with { LastDesign = "L4D2", Window = new(1, 2, 3, 4, true) });
        Assert.Equal(settings.Current, new SettingsStore(path).Current);
        File.WriteAllText(path, "{roto");
        Assert.Equal(new Settings(), new SettingsStore(path).Current);
    }

    [Fact]
    public void Settings_from_version_1_0_still_open()
    {
        var path = Path.Combine(_folder, "ajustes.json");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(path, """{"lastDesign":"L4D2","browserGuideSeen":true,"appliedOnce":true,"window":{"x":310,"y":106,"width":1300,"height":820,"maximized":false}}""");
        Assert.Equal(new Settings { LastDesign = "L4D2", BrowserGuideSeen = true, Window = new(310, 106, 1300, 820, false, 96) }, new SettingsStore(path).Current);
    }
}
