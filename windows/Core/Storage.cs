using System.Globalization;
using System.Text;
using System.Text.Json;

namespace EitoRgb.Core;

/// <summary>Escritura completa o nada: archivo temporal en la misma carpeta y sustitución.</summary>
public static class AtomicFile
{
    static readonly UTF8Encoding Utf8 = new(false);

    public static void WriteText(string path, string text, bool overwrite = true)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(Utf8.GetBytes(text));
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite);
        }
        catch
        {
            try { File.Delete(temporary); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
    }
}

public sealed record StoredDesign(string Name, string Text);

/// <summary>Un archivo JSON v3 por diseño. El nombre del archivo es el del diseño.</summary>
public sealed class DesignStore(string folder, Action<string>? recycle = null)
{
    const int MaxSize = 32000;
    static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };
    readonly Action<string> _recycle = recycle ?? File.Delete;

    public string Folder => folder;

    public static bool IsValidName(string? name) =>
        !string.IsNullOrEmpty(name) && name.Length <= 40 && name.Trim() == name && !name.Any(char.IsControl) && WellFormed(name);

    static bool WellFormed(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) i++;
            else if (char.IsSurrogate(text[i])) return false;
        }
        return true;
    }

    /// <summary>Codifica solo lo que Windows no admite en un nombre de archivo.</summary>
    public static string FileNameFor(string name)
    {
        if (!IsValidName(name)) throw new ArgumentException("Nombre de diseño no válido.");
        var text = new StringBuilder();
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            var escape = "<>:\"/\\|?*%".Contains(c) || (c == '.' && i == name.Length - 1)
                || (i == 0 && Reserved.Contains(name.Split('.')[0]));
            text.Append(escape ? "%" + ((int)c).ToString("X2", CultureInfo.InvariantCulture) : c.ToString());
        }
        return text + ".json";
    }

    public static string? NameFor(string fileName)
    {
        var name = Uri.UnescapeDataString(Path.GetFileNameWithoutExtension(fileName));
        return IsValidName(name) ? name : null;
    }

    string PathFor(string name) => Path.Combine(folder, FileNameFor(name));

    public IReadOnlyList<StoredDesign> List(ICollection<string> damaged)
    {
        var list = new List<StoredDesign>();
        if (!Directory.Exists(folder)) return list;
        foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*.json"))
        {
            try
            {
                var name = NameFor(file.Name);
                if (name is null || file.Length > MaxSize) throw new InvalidDataException();
                var text = File.ReadAllText(file.FullName);
                Validate(text);
                list.Add(new(name, text));
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                damaged.Add(file.Name);
            }
        }
        return [.. list.OrderBy(d => d.Name, StringComparer.Create(CultureInfo.GetCultureInfo("es"), true))];
    }

    /// <summary>Comprueba que sea un diseño EITO v3. El detalle lo valida motor.js.</summary>
    public static void Validate(string text)
    {
        try
        {
            if (text.Length > MaxSize) throw new InvalidDataException("El diseño es demasiado grande.");
            using var json = JsonDocument.Parse(text);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("format", out var format) || format.ValueKind != JsonValueKind.String || format.GetString() != "eito-rgb/3"
                || !root.TryGetProperty("model", out var model) || model.ValueKind != JsonValueKind.String || model.GetString() != "R82HE")
                throw new InvalidDataException("El archivo no es un diseño EITO v3.");
        }
        catch (JsonException e) { throw new InvalidDataException("El archivo no es un diseño EITO v3.", e); }
    }

    public void Save(string name, string text, bool replace)
    {
        Validate(text);
        AtomicFile.WriteText(PathFor(name), text, replace);
    }

    public void Rename(string from, string to)
    {
        if (from != to) File.Move(PathFor(from), PathFor(to), overwrite: false);
    }

    public void Delete(string name)
    {
        var path = PathFor(name);
        if (File.Exists(path)) _recycle(path);
    }
}

/// <summary>Posición en píxeles y la escala con la que se guardó. 96 equivale al 100 %.</summary>
public sealed record WindowBounds(int X, int Y, int Width, int Height, bool Maximized, int Dpi = 96);

public sealed record Settings
{
    public string LastDesign { get; init; } = "";
    public bool BrowserGuideSeen { get; init; }
    public WindowBounds? Window { get; init; }
    /// <summary>Lo último que se eligió en cada pestaña. Solo lo entiende la página, que lo revisa al abrir.</summary>
    public string Page { get; init; } = "";
}

public sealed class SettingsStore(string path)
{
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    readonly Lock _gate = new();

    public Settings Current { get; private set; } = Load(path);

    static Settings Load(string path)
    {
        // Son preferencias: si el archivo falta o no se puede leer, se usan los valores iniciales.
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), Options) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    public void Update(Func<Settings, Settings> change)
    {
        lock (_gate)
        {
            var next = change(Current);
            if (next == Current) return;
            AtomicFile.WriteText(path, JsonSerializer.Serialize(next, Options));
            Current = next;
        }
    }
}
