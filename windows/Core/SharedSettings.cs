namespace EitoRgb.Core;

/// <summary>Las macros guardadas en el teclado, 256 bytes cada una.</summary>
public sealed record MacrosStatus(Connection Connection)
{
    public IReadOnlyList<byte[]>? Macros { get; init; }
    /// <summary>Las que había antes del primer cambio de EITO RGB.</summary>
    public SharedBackup? Backup { get; init; }
    public string? Problem { get; init; }
    public bool Unverified { get; init; }
}

// Lo que no va por perfil: Fn, macros y frecuencia. También el cambio de perfil. Las mismas reglas que con las teclas:
// copia en disco, una escritura sin reintentos y relectura.
public sealed partial class LightingService
{
    FnKeys? _fn;
    int? _rate;
    IReadOnlyList<byte[]>? _macros;

    static SharedPart PartOf(FnKeys keys) => keys.Layer == 0 ? SharedPart.Fn1 : SharedPart.Fn2;

    /// <summary>Cambia lo que hacen algunas teclas con Fn.</summary>
    /// <param name="actions">Por posición de color de cada tecla.</param>
    public KeysStatus ChangeFn(IReadOnlyDictionary<int, byte[]> actions) => Keys(ReportKind.Fn, session => ApplyFn(session, (now, _) => now.With(actions)));

    /// <summary>Con Fn, las teclas vuelven a hacer lo de antes.</summary>
    public KeysStatus RestoreFn() => Keys(ReportKind.Fn, session =>
    {
        var status = ApplyFn(session, (now, backup) => now.WithKeysOf(backup ?? throw new KeyboardException(Fault.Backup, "No hay funciones de antes que recuperar.")));
        backups.ArchiveShared(PartOf(status.Fn!));
        return status with { FnBackup = null };
    });

    KeysStatus ApplyFn(KeyboardSession session, Func<FnKeys, FnKeys?, FnKeys> change)
    {
        var seen = _fn;
        var profile = SameProfile(session);
        var now = session.ReadFn() ?? throw new KeyboardException(Fault.Blocked, "El teclado está en modo Mac. Pásalo a Windows para cambiar lo que hace Fn.");
        _fn = now;
        Require(seen is not null && now.SameAs(seen), Fault.Changed, "Las teclas con Fn cambiaron desde que las leíste, así que no se guardó nada. Revísalas y vuelve a intentarlo.");
        var next = change(now, backups.ReadShared(PartOf(now)) is { } backup ? new(now.Layer, backup.Before) : null);
        if (!next.SameAs(now))
        {
            backups.SaveShared(PartOf(now), now.Data, next.Data);
            _fn = null;
            session.WriteFn(now, next);
            _fn = next;
        }
        return Known(profile);
    }

    /// <summary>Si se pasó a otro perfil desde la última lectura, lo que se enseña ya no es lo que hay.</summary>
    int SameProfile(KeyboardSession session)
    {
        var now = session.Identify().Profile;
        Require(_profile == 0 || _profile == now, Fault.Changed, "Cambió el perfil del teclado desde que lo leíste, así que no se guardó nada. Pulsa Comprobar.");
        return _profile = now;
    }

    /// <summary>Cambia cuántas veces por segundo contesta el teclado.</summary>
    /// <param name="rate">La posición en <see cref="Protocol.Rates"/>.</param>
    public KeysStatus ChangeRate(int rate)
    {
        if (rate < 0 || rate >= Protocol.Rates.Count) throw new ArgumentOutOfRangeException(nameof(rate));
        return Keys(ReportKind.Rate, session =>
        {
            var profile = SameProfile(session);
            var now = session.ReadRate();
            if (now != rate)
            {
                var backup = backups.SaveShared(SharedPart.Rate, [(byte)now], [(byte)rate]);
                _rate = null;
                session.WriteRate(rate);
                if (backup.Before[0] == rate) backups.ArchiveShared(SharedPart.Rate);
            }
            _rate = rate;
            return Known(profile);
        });
    }

