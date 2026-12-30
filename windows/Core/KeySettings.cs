namespace EitoRgb.Core;

/// <summary>Cómo responden las teclas ahora y qué se puede hacer con ellas.</summary>
public sealed record KeysStatus(Connection Connection)
{
    public int? Profile { get; init; }
    public KeyTable? Table { get; init; }
    /// <summary>Los ajustes que había antes del primer cambio de EITO RGB en este perfil.</summary>
    public KeyBackup? Backup { get; init; }
    /// <summary>Qué hace cada tecla, y lo que hacía antes del primer cambio.</summary>
    public KeyActions? Actions { get; init; }
    public ActionBackup? ActionBackup { get; init; }
    /// <summary>Lo que hace cada tecla con Fn, o null si el teclado está en modo Mac.</summary>
    public FnKeys? Fn { get; init; }
    public SharedBackup? FnBackup { get; init; }
    /// <summary>La posición en <see cref="Protocol.Rates"/>.</summary>
    public int? Rate { get; init; }
    public SharedBackup? RateBackup { get; init; }
    public string? Problem { get; init; }
    /// <summary>Falló después de empezar a escribir.</summary>
    public bool Unverified { get; init; }
}

// Activación, Rapid Trigger y qué hace cada tecla. Se guardan en el perfil que está puesto en el teclado. Un solo cambio por confirmación:
// copia en disco, escritura sin reintentos y relectura completa. La luz en vivo sigue puesta mientras tanto.
public sealed partial class LightingService
{
    /// <summary>Lo último que se enseñó. Si el teclado ya no está así, el cambio no se hace.</summary>
    KeyTable? _keys;
    KeyActions? _actions;
    int _profile;

    /// <summary>Lee los ajustes. No cambia nada en el teclado.</summary>
    public KeysStatus QueryKeys() => Keys(ReportKind.Read, LookAtKeys);

    /// <summary>Guarda otros ajustes en algunas teclas.</summary>
    /// <param name="settings">Por posición de color de cada tecla.</param>
    public KeysStatus ChangeKeys(IReadOnlyDictionary<int, KeySetting> settings) => Keys(ReportKind.Keys, session => ApplyKeys(session, (now, _) => now.With(settings)));

    /// <summary>Devuelve los ajustes de antes, también SnapKey. Lo que hace cada tecla se recupera aparte.</summary>
    public KeysStatus RestoreKeys() => Keys(ReportKind.Keys, session =>
    {
        var status = ApplyKeys(session, (now, backup) => now.WithSettingsOf((backup ?? throw new KeyboardException(Fault.Backup, "No hay ajustes de antes que recuperar.")).Before));
        backups.ArchiveKeys(status.Profile!.Value);
        return status with { Backup = null };
    });

    /// <summary>Cambia lo que hacen algunas teclas.</summary>
    /// <param name="duties">Por posición de color de cada tecla.</param>
    public KeysStatus ChangeActions(IReadOnlyDictionary<int, KeyDuty> duties) => Keys(ReportKind.Actions, session => ApplyActions(session, (now, _) => now.With(duties)));

    /// <summary>Las teclas vuelven a hacer lo de antes.</summary>
    public KeysStatus RestoreActions() => Keys(ReportKind.Actions, session =>
    {
        var status = ApplyActions(session, (now, backup) => now.WithActionsOf((backup ?? throw new KeyboardException(Fault.Backup, "No hay teclas de antes que recuperar.")).Before));
        backups.ArchiveActions(status.Profile!.Value);
        return status with { ActionBackup = null };
    });

    KeysStatus LookAtKeys(KeyboardSession session)
    {
        var (table, profile) = ReadKeys(session);
        var (actions, fn, rate) = (session.ReadActions(profile, table), session.ReadFn(), session.ReadRate());
        Require(session.Identify().Profile == profile, Fault.Changed, "Cambió el perfil del teclado durante la lectura. Vuelve a comprobar.");
        (_keys, _actions, _fn, _rate, _profile) = (table, actions, fn, rate, profile);
        return Known(profile);
    }

    KeysStatus Known(int profile) => new(Connection.Ready)
    {
        Profile = profile, Table = _keys, Actions = _actions, Backup = backups.ReadKeys(profile), ActionBackup = backups.ReadActions(profile),
        Fn = _fn, FnBackup = _fn is null ? null : backups.ReadShared(PartOf(_fn)), Rate = _rate, RateBackup = backups.ReadShared(SharedPart.Rate),
    };

