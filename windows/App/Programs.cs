using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace EitoRgb.App;

/// <summary>Un programa que se abre con Ctrl + Alt + una tecla de F13 a F24, que ningún teclado normal tiene.</summary>
/// <param name="Key">De 0, F13, a 11, F24.</param>
sealed record ProgramShortcut(string Name, int Key);

/// <summary>Un programa instalado, como sale en el menú Inicio.</summary>
sealed record InstalledProgram(string Name, string Id);

/// <summary>
/// Abrir programas con una tecla. Cada uno es un acceso directo normal de Windows con tecla rápida, en el menú Inicio:
/// lo abre Windows, así que funciona con EITO RGB cerrada y sin nada en segundo plano.
/// </summary>
sealed class Programs(string folder, Action<string> recycle)
{
    public const int Max = 12;
    const int ControlAlt = 6, FirstKey = 0x7C; // HOTKEYF_CONTROL | HOTKEYF_ALT y VK_F13.
    const uint DesktopAbsoluteParsing = 0x80028000; // SIGDN_DESKTOPABSOLUTEPARSING.
    const string AppsFolder = "shell:AppsFolder";
    static readonly SemaphoreSlim Turn = new(1); // El explorador de Windows se atasca con dos a la vez, y dos accesos nuevos tomarían la misma tecla.
    static List<InstalledProgram>? _installed;

