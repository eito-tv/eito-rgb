using System.Diagnostics;

namespace EitoRgb.Core;

// La luz en vivo usa los dos modos que el teclado tiene para seguir al PC: música, con 16 alturas, y pantalla, con un color.
// Movimiento usa uno u otro según la figura.
// Cada momento es un solo informe que el teclado no guarda. Al empezar se cambia el modo una vez y al terminar se
// devuelve el que había. En medio, el modo solo cambia si la persona elige otro estilo, color o brillo de la música.
public sealed partial class LightingService
{
    const string Chosen = "Elegiste otro efecto con el teclado, así que la luz en vivo se detuvo.";
    /// <summary>Como GearHub, un informe cada 20 ms. Si nada cambia basta repetirlo cada 100 ms.</summary>
    const double FramePeriod = .02, RepeatPeriod = .1;
    /// <summary>El modo se guarda en el teclado: se cambia una vez, cuando la persona deja de mover los controles.</summary>
    const double SettlePeriod = .4;
    /// <summary>Cada cuánto se comprueba que el teclado sigue en su modo, en segundos.</summary>
    internal double CheckPeriod { get; init; } = 3;

    sealed class LiveRun(KeyboardSession session, ILiveSource source, byte[] mode)
    {
        /// <summary>Null mientras el teclado está desconectado. Se usa y se cambia dentro de _gate.</summary>
        public KeyboardSession? Session = session;
        public ILiveSource Source = source;
        public ILiveSource? Next;
        /// <summary>El último modo que se puso en el teclado.</summary>
        public volatile byte[] Mode = mode;
        /// <summary>El último informe enviado.</summary>
        public volatile byte[] Shown = [];
        public readonly AutoResetEvent Wake = new(false);
        public readonly Stopwatch Clock = Stopwatch.StartNew();
        public volatile bool Stop;
        public Thread? Thread;
        /// <summary>No se pudo devolver la luz de antes.</summary>
        public KeyboardStatus? Failure;

        public double Now => Clock.Elapsed.TotalSeconds;
    }

    volatile LiveRun? _live;

    /// <summary>Avisa, desde otro hilo, al empezar, al desconectarse el teclado y al terminar, con el motivo si no se pidió.</summary>
    public event Action<LiveState, string?>? LiveChanged;

    LiveState State => _live switch { null => LiveState.Off, { Session: null } => LiveState.Waiting, _ => LiveState.On };

    /// <summary>Sigue otra cosa. Falso si no hay luz en vivo: entonces no se queda con la fuente.</summary>
    public bool SwapLive(ILiveSource source)
    {
        if (_live is not { Stop: false } run) return false;
        Interlocked.Exchange(ref run.Next, source)?.Dispose();
        return true;
    }

    /// <summary>Empieza la luz en vivo y se queda con la fuente.</summary>
    public KeyboardStatus StartLive(ILiveSource source)
    {
        var status = Write(session =>
        {
            var now = Look(session);
            var status = Evaluate(now);
            if (!status.CanWrite) return status;
            backups.SaveLive(new(now.Identity.Profile, now.Identity.Mode));
            var mode = source.Mode;
            EnterLive(session, now.Identity.Profile, mode);
            var run = new LiveRun(session, source, mode);
            run.Thread = new Thread(() => RunLive(run)) { IsBackground = true, Name = "Luz en vivo" };
            _live = run;
            run.Thread.Start();
            return status with { Live = LiveState.On };
        });
        if (status.Live == LiveState.On) LiveChanged?.Invoke(LiveState.On, null);
        else source.Dispose();
        return status;
    }

    /// <summary>Devuelve la luz que había antes, también si la aplicación se cerró de golpe la última vez.</summary>
    public KeyboardStatus StopLive() => Write(session => Evaluate(Look(session)));

    /// <summary>Lo mismo, sin volver a leer el teclado. Para cerrar la aplicación.</summary>
    public void Shutdown() => StopRun();

    /// <summary>Lo que se está siguiendo, o null si no hay luz en vivo. Solo para mirar o cambiar sus opciones.</summary>
    public ILiveSource? LiveSource => _live is { } run ? run.Next ?? run.Source : null;

    /// <summary>Un teclado se conectó o se desconectó.</summary>
    public void DeviceChanged() => _live?.Wake.Set();

    /// <summary>Lo que dibuja el teclado ahora, con los colores como se ven en pantalla. Falso si no hay luz en vivo.</summary>
    public bool TryGetLive(Span<byte> colors, out string? problem)
    {
        problem = null;
        if (_live is not { } run) return false;
        LivePicture.Paint(run.Mode, run.Shown, run.Now, colors);
        problem = run.Source.Problem;
        return true;
    }

    /// <returns>El fallo al devolver la luz de antes, o null.</returns>
    KeyboardStatus? StopRun()
    {
        if (_live is not { } run) return null;
        run.Stop = true;
        run.Wake.Set();
        run.Thread!.Join();
        return run.Failure;
    }

    /// <summary>Pone el modo de la luz en vivo y lo comprueba. Después esa conexión ya solo puede enviar música o color.</summary>
    static void EnterLive(KeyboardSession session, int profile, byte[] mode)
    {
        session.WriteMode(mode);
        var now = session.IdentifyAfterLive();
        Require(now.Profile == profile && Same(now.Mode, mode), Fault.Mismatch,
            "El teclado no aceptó el modo de la luz en vivo, así que se detuvo.");
        session.Limit = ReportKind.Live;
    }