    KeysStatus ApplyActions(KeyboardSession session, Func<KeyActions, ActionBackup?, KeyActions> change)
    {
        var seen = _actions;
        SameProfile(session);
        var (table, profile) = ReadKeys(session);
        var now = session.ReadActions(profile, table);
        Require(session.Identify().Profile == profile, Fault.Changed, "Cambió el perfil del teclado durante la lectura. Vuelve a comprobar.");
        (_keys, _actions) = (table, now);
        Require(seen is not null && now.SameAs(seen), Fault.Changed, "Las teclas cambiaron desde que las leíste, así que no se guardó nada. Revísalas y vuelve a intentarlo.");
        var backup = backups.ReadActions(profile)?.CompletedWith(now);
        var next = change(now, backup);
        var nextTable = table.WithRolesOf(next);
        if (!next.SameAs(now))
        {
            backups.SaveActions(backup is null ? new(profile, now, next, Backup.Now()) : backup with { Last = next }, now);
            (_keys, _actions) = (null, null);
            if (next.Changes(now).Count > 0) session.WriteActions(profile, now, next);
            if (!nextTable.SameAs(table))
            {
                // Esto va al perfil que esté puesto, y entre medias se pudo pasar a otro con una tecla.
                Require(session.Identify().Profile == profile, Fault.Mismatch, "Cambió el perfil del teclado durante el cambio.");
                session.Limit = ReportKind.Keys;
                session.WriteKeys(table, nextTable);
            }
            Require(session.ReadActions(profile, nextTable).SameAs(next), Fault.Mismatch, "La relectura no coincide con lo enviado. No se repetirá el cambio.");
            Require(session.Identify().Profile == profile, Fault.Mismatch, "Cambió el perfil del teclado durante el cambio.");
            (_keys, _actions) = (nextTable, next);
        }
        return Known(profile);
    }

    static (KeyTable Table, int Profile) ReadKeys(KeyboardSession session)
    {
        var before = session.Identify().Profile;
        var table = session.ReadKeys();
        Require(session.Identify().Profile == before, Fault.Changed, "Cambió el perfil del teclado durante la lectura. Vuelve a comprobar.");
        return (table, before);
    }

    KeysStatus ApplyKeys(KeyboardSession session, Func<KeyTable, KeyBackup?, KeyTable> change)
    {
        var seen = _keys;
        SameProfile(session);
        var (now, profile) = ReadKeys(session);
        _keys = now;
        Require(seen is not null && now.SameAs(seen), Fault.Changed, "Los ajustes del teclado cambiaron desde que los leíste, así que no se guardó nada. Revisa los valores y vuelve a intentarlo.");
        var backup = backups.ReadKeys(profile);
        var next = change(now, backup);
        if (!next.SameAs(now))
        {
            backup = backup is null ? new KeyBackup(profile, now, next, Backup.Now()) : backup with { Last = next };
            backups.SaveKeys(backup, now);
            _keys = null;
            session.WriteKeys(now, next);
            Require(session.Identify().Profile == profile, Fault.Mismatch, "Cambió el perfil del teclado durante el cambio.");
            _keys = next;
        }
        return Known(profile);
    }

    static bool Seen(KeyboardException e) => e.Fault is Fault.Changed or Fault.Blocked;

    KeysStatus Keys(ReportKind limit, Func<KeyboardSession, KeysStatus> action) => Guarded(limit, action, (e, wrote) =>
        new(StatusFor(e, wrote: false).Connection)
        {
            Problem = e.Message, Unverified = wrote, Table = Seen(e) ? _keys : null, Actions = Seen(e) ? _actions : null, Fn = Seen(e) ? _fn : null, Rate = _rate,
        });

    /// <summary>Usa la conexión de la luz en vivo, si la hay, y le devuelve después su límite.</summary>
    T Guarded<T>(ReportKind limit, Func<KeyboardSession, T> action, Func<KeyboardException, bool, T> failed)
    {
        lock (_gate)
        {
            KeyboardSession? own = null, session = null;
            var before = ReportKind.Read;
            try
            {
                session = _live?.Session ?? (own = Open(ReportKind.Read));
                (before, session.Limit, session.Wrote) = (session.Limit, limit, false);
                _writing = limit != ReportKind.Read;
                return action(session);
            }
            catch (KeyboardException e) { return failed(e, session?.Wrote == true); }
            finally
            {
                if (session is not null) session.Limit = before;
                own?.Dispose();
                _writing = false;
            }
        }
    }
}