    public static string StartMenuFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "EITO RGB");

    /// <summary>Los que ya están preparados.</summary>
    public Task<List<ProgramShortcut>> ListAsync() => OnShellThread(List);

    /// <summary>Todo lo que hay en el menú Inicio.</summary>
    public static Task<List<InstalledProgram>> InstalledAsync() => OnShellThread(Installed);

    /// <summary>Prepara un programa del menú Inicio. Si ya estaba, devuelve ese.</summary>
    /// <param name="from">La primera tecla que se intenta, para no dar enseguida a otro la de un programa quitado.</param>
    public Task<ProgramShortcut> AddInstalledAsync(string id, int from) => OnShellThread(() =>
    {
        var program = (_installed ?? Installed()).FirstOrDefault(p => p.Id == id) ?? throw new IOException("ese programa ya no está en el menú Inicio.");
        return Add(program.Name, from, link =>
        {
            Marshal.ThrowExceptionForHR(SHParseDisplayName(AppsFolder + "\\" + program.Id, 0, out var item, 0, out _));
            try { link.SetIDList(item); }
            finally { Marshal.FreeCoTaskMem(item); }
        });
    });

    /// <summary>Prepara un archivo. De un acceso directo se conserva todo menos la tecla rápida.</summary>
    public Task<ProgramShortcut> AddFileAsync(string path, int from) => OnShellThread(() => Add(Path.GetFileNameWithoutExtension(path), from, link =>
    {
        if (Path.GetExtension(path).Equals(".lnk", StringComparison.OrdinalIgnoreCase)) ((IPersistFile)link).Load(path, 0);
        else
        {
            link.SetPath(path);
            link.SetWorkingDirectory(Path.GetDirectoryName(path) ?? "");
        }
    }));

    public void Remove(string name)
    {
        var path = PathFor(name);
        if (File.Exists(path)) recycle(path);
    }

    string PathFor(string name) => name.Length is > 0 and <= 80 && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 ? Path.Combine(folder, name + ".lnk") : throw new FormatException();

    static string Clean(string name)
    {
        var clean = string.Concat(name.Where(c => !Path.GetInvalidFileNameChars().Contains(c))).Trim().TrimEnd('.');
        return clean.Length == 0 ? "Programa" : clean.Length > 60 ? clean[..60].TrimEnd() : clean;
    }

    /// <summary>Lo que abre, con sus opciones, para no confundir dos programas con el mismo nombre.</summary>
    static string Target(IShellLink link)
    {
        var arguments = new StringBuilder(1024);
        link.GetArguments(arguments, arguments.Capacity);
        link.GetIDList(out var item);
        try { return item != 0 && SHGetNameFromIDList(item, DesktopAbsoluteParsing, out var path) >= 0 ? path + "\n" + arguments : ""; }
        finally { Marshal.FreeCoTaskMem(item); }
    }

    bool Opens(ProgramShortcut program, string target)
    {
        var link = NewLink();
        try
        {
            ((IPersistFile)link).Load(PathFor(program.Name), 0);
            return Target(link) == target;
        }
        finally { Marshal.FinalReleaseComObject(link); }
    }

    List<ProgramShortcut> List()
    {
        var list = new List<ProgramShortcut>();
        if (!Directory.Exists(folder)) return list;
        foreach (var path in Directory.EnumerateFiles(folder, "*.lnk"))
        {
            var link = NewLink();
            try
            {
                ((IPersistFile)link).Load(path, 0);
                link.GetHotkey(out var hotkey);
                if (hotkey >> 8 == ControlAlt && (hotkey & 0xFF) - FirstKey is >= 0 and < Max and var key) list.Add(new(Path.GetFileNameWithoutExtension(path), key));
            }
            catch (Exception e) when (e is COMException or IOException) { } // Un acceso directo dañado no cuenta.
            finally { Marshal.FinalReleaseComObject(link); }
        }
        return [.. list.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    ProgramShortcut Add(string wanted, int from, Action<IShellLink> point)
    {
        wanted = Clean(wanted);
        var link = NewLink();
        try
        {
            point(link);
            var current = List();
            if (Target(link) is { Length: > 0 } target && current.FirstOrDefault(p => Opens(p, target)) is { } known) return known;
            var key = Enumerable.Range(0, Max).Select(n => (from + n) % Max).Except(current.Select(p => p.Key)).Cast<int?>().FirstOrDefault()
                ?? throw new IOException($"ya hay {Max} programas, el máximo. Para quitar uno, ponlo en una tecla y pulsa Quitar programa.");
            var name = wanted;
            for (var n = 2; File.Exists(PathFor(name)); n++) name = $"{wanted} {n}";
            Directory.CreateDirectory(folder);
            link.SetHotkey((short)(ControlAlt << 8 | (FirstKey + key)));
            ((IPersistFile)link).Save(PathFor(name), true);
            return new(name, key);
        }
        finally { Marshal.FinalReleaseComObject(link); }
    }

    static List<InstalledProgram> Installed()
    {
        var list = new List<InstalledProgram>();
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", throwOnError: true)!)!;
        foreach (var item in shell.NameSpace(AppsFolder).Items())
        {
            string name = item.Name, id = item.Path;
            if (!name.StartsWith("Uninstall", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("Desinstalar", StringComparison.OrdinalIgnoreCase)) list.Add(new(name, id));
        }
        return _installed = [.. list.DistinctBy(p => p.Id).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>El explorador de Windows pide un hilo propio de este tipo. Aquí la ventana no espera.</summary>
    static async Task<T> OnShellThread<T>(Func<T> work)
    {
        await Turn.WaitAsync();
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { done.SetResult(work()); }
            catch (Exception e) { done.SetException(e); }
        }) { IsBackground = true, Name = "Accesos directos" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        try { return await done.Task; }
        catch (Exception e) when (e is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { throw new IOException("Windows no dejó usar ese acceso directo.", e); }
        finally { Turn.Release(); }
    }

    static IShellLink NewLink() => (IShellLink)new ShellLink();

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHParseDisplayName(string name, nint context, out nint item, uint wanted, out uint attributes);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHGetNameFromIDList(nint item, uint form, [MarshalAs(UnmanagedType.LPWStr)] out string name);

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    class ShellLink;

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    interface IShellLink
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int length, nint data, uint flags);
        void GetIDList(out nint item);
        void SetIDList(nint item);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int length);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder folder, int length);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int length);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
        void GetHotkey(out short hotkey);
        void SetHotkey(short hotkey);
        void GetShowCmd(out int show);
        void SetShowCmd(int show);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder icon, int length, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string icon, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(nint window, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }
}
