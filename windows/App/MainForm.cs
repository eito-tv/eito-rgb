using EitoRgb.Core;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace EitoRgb.App;

/// <summary>Ventana única. Sin bandeja y sin inicio automático: al cerrarla no queda nada en marcha.</summary>
sealed class MainForm : Form
{
    /// <summary>Dominio reservado que nunca existe en Internet. El contenido sale del ejecutable.</summary>
    const string Origin = "https://eito-rgb.invalid";
    static readonly Color Surface = Color.FromArgb(0x1C, 0x1B, 0x1A);

    readonly Options _options;
    readonly int _showMessage;
    readonly WebView2 _web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Surface };
    readonly Bridge _bridge;
    readonly System.Windows.Forms.Timer _deviceSettled = new() { Interval = 900 };
    nint _deviceWatch;
    bool _listening;
    /// <summary>Si cada teclado conectado es el R82 HE. Lo que se escribe en otro no cuenta.</summary>
    readonly Dictionary<nint, bool> _boards = [];
    bool _closing;

    public MainForm(Options options, int showMessage)
    {
        _options = options;
        _showMessage = showMessage;
        _bridge = new Bridge(this, options, Post);
        Text = options.Simulated ? "EITO RGB (simulador)" : "EITO RGB";
        BackColor = Surface;
        using (var icon = typeof(MainForm).Assembly.GetManifestResourceStream("web/eito.ico")!) Icon = new Icon(icon);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.Manual;
        PlaceWindow(_bridge.Settings.Current.Window);
        Controls.Add(_web);
        _deviceSettled.Tick += (_, _) => { _deviceSettled.Stop(); _bridge.DeviceChanged(); };
        Load += async (_, _) => await StartAsync();
    }

    void PlaceWindow(WindowBounds? saved)
    {
        var bounds = saved is null ? Rectangle.Empty : new Rectangle(saved.X, saved.Y, saved.Width, saved.Height);
        var screen = Screen.AllScreens.FirstOrDefault(s => Rectangle.Intersect(s.WorkingArea, bounds) is { Width: > 200, Height: > 100 });
        var area = (screen ?? Screen.PrimaryScreen!).WorkingArea;
        var dpi = Native.DpiAt(area.Location);
        MinimumSize = new Size(Math.Min(1010 * dpi / 96, area.Width), Math.Min(640 * dpi / 96, area.Height));
        // La primera vez, o si el monitor guardado ya no está o cambió de escala, se centra con el tamaño que le toca.
        if (saved is null || screen is null || saved.Dpi != dpi)
        {
            var (width, height, from) = saved is { Dpi: > 0 } ? (saved.Width, saved.Height, saved.Dpi) : (1300, 820, 96);
            var size = new Size(Math.Min(width * dpi / from, area.Width * 96 / 100), Math.Min(height * dpi / from, area.Height * 96 / 100));
            bounds = new Rectangle(area.X + (area.Width - size.Width) / 2, area.Y + (area.Height - size.Height) / 2, size.Width, size.Height);
        }
        Bounds = bounds;
        if (saved?.Maximized == true) WindowState = FormWindowState.Maximized;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.DarkTitleBar(Handle, Surface, Color.FromArgb(0xF6, 0xF3, 0xEE));
        if (!_options.Simulated) _deviceWatch = Native.WatchHid(Handle, HidTransport.InterfaceClass);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (_deviceWatch != 0) Native.UnregisterDeviceNotification(_deviceWatch);
        _deviceWatch = 0;
        base.OnHandleDestroyed(e);
    }

    async Task StartAsync()
    {
        try
        {
            var options = new CoreWebView2EnvironmentOptions
            {
                // Los fallos del motor se quedan en este PC. No hay páginas web que proteger de rastreo.
                IsCustomCrashReportingEnabled = true,
                EnableTrackingPrevention = false,
                AdditionalBrowserArguments = "--disable-background-networking --disable-component-update",
            };
            var environment = await CoreWebView2Environment.CreateAsync(null, Path.Combine(_options.DataFolder, "WebView2"), options);
            await _web.EnsureCoreWebView2Async(environment);
        }
        catch (Exception e) when (e is WebView2RuntimeNotFoundException or System.Runtime.InteropServices.COMException or IOException or UnauthorizedAccessException)
        {
            TaskDialog.ShowDialog(this, new TaskDialogPage
            {
                Caption = "EITO RGB", Icon = TaskDialogIcon.Error, Buttons = { TaskDialogButton.Close },
                Text = "No se pudo iniciar el editor. Cierra otras copias de EITO RGB y comprueba que Microsoft Edge WebView2 esté actualizado.\n\n" + e.Message,
            });
            _closing = true;
            Close();
            return;
        }
        Harden(_web.CoreWebView2);
        _web.CoreWebView2.Navigate(Origin + "/app.html");
    }

    /// <summary>Solo recursos propios: sin navegación externa, ventanas, permisos, descargas ni herramientas.</summary>
    void Harden(CoreWebView2 core)
    {
        var settings = core.Settings;
        settings.AreDevToolsEnabled = false;
        settings.AreDefaultContextMenusEnabled = false;
        settings.AreBrowserAcceleratorKeysEnabled = false;
        settings.AreHostObjectsAllowed = false;
        settings.IsStatusBarEnabled = false;
        settings.IsZoomControlEnabled = false;
        settings.IsPinchZoomEnabled = false;
        settings.IsSwipeNavigationEnabled = false;
        settings.IsGeneralAutofillEnabled = false;
        settings.IsPasswordAutosaveEnabled = false;
        settings.IsBuiltInErrorPageEnabled = false;

        core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += (_, e) => e.Response = Respond(core, e.Request);
        core.NavigationStarting += (_, e) => e.Cancel = e.Uri != Origin + "/app.html";
        core.FrameNavigationStarting += (_, e) => e.Cancel = true;
        core.NewWindowRequested += (_, e) => e.Handled = true;
        core.PermissionRequested += (_, e) => { e.State = CoreWebView2PermissionState.Deny; e.Handled = true; };
        core.DownloadStarting += (_, e) => { e.Cancel = true; e.Handled = true; };
        core.WebMessageReceived += (_, e) =>
        {
            if (e.Source == Origin + "/app.html") _bridge.Receive(e.WebMessageAsJson);
        };
        core.ProcessFailed += (_, e) =>
        {
            if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited && !_closing) core.Reload();
        };
    }

    static CoreWebView2WebResourceResponse Respond(CoreWebView2 core, CoreWebView2WebResourceRequest request)
    {
        const string security = "X-Content-Type-Options: nosniff\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\n" +
            "Content-Security-Policy: default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self'; connect-src 'none'; object-src 'none'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
        var name = request.Method == "GET" && request.Uri.StartsWith(Origin + "/", StringComparison.Ordinal) ? request.Uri[(Origin.Length + 1)..] : "";
        var type = Path.GetExtension(name) switch
        {
            ".html" => "text/html; charset=utf-8",
            ".js" => "text/javascript; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".ico" => "image/x-icon",
            ".webp" => "image/webp",
            _ => null,
        };
        var content = type is null ? null : typeof(MainForm).Assembly.GetManifestResourceStream("web/" + name);
        return content is null
            ? core.Environment.CreateWebResourceResponse(null, 404, "Not Found", security)
            : core.Environment.CreateWebResourceResponse(content, 200, "OK", $"Content-Type: {type}\r\n{security}");
    }

    void Post(string json)
    {
        if (!_closing && _web.CoreWebView2 is { } core) core.PostWebMessageAsJson(json);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (_web.CoreWebView2 is null) return;
        var visible = WindowState != FormWindowState.Minimized;
        if (_web.Visible == visible) return;
        // Oculta la página: detiene la animación, y suspende el motor si no hay una operación en curso.
        _web.Visible = visible;
        if (visible) _web.CoreWebView2.Resume();
        else
        {
            _bridge.Hidden();
            SuspendWhenIdle();
        }
    }

    async void SuspendWhenIdle()
    {
        await Task.Delay(600);
        if (_closing || _web.Visible || _bridge.Busy || _web.CoreWebView2 is null) return;
        try { await _web.CoreWebView2.TrySuspendAsync(); }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or InvalidOperationException) { } // Volvió a mostrarse mientras tanto.
    }

    void ShowWindow()
    {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == _showMessage && _showMessage != 0) ShowWindow();
        else if (m.Msg == Native.DeviceChange && m.WParam is Native.DeviceArrival or Native.DeviceRemoved && m.LParam != 0
            && HidTransport.Concerns(Native.DevicePath(m.LParam)))
        {
            _deviceSettled.Stop();
            _deviceSettled.Start();
        }
        else if (m.Msg == Native.Input && _listening && Native.ReadKey(m.LParam) is { } key && IsBoard(key.Device) && KeyPresses.SlotOf(key.Code, key.Extended) is { } slot)
            _bridge.KeyMoved(slot, key.Down);
        base.WndProc(ref m);
    }

    bool IsBoard(nint device)
    {
        if (_boards.TryGetValue(device, out var known)) return known;
        return _boards[device] = _options.Simulated || HidTransport.IsBoard(Native.RawDeviceName(device));
    }

    /// <summary>Para las luces que siguen lo que se teclea. Se deja de escuchar en cuanto se quita la luz.</summary>
    public void ListenKeys(bool on)
    {
        if (on == _listening || _closing || !IsHandleCreated) return;
        _boards.Clear();
        if (Native.WatchKeys(Handle, on)) _listening = on;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (!_closing && _bridge.Writing)
        {
            e.Cancel = true;
            ShowWindow();
            _bridge.Notify("ocupado");
            return;
        }
        // Windows solo pregunta si puede apagarse, y otro programa todavía puede negarse. Se cierra al confirmarlo.
        if (e.CloseReason == CloseReason.WindowsShutDown) return;
        // Con cambios sin guardar, la página pregunta. Si no contesta, el segundo intento cierra.
        if (!_closing && _bridge.AskBeforeClosing())
        {
            e.Cancel = true;
            ShowWindow();
            return;
        }
        Finish();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (e.CloseReason == CloseReason.WindowsShutDown) Finish();
        base.OnFormClosed(e);
    }

    void Finish()
    {
        _closing = true;
        _deviceSettled.Stop();
        SaveBounds();
        Hide(); // Devolver la luz de antes tarda un momento y no hace falta verlo.
        _bridge.Shutdown();
    }

    /// <summary>La página ya resolvió los cambios sin guardar.</summary>
    public void CloseNow()
    {
        if (_bridge.Writing) return;
        _closing = true;
        Close();
    }

    void SaveBounds()
    {
        var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        try { _bridge.Settings.Update(s => s with { Window = new(bounds.X, bounds.Y, bounds.Width, bounds.Height, WindowState == FormWindowState.Maximized, DeviceDpi) }); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // Solo se pierde la posición de la ventana.
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _deviceSettled.Dispose();
            _web.Dispose();
        }
        base.Dispose(disposing);
    }
}