    /// <summary>Pasa a otro perfil. Termina antes la luz en vivo.</summary>
    /// <param name="profile">De 1 a 4.</param>
    public KeyboardStatus ChangeProfile(int profile)
    {
        if (profile is < 1 or > 4) throw new ArgumentOutOfRangeException(nameof(profile));
        return Write(session =>
        {
            var before = ReadAll(session);
            var backup = backups.ReadActive();
            if (before.Identity.Profile != profile)
            {
                session.Limit = ReportKind.Profile;
                (_keys, _actions, _pictures, _profile) = (null, null, null, 0);
                session.WriteProfile(profile);
                Require(session.Identify().Profile == profile, Fault.Mismatch, "El teclado no confirmó el cambio de perfil. No se repetirá.");
            }
            var now = ReadAll(session);
            // La luz es la misma en los cuatro perfiles. Cuando se comprueba que es así, su copia también sirve en este.
            if (backup?.Profile == before.Identity.Profile && backup.Profile != profile && now.SameAs(before with { Identity = before.Identity with { Profile = profile } }))
                backups.SaveActive(backup with { Profile = profile });
            return Evaluate(now);
        });
    }

    /// <summary>Lee las macros. No cambia nada en el teclado.</summary>
    public MacrosStatus QueryMacros() => Macros(ReportKind.Read, session =>
    {
        session.Identify();
        _macros = session.ReadMacros();
        return KnownMacros();
    });

    /// <summary>Guarda algunas macros.</summary>
    /// <param name="changes">Por su número, desde 0. Null la vacía.</param>
    public MacrosStatus ChangeMacros(IReadOnlyDictionary<int, Macro?> changes)
    {
        if (changes.Count == 0 || changes.Keys.Any(n => n is < 0 or >= Macro.Count)) throw new ArgumentException("Macro desconocida.");
        return Macros(ReportKind.Macros, session => ApplyMacros(session, (now, _) =>
        {
            var next = now.ToArray();
            foreach (var (n, macro) in changes) next[n] = macro?.ToBytes() ?? new byte[Macro.Length];
            return next;
        }));
    }

    /// <summary>Vuelven las macros de antes.</summary>
    public MacrosStatus RestoreMacros() => Macros(ReportKind.Macros, session =>
    {
        var status = ApplyMacros(session, (_, backup) => backup ?? throw new KeyboardException(Fault.Backup, "No hay macros de antes que recuperar."));
        backups.ArchiveShared(SharedPart.Macros);
        return status with { Backup = null };
    });

    MacrosStatus KnownMacros() => new(Connection.Ready) { Macros = _macros, Backup = backups.ReadShared(SharedPart.Macros) };

    MacrosStatus ApplyMacros(KeyboardSession session, Func<IReadOnlyList<byte[]>, byte[][]?, byte[][]> change)
    {
        var seen = _macros;
        session.Identify();
        var now = session.ReadMacros();
        _macros = now;
        Require(seen is not null && Snapshot.SamePictures(now, seen), Fault.Changed, "Las macros cambiaron desde que las leíste, así que no se guardó nada. Revísalas y vuelve a intentarlo.");
        var next = change(now, backups.ReadShared(SharedPart.Macros)?.Before.Chunk(Macro.Length).ToArray());
        var changed = Enumerable.Range(0, Macro.Count).Where(n => !Same(now[n], next[n]) && !(Macro.IsEmpty(now[n]) && Macro.IsEmpty(next[n]))).ToList();
        if (changed.Count > 0)
        {
            foreach (var n in changed)
                Require(Macro.IsEmpty(now[n]) || Macro.Parse(now[n]) is not null, Fault.Blocked, $"La macro {n + 1} la hizo otro programa y después no se podría recuperar, así que no se guardó nada.");
            var expected = now.ToArray();
            // Vacía es vacía, tenga ceros o memoria sin usar.
            foreach (var n in changed) expected[n] = Macro.IsEmpty(next[n]) ? new byte[Macro.Length] : next[n];
            backups.SaveShared(SharedPart.Macros, [.. now.SelectMany(m => m)], [.. expected.SelectMany(m => m)]);
            _macros = null;
            foreach (var n in changed) session.WriteMacro(n, expected[n]);
            Require(Snapshot.SamePictures(session.ReadMacros(), expected), Fault.Mismatch, "La relectura no coincide con lo enviado. No se repetirá el cambio.");
            _macros = expected;
        }
        return KnownMacros();
    }

    MacrosStatus Macros(ReportKind limit, Func<KeyboardSession, MacrosStatus> action) => Guarded(limit, action, (e, wrote) =>
        new(StatusFor(e, wrote: false).Connection) { Problem = e.Message, Unverified = wrote, Macros = Seen(e) ? _macros : null });
}
