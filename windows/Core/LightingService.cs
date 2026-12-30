namespace EitoRgb.Core;

public enum Connection { Unknown, Absent, Ready, Multiple, Incompatible, Busy, Failed }

/// <summary>Qué hay en el teclado, según la última lectura y el respaldo en disco.</summary>
public enum Lighting
{
    Unknown,
    /// <summary>EITO RGB no ha cambiado nada.</summary>
    Original,
    /// <summary>EITO RGB cambió la luz y se puede volver a la de antes.</summary>
    Ours,
    /// <summary>Después de un cambio de EITO RGB se eligió otro efecto con el teclado o GearHub.</summary>
    ChosenOutside,
    /// <summary>Hay respaldo, pero la iluminación ya es la anterior.</summary>
    AlreadyRestored,
    /// <summary>Una imagen se quedó a medias. Todo lo que hay es nuestro y se puede deshacer.</summary>
    Incomplete,
    /// <summary>El modo activo no se puede recuperar con seguridad.</summary>
    UnsupportedMode,
    OtherProfile,
    DamagedBackup,
    /// <summary>Falló una operación después de empezar a escribir.</summary>
    Unverified,
}

public enum LiveState
{
    Off, On,
    /// <summary>El teclado se desconectó y la luz en vivo sigue en cuanto vuelva.</summary>
    Waiting,
    /// <summary>La aplicación se cerró de golpe y el teclado sigue esperando los colores.</summary>
    Left,
}

public sealed record KeyboardStatus(Connection Connection, Lighting Lighting)
{
    /// <summary>Se puede poner un efecto, guardar una imagen o empezar la luz en vivo.</summary>
    public bool CanWrite { get; init; }
    public bool CanRestore { get; init; }
    public int? Profile { get; init; }
    /// <summary>El efecto o la imagen que hay puesta, sin contar la luz en vivo.</summary>
    public byte[]? Mode { get; init; }
    public IReadOnlyList<byte[]>? Pictures { get; init; }
    public LiveState Live { get; init; }
    public Backup? Backup { get; init; }
    public string? Problem { get; init; }
}

/// <summary>Permiso de un solo uso, ligado al estado que se leyó al prepararlo.</summary>
public sealed record Plan(Guid Id, bool Restore, Snapshot Before, Backup? Backup, DateTime Expires);

public sealed record Progress(int Step, int Total, string Text);

/// <summary>
/// Consulta y cambia la iluminación. Cada método es síncrono y puede tardar segundos: se llama fuera
/// del hilo de la ventana. Antes de cambiar algo guarda en disco cómo estaba, y después lo comprueba leyéndolo.
/// </summary>
public sealed partial class LightingService(IKeyboardTransport transport, BackupStore backups, Pacer? pacer = null, TimeProvider? clock = null)
{
    static readonly TimeSpan PlanLifetime = TimeSpan.FromMinutes(5);
    readonly Pacer _pacer = pacer ?? Pacer.Real;
    readonly TimeProvider _clock = clock ?? TimeProvider.System;
    readonly Lock _gate = new();
    Plan? _plan;
    /// <summary>Las últimas imágenes leídas. Poner un efecto no las cambia, así que no se leen otra vez.</summary>
    IReadOnlyList<byte[]>? _pictures;

    volatile bool _writing;

    /// <summary>Hay una escritura en curso y no se debe cerrar la aplicación.</summary>
    public bool Writing => _writing;

    KeyboardSession Open(ReportKind limit)
    {
        switch (transport.Discover())
        {
            case Discovery.Absent:
                throw new KeyboardException(Fault.Absent, "No se encontró el R82 HE. Conéctalo por cable y vuelve a comprobar.");
            case Discovery.Multiple:
                throw new KeyboardException(Fault.Multiple, "Hay más de un R82 HE conectado. Deja solo uno.");
            case Discovery.Incompatible:
                throw new KeyboardException(Fault.Incompatible, "Hay un teclado parecido, pero no es el R82 HE con la revisión 0507. Solo está disponible el editor.");
        }
        return new KeyboardSession(transport.Open(), _pacer, limit);
    }

    /// <summary>Solo lectura. Si hay luz en vivo usa su misma conexión, y la imagen se queda quieta mientras tanto.</summary>
    T Read<T>(Func<KeyboardSession, T> action)
    {
        if (_live?.Session is { } shared) return action(shared);
        using var session = Open(ReportKind.Read);
        return action(session);
    }