    /// <summary>Pone el modo que había antes de la luz en vivo, si el teclado todavía la espera.</summary>
    void EndLive(KeyboardSession session)
    {
        if (backups.ReadLive() is not { } record) return;
        var now = session.IdentifyAfterLive();
        if (Protocol.ExpectsLive(now.Mode))
        {
            session.WriteMode(record.Mode);
            Confirm(session.IdentifyAfterLive(), now with { Mode = record.Mode });
            backups.DeleteLive();
        }
        else if (record.Profile == now.Profile) backups.ArchiveLive();
    }

    void RunLive(LiveRun run)
    {
        string? reason = null;
        try
        {
            while (!run.Stop && reason is null)
            {
                try { reason = Stream(run); }
                catch (KeyboardException e) when (e.Fault == Fault.Disconnected)
                {
                    lock (_gate)
                    {
                        run.Session!.Dispose();
                        run.Session = null;
                        _pictures = null;
                    }
                    LiveChanged?.Invoke(LiveState.Waiting, null);
                    reason = Reconnect(run);
                    if (run.Session is not null && reason is null) LiveChanged?.Invoke(LiveState.On, null);
                }
            }
        }
        // Pase lo que pase, el teclado no debe quedarse esperando.
        catch (Exception e) { reason = "La luz en vivo se detuvo por un problema. " + e.Message; }

        lock (_gate)
        {
            _writing = true;
            try
            {
                if (run.Session is { } session)
                {
                    session.Limit = ReportKind.Write;
                    EndLive(session);
                }
            }
            catch (KeyboardException e)
            {
                reason = e.Message;
                run.Failure = StatusFor(e, wrote: true);
            }
            finally
            {
                run.Session?.Dispose();
                run.Source.Dispose();
                run.Next?.Dispose();
                _live = null;
                _writing = false;
            }
        }
        LiveChanged?.Invoke(LiveState.Off, reason);
    }

    /// <returns>Por qué terminó, o null si se pidió.</returns>
    string? Stream(LiveRun run)
    {
        using var timer = new PreciseTimer();
        byte[] sent = [], wanted = run.Mode;
        double next = run.Now, check = next + CheckPeriod, sentAt = 0, wantedAt = 0;
        while (!run.Stop)
        {
            if (Interlocked.Exchange(ref run.Next, null) is { } source)
            {
                run.Source.Dispose();
                run.Source = source;
            }
            var report = run.Source.Next(run.Now);
            if (!Same(run.Source.Mode, wanted)) (wanted, wantedAt) = (run.Source.Mode, run.Now);
            lock (_gate)
            {
                var session = run.Session!;
                // Música en vez de pantalla, o al revés, se cambia ya: los datos de una no sirven para la otra.
                if (!Same(wanted, run.Mode) && (wanted[0] != run.Mode[0] || run.Now - wantedAt >= SettlePeriod))
                {
                    if (!StillExpectsLive(session)) return Chosen;
                    ChangeLiveMode(run, session, wanted);
                    sent = [];
                }
                if (run.Now >= check)
                {
                    if (!StillExpectsLive(session)) return Chosen;
                    check = run.Now + CheckPeriod;
                }
                if (!Same(report, sent) || run.Now - sentAt >= RepeatPeriod)
                {
                    session.SendLive(report);
                    (sent, sentAt, run.Shown) = (report, run.Now, report);
                }
            }
            var now = run.Now;
            next = Math.Max(next + FramePeriod, now);
            timer.Wait(TimeSpan.FromSeconds(next - now));
        }
        return null;
    }

    /// <summary>Se pide una sola vez: si falla no se repite y la luz en vivo se detiene.</summary>
    void ChangeLiveMode(LiveRun run, KeyboardSession session, byte[] mode)
    {
        var profile = session.IdentifyAfterLive().Profile; // Pudo cambiar con el teclado: la luz sigue igual.
        _writing = true;
        session.Limit = ReportKind.Write;
        try { EnterLive(session, profile, mode); }
        finally { _writing = false; }
        run.Mode = mode;
    }

    static bool StillExpectsLive(KeyboardSession session)
    {
        try { return Protocol.ExpectsLive(session.ReadMode()); }
        catch (KeyboardException e) when (e.Fault == Fault.Busy) { return true; } // Le contestó a otro programa. Se mira en la próxima.
    }

    /// <summary>Espera a que vuelva el teclado y sigue si todavía está en uno de los dos modos. No escribe nada.</summary>
    string? Reconnect(LiveRun run)
    {
        // Unos intentos seguidos, por si solo despertó de la suspensión, y después al avisar Windows.
        for (var tries = 5; !run.Stop; tries--)
        {
            if (tries > 0) run.Wake.WaitOne(1000);
            else
            {
                run.Wake.WaitOne();
                tries = 5;
            }
            if (run.Stop) break;
            lock (_gate)
            {
                KeyboardSession? session = null;
                try
                {
                    session = Open(ReportKind.Live);
                    run.Session = session;
                    var mode = session.Identify().Mode;
                    if (!Protocol.ExpectsLive(mode)) return Chosen;
                    if (mode[0] != run.Mode[0]) run.Mode = mode;
                    return null;
                }
                catch (KeyboardException)
                {
                    session?.Dispose();
                    run.Session = null;
                }
            }
        }
        return null;
    }
}
