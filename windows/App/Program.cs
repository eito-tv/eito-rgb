using System.Security.Cryptography;
using System.Text;
using EitoRgb.Core;
using Microsoft.Web.WebView2.Core;

namespace EitoRgb.App;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Fail(e.Exception);

        Options options;
        try { options = Options.Parse(args); }
        catch (ArgumentException e)
        {
            Show(e.Message, TaskDialogIcon.Error);
            return 2;
        }

        // Una sola ventana por carpeta de datos: dos editores se pisarían los archivos.
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(options.DataFolder.ToUpperInvariant())))[..16];
        var showMessage = Native.RegisterWindowMessage("EITO-RGB-mostrar-" + key);
        using var single = new Mutex(false, @"Local\EITO-RGB-" + key);
        bool first;
        try { first = single.WaitOne(0); }
        catch (AbandonedMutexException) { first = true; } // La sesión anterior terminó de golpe.
        if (!first)
        {
            Native.AllowSetForegroundWindow(Native.AnyProcess);
            Native.PostMessage(Native.Broadcast, showMessage, 0, 0);
            return 0;
        }

        try
        {
            CoreWebView2Environment.GetAvailableBrowserVersionString();
        }
        catch (WebView2RuntimeNotFoundException)
        {
            Show("Falta Microsoft Edge WebView2 Runtime, que Windows 11 trae de serie. Instálalo desde la página de Microsoft y vuelve a abrir EITO RGB.", TaskDialogIcon.Error);
            return 3;
        }

        try
        {
            using var window = new MainForm(options, showMessage);
            Application.Run(window);
            return 0;
        }
        finally { single.ReleaseMutex(); }
    }

    static void Fail(Exception e) =>
        Show("Ocurrió un error inesperado y la última acción no terminó. Tus diseños guardados y el respaldo siguen en su carpeta.\n\n" + e.Message, TaskDialogIcon.Error);

    static void Show(string text, TaskDialogIcon icon) =>
        TaskDialog.ShowDialog(new TaskDialogPage { Caption = "EITO RGB", Text = text, Icon = icon, Buttons = { TaskDialogButton.OK } });
}

/// <summary>
/// --simulador ensaya con un teclado falso y datos aparte. --datos elige la carpeta de datos.
/// </summary>
sealed record Options(string DataFolder, bool Simulated)
{
    public static Options Parse(string[] args)
    {
        var simulated = false;
        string? folder = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--simulador") simulated = true;
            else if (args[i] == "--datos" && i + 1 < args.Length) folder = Path.GetFullPath(args[++i]);
            else throw new ArgumentException("Opción no reconocida: " + args[i] + "\nSolo existen --simulador y --datos <carpeta>.");
        }
        folder ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EITO RGB");
        // Los respaldos del simulador nunca se mezclan con los del teclado real.
        return new(simulated ? Path.Combine(folder, "Simulador") : folder, simulated);
    }
}