    /// <summary>
    /// Una operación que cambia algo. Termina antes la luz en vivo, también la de una sesión anterior.
    /// Al fallar conserva el respaldo y no reintenta.
    /// </summary>
    KeyboardStatus Write(Func<KeyboardSession, KeyboardStatus> action)
    {
        if (StopRun() is { } failure) return failure;
        lock (_gate)
        {
            _plan = null;
            KeyboardSession? session = null;
            _writing = true;
            try
            {
                session = Open(ReportKind.Write);
                EndLive(session);
                return action(session);
            }
            catch (KeyboardException e) { return StatusFor(e, session?.Wrote == true); }
            finally
            {
                if (session is not null && session != _live?.Session) session.Dispose();
                _writing = false;
            }
        }
    }

    KeyboardStatus StatusFor(KeyboardException e, bool wrote)
    {
        _pictures = null;
        return new(e.Fault switch
        {
            Fault.Absent => Connection.Absent,
            Fault.Multiple => Connection.Multiple,
            Fault.Incompatible => Connection.Incompatible,
            Fault.Busy => Connection.Busy,
            _ => Connection.Failed,
        }, wrote ? Lighting.Unverified : Lighting.Unknown) { Problem = e.Message, Live = State };
    }

    static bool Same(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b) => a.SequenceEqual(b);
    static bool Empty(ReadOnlySpan<byte> data) => data.IndexOfAnyExcept((byte)0) < 0;

    static void Require(bool ok, Fault fault, string message)
    {
        if (!ok) throw new KeyboardException(fault, message);
    }

    Snapshot ReadAll(KeyboardSession session)
    {
        var now = session.TakeSnapshot();
        _pictures = now.Pictures;
        return now;
    }

    /// <summary>El modo actual, con las imágenes ya leídas si las hay.</summary>
    Snapshot Look(KeyboardSession session) => _pictures is null ? ReadAll(session) : new(session.Identify(), _pictures);

    /// <summary>Lee el estado. No cambia nada en el teclado.</summary>
    public KeyboardStatus Query()
    {
        lock (_gate)
        {
            _plan = null;
            // Con la luz en vivo puesta no se releen las imágenes, para no detenerla más de un segundo.
            try { return Read(session => Evaluate(_live is null ? ReadAll(session) : Look(session))); }
            catch (KeyboardException e) { return StatusFor(e, wrote: false); }
        }
    }

    KeyboardStatus Evaluate(Snapshot now)
    {
        var status = new KeyboardStatus(Connection.Ready, Lighting.Unknown)
        {
            Profile = now.Identity.Profile, Mode = now.Identity.Mode, Pictures = now.Pictures, Live = State,
        };
        Backup? backup;
        LiveRecord? live;
        try { (backup, live) = (backups.ReadActive(), backups.ReadLive()); }
        catch (KeyboardException e) { return status with { Lighting = Lighting.DamagedBackup, Problem = e.Message }; }

        if (live is not null && Protocol.ExpectsLive(now.Identity.Mode))
            status = status with { Mode = live.Mode, Live = _live is null ? LiveState.Left : State };
        else if (live is not null && live.Profile != now.Identity.Profile)
            return status with { Lighting = Lighting.OtherProfile, Backup = backup };

        var mode = status.Mode!;
        if (backup is null)
            return Protocol.IsRestorable(mode) ? status with { Lighting = Lighting.Original, CanWrite = true }
                : status with { Lighting = Lighting.UnsupportedMode };

        if (backup.Profile != now.Identity.Profile)
        {
            // Se pasó a otro perfil con el teclado. Si se ve justo lo último que puso EITO RGB, la luz es la misma en los dos y su copia también sirve aquí.
            if (!Same(mode, backup.Last) || !backup.Pictures.All(p => Same(now.Pictures[p.Slot], p.After))) return status with { Lighting = Lighting.OtherProfile, Backup = backup };
            backup = backup with { Profile = now.Identity.Profile };
            try { backups.SaveActive(backup); }
            catch (KeyboardException e) { return status with { Lighting = Lighting.DamagedBackup, Problem = e.Message }; }
        }
        status = status with { Backup = backup };

        bool Stored(ChangedPicture p) => Same(now.Pictures[p.Slot], p.After) && !Same(p.After, p.Before);
        bool Partial(ChangedPicture p) => p.IsOurs(now.Pictures[p.Slot]) && !Same(now.Pictures[p.Slot], p.After) && !Same(now.Pictures[p.Slot], p.Before);
        var lighting = backup.Pictures.Any(Partial) ? Lighting.Incomplete
            : backup.ChosenOutside(mode) ? Lighting.ChosenOutside
            : Protocol.SameEffect(mode, backup.Mode) && !backup.Pictures.Any(Stored) ? Lighting.AlreadyRestored
            : Lighting.Ours;
        return status with
        {
            Lighting = lighting,
            CanRestore = true,
            CanWrite = lighting != Lighting.Incomplete && (lighting != Lighting.ChosenOutside || Protocol.IsRestorable(mode)),
        };
    }

    /// <summary>Lee el estado y prepara un permiso para guardar una imagen o para restaurar. Todavía no escribe.</summary>
    public (KeyboardStatus Status, Plan? Plan) Prepare(bool restore)
    {
        lock (_gate)
        {
            _plan = null;
            try
            {
                return Read<(KeyboardStatus, Plan?)>(session =>
                {
                    var now = ReadAll(session);
                    var status = Evaluate(now);
                    if (restore ? !status.CanRestore : !status.CanWrite) return (status, null);
                    // Al confirmar ya no habrá luz en vivo, así que se compara con lo que hay debajo.
                    var before = now with { Identity = now.Identity with { Mode = status.Mode! } };
                    _plan = new Plan(Guid.NewGuid(), restore, before, status.Backup, _clock.GetUtcNow().UtcDateTime + PlanLifetime);
                    return (status, _plan);
                });
            }
            catch (KeyboardException e) { return (StatusFor(e, wrote: false), null); }
        }
    }

    public void Discard()
    {
        lock (_gate) _plan = null;
    }

    KeyboardStatus WithPlan(Guid id, bool restore, Action<Progress>? report, Func<KeyboardSession, Snapshot, Backup?, Steps, Snapshot> action)
    {
        Plan? plan;
        lock (_gate) (plan, _plan) = (_plan, null);
        if (plan is null || plan.Id != id || plan.Restore != restore || _clock.GetUtcNow().UtcDateTime > plan.Expires)
            return new(Connection.Failed, Lighting.Unknown) { Problem = "La confirmación caducó. El teclado no se modificó. Vuelve a intentarlo.", Live = State };
        var steps = new Steps(report);
        steps.Next("Comprobando el teclado");
        return Write(session =>
        {
            var now = ReadAll(session);
            Require(now.SameAs(plan.Before), Fault.Changed, "La iluminación cambió desde que abriste este aviso. No se guardó nada en el teclado.");
            var backup = backups.ReadActive();
            Require(backup?.ToJson() == plan.Backup?.ToJson(), Fault.Backup, "El respaldo cambió. No se guardó nada en el teclado.");
            return Evaluate(action(session, now, backup, steps));
        });
    }

    /// <summary>Pone un efecto del teclado o muestra una de sus imágenes. Un solo informe, comprobado después.</summary>
    public KeyboardStatus Show(byte[] mode)
    {
        if (!Protocol.IsRestorable(mode) || mode[0] is 21 or 22) throw new ArgumentException("Modo no permitido.");
        return Write(session =>
        {
            var now = Look(session);
            var status = Evaluate(now);
            if (!status.CanWrite) return status;
            Require(Protocol.ShownSlot(mode) is not { } slot || !Empty(now.Pictures[slot]), Fault.Blocked, "Ese patrón está vacío y dejaría el teclado sin luz.");
            return Evaluate(Activate(session, now, mode, NextBackup(status.Backup, now, mode)));
        });
    }

    /// <summary>El respaldo antes de poner ese modo. Lo que se haya elegido con el teclado pasa a ser lo que se recupera.</summary>
    static Backup NextBackup(Backup? backup, Snapshot now, byte[] last) =>
        backup is null ? Backup.Create(now.Identity, last)
        : backup.ChosenOutside(now.Identity.Mode) ? backup with { Mode = now.Identity.Mode, Last = last, Created = Backup.Now() }
        : backup with { Last = last };

    Snapshot Activate(KeyboardSession session, Snapshot now, byte[] mode, Backup next)
    {
        if (Same(now.Identity.Mode, mode)) return now;
        backups.SaveActive(next);
        return ChangeMode(session, now, mode);
    }

    static Snapshot ChangeMode(KeyboardSession session, Snapshot now, byte[] mode)
    {
        if (Same(now.Identity.Mode, mode)) return now;
        session.WriteMode(mode);
        return CheckIdentity(session, now with { Identity = now.Identity with { Mode = mode } });
    }

    static Snapshot CheckIdentity(KeyboardSession session, Snapshot expected)
    {
        Confirm(session.Identify(), expected.Identity);
        return expected;
    }

    static void Confirm(Identity read, Identity expected) =>
        Require(read.SameAs(expected), Fault.Mismatch, "Cambió el efecto o el perfil durante la operación, así que se detuvo.");

    static Snapshot ChangePicture(KeyboardSession session, Snapshot now, int slot, byte[] picture)
    {
        session.WritePicture(slot, picture);
        var pictures = now.Pictures.ToArray();
        pictures[slot] = picture;
        return CheckIdentity(session, now with { Pictures = pictures });
    }

    Snapshot Verify(KeyboardSession session, Snapshot expected)
    {
        var end = ReadAll(session);
        Require(end.Identity.SameAs(expected.Identity), Fault.Mismatch, "La lectura final no confirmó el efecto.");
        for (var slot = 0; slot < end.Pictures.Count; slot++)
            Require(Same(end.Pictures[slot], expected.Pictures[slot]), Fault.Mismatch,
                $"El patrón {slot + 1} no quedó como se esperaba. Su copia está en el respaldo.");
        return end;
    }

    /// <summary>Guarda una imagen en un patrón y la muestra. Copia antes la que había.</summary>
    /// <param name="slot">De 1 a 4, los patrones 2 a 5.</param>
    /// <param name="target">Los 378 bytes de la imagen.</param>
    public KeyboardStatus Save(Guid planId, int slot, byte[] target, Action<Progress>? report = null)
    {
        if (slot is <= Protocol.UserSlot or >= Protocol.PictureCount) throw new ArgumentOutOfRangeException(nameof(slot));
        ValidateTarget(target);
        return WithPlan(planId, restore: false, report, (session, now, backup, steps) =>
        {
            Require(!Empty(target), Fault.Blocked, "La imagen no tiene luz. Sube el brillo o elige otro color.");
            var mode = Protocol.PictureMode(slot);
            var next = NextBackup(backup, now, mode);
            if (Same(now.Pictures[slot], target))
            {
                steps.Total = 3;
                steps.Next("Mostrando la imagen, que ya estaba guardada");
                now = Activate(session, now, mode, next);
            }
            else
            {
                var mine = backup?.Picture(slot) is { } p && p.IsOurs(now.Pictures[slot]) && !Same(now.Pictures[slot], p.Before) ? p : null;
                steps.Total = mine is null ? 5 : 6;
                if (mine is not null)
                {
                    steps.Next($"Recuperando lo que había en el patrón {slot + 1}");
                    if (Protocol.ShownSlot(now.Identity.Mode) == slot) now = ChangeMode(session, now, backup!.ModeWhileWriting(slot));
                    now = ChangePicture(session, now, slot, mine.Before);
                }
                steps.Next("Guardando el respaldo en este PC");
                next = next.With(new ChangedPicture(slot, now.Pictures[slot], target)) with { UserPicture = next.UserPicture ?? now.Pictures[Protocol.UserSlot] };
                backups.SaveActive(next);
                if (Protocol.ShownSlot(now.Identity.Mode) == slot) now = ChangeMode(session, now, next.ModeWhileWriting(slot));
                steps.Next("Enviando la imagen y leyéndola de vuelta");
                now = ChangePicture(session, now, slot, target);
                steps.Next("Mostrando la imagen");
                now = ChangeMode(session, now, mode);
            }
            steps.Next("Comprobando el resultado");
            return Verify(session, now);
        });
    }

    static void ValidateTarget(byte[] target)
    {
        if (target.Length != Protocol.PictureLength) throw new ArgumentException("Tamaño de imagen incorrecto.");
        for (var led = 0; led < Protocol.PictureLength / 3; led++)
            if (!Protocol.KeySlots.Contains(led) && !Empty(target.AsSpan(led * 3, 3)))
                throw new ArgumentException("La imagen usa posiciones que no son teclas.");
    }

    /// <summary>
    /// Devuelve el efecto y las imágenes de antes. Un patrón que después cambió otro programa se queda como está.
    /// </summary>
    /// <param name="keepMode">Conserva el efecto que se eligió con el teclado o GearHub.</param>
    public KeyboardStatus Restore(Guid planId, bool keepMode, Action<Progress>? report = null) =>
        WithPlan(planId, restore: true, report, (session, now, backup, steps) =>
        {
            var pending = backup!.Pictures.Where(p => p.IsOurs(now.Pictures[p.Slot]) && !Same(now.Pictures[p.Slot], p.Before)).ToList();
            var mode = keepMode && backup.ChosenOutside(now.Identity.Mode) ? now.Identity.Mode : backup.Mode;
            steps.Total = 3 + pending.Count;
            steps.Next("Recuperando la luz de antes");
            // Si la luz de antes es uno de los patrones que se van a escribir, se muestra al final.
            var resting = pending.Any(p => Protocol.ShownSlot(mode) == p.Slot) ? Protocol.PictureMode(Protocol.UserSlot) : mode;
            now = ChangeMode(session, now, resting);
            foreach (var picture in pending)
            {
                steps.Next($"Recuperando el patrón {picture.Slot + 1}");
                now = ChangePicture(session, now, picture.Slot, picture.Before);
            }
            now = ChangeMode(session, now, mode);
            steps.Next("Comprobando la iluminación recuperada");
            now = Verify(session, now);
            backups.Archive();
            return now;
        });

    sealed class Steps(Action<Progress>? report)
    {
        int _step;
        public int Total { get; set; } = 5;
        public void Next(string text) => report?.Invoke(new(++_step, Math.Max(_step, Total), text));
    }
}
