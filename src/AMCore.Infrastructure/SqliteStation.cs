using System.Security.Cryptography;
using System.Text;
using AMCore.Application;
using AMCore.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AMCore.Infrastructure;

public sealed class SqliteStation : IStation
{
    private readonly DbContextOptions<StationDatabase> options;
    private readonly TimeProvider clock;
    private readonly string connectionString;

    public SqliteStation(string databasePath, TimeProvider clock)
    {
        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = Path.GetFullPath(databasePath), ForeignKeys = true, DefaultTimeout = 10
        };
        connectionString = connection.ToString();
        options = new DbContextOptionsBuilder<StationDatabase>().UseSqlite(connectionString).Options;
        this.clock = clock;
    }

    public void Initialize()
    {
        using var db = new StationDatabase(options);
        db.Database.Migrate();
        db.Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");
    }

    public IReadOnlyList<Asset> Assets(bool includeArchived = false)
    {
        using var db = new StationDatabase(options);
        var query = db.Assets.AsNoTracking();
        if (!includeArchived) query = query.Where(x => x.ArchiveRootId == null);
        return query.OrderBy(x => x.Id)
            .Select(x => new Asset(x.Id, x.ParentId, x.Kind, x.Name, x.ArchiveRootId)).ToList();
    }

    public Asset Add(Session admin, long? parentId, string name)
    {
        RequireAdmin(admin);
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var parent = parentId is long id ? FindAsset(db, id) : null;
        if (parent?.ArchiveRootId is not null)
            throw new InvalidOperationException("Unter einem archivierten Objekt kann nichts angelegt werden.");
        var kind = Hierarchy.ChildOf(parent?.Kind) ?? throw new InvalidOperationException("Unter einem Melder ist keine weitere Ebene vorgesehen.");
        var row = new AssetRow { ParentId = parentId, Name = Hierarchy.Name(name), Kind = kind };
        db.Assets.Add(row);
        SaveAsset(db);
        tx.Commit();
        return new(row.Id, parentId, kind, row.Name);
    }

    public void Rename(Session admin, long id, string name)
    {
        RequireAdmin(admin);
        using var db = new StationDatabase(options);
        var row = FindAsset(db, id);
        EnsureActive(row);
        row.Name = Hierarchy.Name(name);
        SaveAsset(db);
    }

    public IReadOnlyList<Area> Areas()
    {
        using var db = new StationDatabase(options);
        return db.Areas.AsNoTracking().OrderBy(x => x.Name)
            .Select(x => new Area(x.Id, x.Name)).ToList();
    }

    public IReadOnlyList<AreaAssignment> AreaAssignments(long? assetId = null, long? areaId = null)
    {
        using var db = new StationDatabase(options);
        var assets = db.Assets.AsNoTracking().Where(x => x.ArchiveRootId == null).ToDictionary(x => x.Id);
        var query = from assignment in db.AreaAssignments.AsNoTracking()
            join area in db.Areas.AsNoTracking() on assignment.AreaId equals area.Id
            select new { assignment.AssetId, assignment.AreaId, AreaName = area.Name };
        if (assetId is long selectedAsset) query = query.Where(x => x.AssetId == selectedAsset);
        if (areaId is long selectedArea) query = query.Where(x => x.AreaId == selectedArea);
        return query.AsEnumerable().Where(x => assets.ContainsKey(x.AssetId))
            .Select(x => new AreaAssignment(x.AreaId, x.AreaName, x.AssetId, AssetPath(db, assets[x.AssetId])))
            .OrderBy(x => x.AreaName, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.AreaName, StringComparer.Ordinal)
            .ThenBy(x => x.AssetPath, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public Area CreateArea(string name, Session admin)
    {
        RequireAdmin(admin);
        var identity = admin.Name;
        var normalized = Hierarchy.Name(name);
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var row = new AreaRow { Name = normalized };
        db.Areas.Add(row);
        SaveArea(db);
        RecordAudit(db, null, "Bereich angelegt", identity, $"Bereich: {row.Name}");
        db.SaveChanges();
        tx.Commit();
        return new Area(row.Id, row.Name);
    }

    public void RenameArea(long areaId, string name, Session admin)
    {
        RequireAdmin(admin);
        var identity = admin.Name;
        var normalized = Hierarchy.Name(name);
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var area = FindArea(db, areaId);
        if (area.Name == normalized) return;
        var oldName = area.Name;
        area.Name = normalized;
        SaveArea(db);
        RecordAudit(db, null, "Bereich umbenannt", identity, $"Alt: {oldName} → Neu: {area.Name}");
        db.SaveChanges();
        tx.Commit();
    }

    public void DeleteArea(long areaId, Session admin)
    {
        RequireAdmin(admin);
        var identity = admin.Name;
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var area = FindArea(db, areaId);
        var assignments = db.AreaAssignments.Where(x => x.AreaId == areaId).ToList();
        foreach (var assignment in assignments)
        {
            var asset = FindAsset(db, assignment.AssetId);
            RecordAudit(db, asset.Id, "Bereichszuordnung entfernt", identity,
                $"Bereich: {area.Name}; Objekt: {AssetPath(db, asset)}");
        }
        db.AreaAssignments.RemoveRange(assignments);
        db.Areas.Remove(area);
        RecordAudit(db, null, "Bereich gelöscht", identity, $"Bereich: {area.Name}; Zuordnungen: {assignments.Count}");
        db.SaveChanges();
        tx.Commit();
    }

    public void AssignArea(long assetId, long areaId, Session admin)
    {
        RequireAdmin(admin);
        var identity = admin.Name;
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var asset = FindAsset(db, assetId);
        EnsureActive(asset);
        var area = FindArea(db, areaId);
        if (db.AreaAssignments.Any(x => x.AssetId == assetId && x.AreaId == areaId)) return;
        db.AreaAssignments.Add(new AreaAssignmentRow { AssetId = assetId, AreaId = areaId });
        db.SaveChanges();
        RecordAudit(db, assetId, "Bereichszuordnung hinzugefügt", identity,
            $"Bereich: {area.Name}; Objekt: {AssetPath(db, asset)}");
        db.SaveChanges();
        tx.Commit();
    }

    public void UnassignArea(long assetId, long areaId, Session admin)
    {
        RequireAdmin(admin);
        var identity = admin.Name;
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var asset = FindAsset(db, assetId);
        EnsureActive(asset);
        var area = FindArea(db, areaId);
        var assignment = db.AreaAssignments.SingleOrDefault(x => x.AssetId == assetId && x.AreaId == areaId);
        if (assignment is null) return;
        db.AreaAssignments.Remove(assignment);
        db.SaveChanges();
        RecordAudit(db, assetId, "Bereichszuordnung entfernt", identity,
            $"Bereich: {area.Name}; Objekt: {AssetPath(db, asset)}");
        db.SaveChanges();
        tx.Commit();
    }

    public void Move(long id, long? newParentId, Session admin)
    {
        RequireAdmin(admin);
        var identity = admin.Name;
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var row = FindAsset(db, id);
        EnsureActive(row);
        var parent = newParentId is long parentId ? FindAsset(db, parentId) : null;
        if (parent?.ArchiveRootId is not null)
            throw new InvalidOperationException("Ein Objekt kann nicht unter ein archiviertes Objekt verschoben werden.");
        if (Hierarchy.ChildOf(parent?.Kind) != row.Kind)
            throw new InvalidOperationException("Das Ziel ist keine zulässige Elternebene für dieses Objekt.");
        for (var ancestor = parent; ancestor is not null;
             ancestor = ancestor.ParentId is long ancestorId ? FindAsset(db, ancestorId) : null)
            if (ancestor.Id == id)
                throw new InvalidOperationException("Ein Objekt kann nicht in seinen eigenen Teilbaum verschoben werden.");
        if (row.ParentId == newParentId) return;

        var oldPath = AssetPath(db, row);
        row.ParentId = newParentId;
        SaveAsset(db);
        var newPath = AssetPath(db, row);
        RecordAsset(db, id, "Objekt verschoben", identity, $"Von: {oldPath} → Nach: {newPath}");
        db.SaveChanges();
        tx.Commit();
    }

    public void Archive(long id, Session admin)
    {
        RequireAdmin(admin);
        var identity = admin.Name;
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var row = FindAsset(db, id);
        EnsureActive(row);
        var assets = db.Assets.ToList();
        var subtree = Subtree(assets, id);
        var path = AssetPath(db, row);
        foreach (var asset in assets.Where(x => subtree.Contains(x.Id) && x.ArchiveRootId == null))
            asset.ArchiveRootId = id;
        SaveAsset(db);
        RecordAsset(db, id, "Objekt archiviert", identity, path);
        db.SaveChanges();
        tx.Commit();
    }

    public void Restore(long id, Session admin)
    {
        RequireAdmin(admin);
        var identity = admin.Name;
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var row = FindAsset(db, id);
        if (row.ArchiveRootId != id)
            throw new InvalidOperationException("Nur der oberste archivierte Knoten kann wiederhergestellt werden.");
        if (row.ParentId is long parentId && FindAsset(db, parentId).ArchiveRootId is not null)
            throw new InvalidOperationException("Zuerst muss das übergeordnete Objekt wiederhergestellt werden.");
        var path = AssetPath(db, row);
        foreach (var asset in db.Assets.Where(x => x.ArchiveRootId == id)) asset.ArchiveRootId = null;
        SaveAsset(db);
        RecordAsset(db, id, "Objekt wiederhergestellt", identity, path);
        db.SaveChanges();
        tx.Commit();
    }

    private static void EnsureActive(AssetRow row)
    {
        if (row.ArchiveRootId is not null)
            throw new InvalidOperationException("Das Objekt ist archiviert und kann nicht bearbeitet werden.");
    }

    private static HashSet<long> Subtree(IReadOnlyCollection<AssetRow> assets, long rootId)
    {
        var children = assets.ToLookup(x => x.ParentId);
        var result = new HashSet<long>();
        var pending = new Stack<long>();
        pending.Push(rootId);
        while (pending.TryPop(out var id))
        {
            if (!result.Add(id)) continue;
            foreach (var child in children[id]) pending.Push(child.Id);
        }
        return result;
    }

    private static string AssetPath(StationDatabase db, AssetRow row)
    {
        var names = new Stack<string>();
        var current = row;
        while (true)
        {
            names.Push(current.Name);
            if (current.ParentId is not long parentId) break;
            current = FindAsset(db, parentId);
        }
        return string.Join(" / ", names);
    }

    private static void SaveAsset(StationDatabase db)
    {
        try { db.SaveChanges(); }
        catch (DbUpdateException e) when (e.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
        { throw new InvalidOperationException("Dieser Name ist auf der Ebene bereits vergeben.", e); }
    }

    private static void SaveArea(StationDatabase db)
    {
        try { db.SaveChanges(); }
        catch (DbUpdateException e) when (e.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
        { throw new InvalidOperationException("Ein Bereich mit diesem Namen ist bereits vorhanden.", e); }
    }

    private static AssetRow FindAsset(StationDatabase db, long id) =>
        db.Assets.Find(id) ?? throw new KeyNotFoundException("Das Objekt wurde nicht gefunden.");

    private static AreaRow FindArea(StationDatabase db, long id) =>
        db.Areas.Find(id) ?? throw new KeyNotFoundException("Der Bereich wurde nicht gefunden.");

    public StructurePlan PreviewStructure(IReadOnlyList<StructureNode> nodes) =>
        StructurePlanner.Plan(Assets(), nodes);

    // Plant gegen den Bestand innerhalb der Schreibtransaktion. Jeder Fehler verwirft alle neuen Objekte.
    public StructurePlan ImportStructure(Session admin, IReadOnlyList<StructureNode> nodes)
    {
        RequireAdmin(admin);
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var assets = db.Assets.AsNoTracking().Where(x => x.ArchiveRootId == null).OrderBy(x => x.Id)
            .Select(x => new Asset(x.Id, x.ParentId, x.Kind, x.Name, x.ArchiveRootId)).ToList();
        var plan = StructurePlanner.Plan(assets, nodes);
        var knownAreas = db.Areas.ToList().ToDictionary(x => NameRules.Key(x.Name));
        ApplyPlan(db, null, plan.Roots, knownAreas);
        tx.Commit();
        return plan;
    }

    private void ApplyPlan(StationDatabase db, long? parentId, IReadOnlyList<PlanEntry> entries,
        IDictionary<string, AreaRow> knownAreas)
    {
        var level = new List<(PlanEntry Entry, AssetRow? Row)>(entries.Count);
        foreach (var entry in entries)
        {
            AssetRow? row = null;
            if (entry.ExistingId is null)
            {
                row = new AssetRow { ParentId = parentId, Kind = entry.Node.Kind, Name = entry.Name };
                db.Assets.Add(row);
            }
            level.Add((entry, row));
        }
        if (level.Any(x => x.Row is not null)) SaveAsset(db);
        foreach (var (entry, row) in level)
        {
            var assetId = row?.Id ?? entry.ExistingId!.Value;
            ApplyImportedAreas(db, assetId, entry.Node.Areas, knownAreas);
            ApplyPlan(db, assetId, entry.Children, knownAreas);
        }
    }

    private void ApplyImportedAreas(StationDatabase db, long assetId, IReadOnlyList<string> names,
        IDictionary<string, AreaRow> knownAreas)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rawName in names)
        {
            string name;
            try { name = Hierarchy.Name(rawName); }
            catch (ArgumentException e) { throw new StructureFormatException([$"Ungültiger Bereichsname: {e.Message}"]); }
            var key = NameRules.Key(name);
            if (!seen.Add(key))
                throw new StructureFormatException([$"Der Bereich '{name}' ist einem Objekt mehrfach zugeordnet."]);
            if (!knownAreas.TryGetValue(key, out var area))
            {
                area = new AreaRow { Name = name };
                db.Areas.Add(area);
                db.SaveChanges();
                knownAreas.Add(key, area);
                RecordAudit(db, null, "Bereich angelegt", "Strukturimport", $"Bereich: {area.Name}");
                db.SaveChanges();
            }
            if (db.AreaAssignments.Any(x => x.AssetId == assetId && x.AreaId == area.Id)) continue;
            db.AreaAssignments.Add(new AreaAssignmentRow { AssetId = assetId, AreaId = area.Id });
            db.SaveChanges();
            RecordAudit(db, assetId, "Bereichszuordnung hinzugefügt", "Strukturimport",
                $"Bereich: {area.Name}; Objekt: {AssetPath(db, FindAsset(db, assetId))}");
            db.SaveChanges();
        }
    }

    public long Receive(SimulatedSignal signal) =>
        Persist(signal.DeliveryId, signal.AssetId, signal.Kind, signal.Occurred, IntakeChannel.Simulation, "", "Simulator");

    public long RecordReport(Session session, long assetId, SignalKind kind, IntakeChannel channel, string report)
    {
        RequireOperator(session);
        if (!Enum.IsDefined(channel) || channel == IntakeChannel.Simulation)
            throw new ArgumentException("Bitte einen Eingangskanal auswählen.");
        return Persist(Guid.NewGuid(), assetId, kind, clock.GetUtcNow(), channel,
            TextRules.Free(report, 2000, required: true), session.Name);
    }

    private long Persist(Guid deliveryId, long assetId, SignalKind kind, DateTimeOffset occurred, IntakeChannel channel, string report, string actor)
    {
        if (deliveryId == Guid.Empty || !Enum.IsDefined(kind))
            throw new ArgumentException("Ungültige Meldung.");
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var existing = db.Alarms.SingleOrDefault(x => x.DeliveryId == deliveryId);
        if (existing != null)
        {
            if (existing.Channel != channel || existing.Report != report || existing.AssetId != assetId || existing.Kind != kind ||
                existing.Occurred != occurred.ToUnixTimeMilliseconds())
                throw new InvalidOperationException("Abweichende Meldung mit gleicher Zustell-ID.");
            return existing.Id;
        }
        var node = FindAsset(db, assetId);
        EnsureActive(node);
        var names = new Stack<string>();
        while (true)
        {
            names.Push(node.Name);
            if (node.ParentId is not long parent) break;
            node = FindAsset(db, parent);
        }
        var row = new AlarmRow
        {
            Channel = channel, Report = report, DeliveryId = deliveryId, AssetId = assetId, Kind = kind,
            Priority = kind switch
            {
                SignalKind.Brand or SignalKind.Überfall => Priority.Notfall,
                SignalKind.Einbruch or SignalKind.Sabotage => Priority.Alarm,
                SignalKind.Störung => Priority.Betriebsstörung,
                _ => Priority.Information
            },
            Occurred = occurred.ToUnixTimeMilliseconds(), SourcePath = string.Join(" / ", names)
        };
        db.Alarms.Add(row);
        db.SaveChanges();
        if (channel != IntakeChannel.Simulation) CreateSteps(db, row);
        Record(db, row.Id, channel == IntakeChannel.Simulation ? "Simulationsmeldung empfangen" : $"Meldung erfasst ({channel})", actor);
        db.SaveChanges();
        tx.Commit();
        return row.Id;
    }

    public (int Open, int Active, int Emergency) Counts()
    {
        using var db = new StationDatabase(options);
        var result = db.Alarms.Where(x => x.State != AlarmState.Erledigt).GroupBy(x => 1)
            .Select(g => new { Open = g.Count(x => x.State == AlarmState.Offen),
                Active = g.Count(x => x.State == AlarmState.InBearbeitung),
                Emergency = g.Count(x => x.Priority == Priority.Notfall) }).SingleOrDefault();
        return result == null ? (0, 0, 0) : (result.Open, result.Active, result.Emergency);
    }

    private void Record(StationDatabase db, long? alarmId, string action, string actor) =>
        db.Journal.Add(new JournalRow { AlarmId = alarmId, Action = action, Actor = actor, Time = clock.GetUtcNow().ToUnixTimeMilliseconds() });

    private void RecordAsset(StationDatabase db, long assetId, string action, string actor, string details) =>
        RecordAudit(db, assetId, action, actor, details);

    private void RecordAudit(StationDatabase db, long? assetId, string action, string actor, string details) =>
        db.Journal.Add(new JournalRow
        {
            AssetId = assetId, Action = action, Actor = actor,
            Time = clock.GetUtcNow().ToUnixTimeMilliseconds(), Details = details
        });

    public int OpenCount()
    {
        using var db = new StationDatabase(options);
        return db.Alarms.Count(x => x.State != AlarmState.Erledigt);
    }

    public IReadOnlyList<Alarm> Alarms(bool openOnly, long? beforeId = null, int count = 100)
    {
        using var db = new StationDatabase(options);
        var query = db.Alarms.AsNoTracking();
        if (openOnly)
        {
            query = query.Where(x => x.State != AlarmState.Erledigt);
            if (beforeId is long cursor)
            {
                var priority = db.Alarms.Where(x => x.Id == cursor).Select(x => x.Priority).Single();
                query = query.Where(x => x.Priority < priority || x.Priority == priority && x.Id < cursor);
            }
            query = query.OrderByDescending(x => x.Priority).ThenByDescending(x => x.Id);
        }
        else
        {
            if (beforeId is long cursor) query = query.Where(x => x.Id < cursor);
            query = query.OrderByDescending(x => x.Id);
        }
        return query.Take(Math.Clamp(count, 1, 500)).AsEnumerable().Select(x => new Alarm(x.Id, x.AssetId,
            x.SourcePath, x.Kind, x.Priority, DateTimeOffset.FromUnixTimeMilliseconds(x.Occurred),
            x.Acknowledged is long t ? DateTimeOffset.FromUnixTimeMilliseconds(t) : null, x.Operator, x.Channel, x.Report, x.State)).ToList();
    }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Session> sessions = new();

    public void SetInitialPassword(string account, string password, string confirmation)
    {
        if (password != confirmation) throw new ArgumentException("Die Kennwörter stimmen nicht überein.");
        var name = Hierarchy.Name(account);
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var user = db.Users.SingleOrDefault(x => x.Account == name);
        if (!db.Users.Any())
        {
            user = new UserRow { Account = name, Role = StationRole.Administrator, Created = clock.GetUtcNow().ToUnixTimeMilliseconds() };
            db.Users.Add(user);
        }
        else if (user == null || user.Password != null ||
            !string.Equals(user.Account, Environment.UserName, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Ersteinrichtung nur für ein neues System oder das eigene kennwortlose Windows-Konto möglich.");
        user.Password = Passwords.Hash(password);
        Record(db, null, "Kontokennwort eingerichtet", user.Account);
        db.SaveChanges();
        tx.Commit();
    }

    public Session SignIn(string account, string? password)
    {
        var name = Hierarchy.Name(account);
        using var db = new StationDatabase(options);
        var user = db.Users.SingleOrDefault(x => x.Account == name);
        if (user?.Password == null || !Passwords.Verify(password ?? "", user.Password))
            throw new UnauthorizedAccessException("Anmeldung fehlgeschlagen. Bei Erststart zuerst das Konto einrichten.");
        var session = new Session(user.Account, user.Role, Convert.ToHexString(RandomNumberGenerator.GetBytes(16)));
        sessions[session.Ticket] = session;
        return session;
    }

    public void SignOut(Session session) => sessions.TryRemove(session.Ticket, out _);

    public bool HasUsers()
    {
        using var db = new StationDatabase(options);
        return db.Users.Any();
    }

    public IReadOnlyList<Session> Users()
    {
        using var db = new StationDatabase(options);
        return db.Users.OrderBy(x => x.Account).Select(x => new Session(x.Account, x.Role, "")).ToList();
    }

    public void CreateUser(Session admin, string account, StationRole role, string? password)
    {
        RequireAdmin(admin);
        var name = Hierarchy.Name(account);
        if (!Enum.IsDefined(role)) throw new ArgumentException("Unbekannte Rolle.");
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        if (db.Users.Any(x => x.Account == name)) throw new InvalidOperationException("Dieses Konto ist bereits vorhanden.");
        db.Users.Add(new UserRow
        {
            Account = name, Role = role, Password = Passwords.Hash(password ?? ""),
            Created = clock.GetUtcNow().ToUnixTimeMilliseconds()
        });
        Record(db, null, $"Benutzer {name} mit Rolle {role} angelegt", admin.Name);
        db.SaveChanges();
        tx.Commit();
    }

    public void SetRole(Session admin, string account, StationRole role)
    {
        RequireAdmin(admin);
        if (!Enum.IsDefined(role)) throw new ArgumentException("Unbekannte Rolle.");
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var user = db.Users.SingleOrDefault(x => x.Account == account) ?? throw new KeyNotFoundException("Konto nicht gefunden.");
        if (user.Role == StationRole.Administrator && role != StationRole.Administrator &&
            db.Users.Count(x => x.Role == StationRole.Administrator) <= 1)
            throw new InvalidOperationException("Der letzte Administrator kann nicht herabgestuft werden.");
        user.Role = role;
        Record(db, null, $"Rolle von {account} auf {role} gesetzt", admin.Name);
        db.SaveChanges();
        tx.Commit();
    }

    private bool ValidSession(Session session)
    {
        if (!sessions.TryGetValue(session.Ticket, out var issued) || issued != session) return false;
        using var db = new StationDatabase(options);
        return db.Users.Any(x => x.Account == session.Name && x.Role == session.Role);
    }

    private void RequireAdmin(Session session)
    {
        if (!session.IsAdmin || !ValidSession(session)) throw new UnauthorizedAccessException("Diese Funktion erfordert die Rolle Administrator.");
    }

    private void RequireOperator(Session session)
    {
        if (!session.CanOperate || !ValidSession(session)) throw new UnauthorizedAccessException("Diese Funktion erfordert die Rolle Operator oder Administrator.");
    }

    public AlarmDetail Detail(long alarmId)
    {
        using var db = new StationDatabase(options);
        var row = db.Alarms.AsNoTracking().SingleOrDefault(x => x.Id == alarmId) ?? throw new KeyNotFoundException("Unbekannte Meldung.");
        var alarm = new Alarm(row.Id, row.AssetId, row.SourcePath, row.Kind, row.Priority,
            DateTimeOffset.FromUnixTimeMilliseconds(row.Occurred),
            row.Acknowledged is long t ? DateTimeOffset.FromUnixTimeMilliseconds(t) : null, row.Operator, row.Channel, row.Report, row.State);
        var steps = db.WorkSteps.AsNoTracking().Where(x => x.AlarmId == alarmId).OrderBy(x => x.Position).AsEnumerable()
            .Select(x => new WorkStep(x.Id, x.Position, x.Text, x.DueMinutes, x.State,
                DateTimeOffset.FromUnixTimeMilliseconds(x.Due),
                x.Done is long d ? DateTimeOffset.FromUnixTimeMilliseconds(d) : null, x.Actor)).ToList();
        var protocol = db.Journal.AsNoTracking().Where(x => x.AlarmId == alarmId).OrderBy(x => x.Id)
            .AsEnumerable().Select(x => new JournalEntry(x.Id, x.AlarmId, x.Action, x.Actor,
                DateTimeOffset.FromUnixTimeMilliseconds(x.Time))).ToList();
        return new AlarmDetail(alarm, row.State, row.Notes, row.PlanVersion, steps, protocol);
    }

    public bool BeginWork(Session session, long alarmId)
    {
        RequireOperator(session);
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var row = db.Alarms.Find(alarmId) ?? throw new KeyNotFoundException("Unbekannte Meldung.");
        if (row.State != AlarmState.Offen) return false;
        row.Acknowledged ??= clock.GetUtcNow().ToUnixTimeMilliseconds();
        row.Operator ??= session.Name;
        row.State = AlarmState.InBearbeitung;
        if (row.Channel == IntakeChannel.Simulation && !db.WorkSteps.Any(x => x.AlarmId == alarmId)) CreateSteps(db, row);
        Record(db, alarmId, "Bearbeitung übernommen", session.Name);
        db.SaveChanges();
        tx.Commit();
        return true;
    }

    public void AddNote(Session session, long alarmId, string note)
    {
        RequireOperator(session);
        var text = TextRules.Free(note, 2000, required: true);
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var row = db.Alarms.Find(alarmId) ?? throw new KeyNotFoundException("Unbekannte Meldung.");
        row.Notes = row.Notes.Length == 0 ? $"{session.Name}: {text}" : row.Notes + Environment.NewLine + $"{session.Name}: {text}";
        Record(db, alarmId, "Notiz: " + text, session.Name);
        db.SaveChanges();
        tx.Commit();
    }

    public void CompleteStep(Session session, long alarmId, long stepId)
    {
        RequireOperator(session);
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        if (!db.Alarms.Any(x => x.Id == alarmId && x.State == AlarmState.InBearbeitung))
            throw new InvalidOperationException("Bitte zuerst die Bearbeitung übernehmen.");
        var step = db.WorkSteps.SingleOrDefault(x => x.Id == stepId && x.AlarmId == alarmId)
            ?? throw new KeyNotFoundException("Der Maßnahmenschritt wurde nicht gefunden.");
        if (step.State == StepState.Erledigt) return;
        step.State = StepState.Erledigt;
        step.Done = clock.GetUtcNow().ToUnixTimeMilliseconds();
        step.Actor = session.Name;
        Record(db, alarmId, $"Maßnahme {step.Position} erledigt: {step.Text}", session.Name);
        db.SaveChanges();
        tx.Commit();
    }

    public void CompleteAlarm(Session session, long alarmId, string note)
    {
        RequireOperator(session);
        var text = TextRules.Free(note, 2000, required: true);
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var row = db.Alarms.Find(alarmId) ?? throw new KeyNotFoundException("Unbekannte Meldung.");
        if (row.State != AlarmState.InBearbeitung) throw new InvalidOperationException("Bitte zuerst die Bearbeitung übernehmen.");
        if (db.WorkSteps.Any(x => x.AlarmId == alarmId && x.State == StepState.Ausstehend))
            throw new InvalidOperationException("Es gibt noch ausstehende Maßnahmen. Erst alle Schritte erledigen.");
        row.State = AlarmState.Erledigt;
        row.Acknowledged ??= clock.GetUtcNow().ToUnixTimeMilliseconds();
        row.Operator ??= session.Name;
        row.Notes = row.Notes.Length == 0 ? $"{session.Name}: {text}" : row.Notes + Environment.NewLine + $"{session.Name}: {text}";
        Record(db, alarmId, "Bearbeitung abgeschlossen: " + text, session.Name);
        db.SaveChanges();
        tx.Commit();
    }

    public IReadOnlyList<PlanTemplate> Plans()
    {
        using var db = new StationDatabase(options);
        return db.Plans.AsNoTracking().OrderByDescending(x => x.Version).ThenBy(x => x.Kind).AsEnumerable()
            .Select(x => new PlanTemplate(x.Id, x.Kind, x.Version, PlanBody.Parse(x.Body), x.Updated, x.ScopeAssetId)).ToList();
    }

    public void SavePlan(Session admin, SignalKind kind, IReadOnlyList<PlanStep> steps, long? scopeAssetId = null)
    {
        RequireAdmin(admin);
        if (!Enum.IsDefined(kind)) throw new ArgumentException("Unbekannte Meldungsart.");
        if (steps.Count is < 1 or > 30) throw new ArgumentException("Ein Maßnahmenplan braucht 1 bis 30 Schritte.");
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        if (scopeAssetId is long scope) FindAsset(db, scope);
        var version = db.Plans.Where(x => x.Kind == kind).Select(x => (int?)x.Version).Max() ?? 0;
        db.Plans.Add(new PlanRow
        {
            ScopeAssetId = scopeAssetId, Kind = kind, Version = version + 1, Body = PlanBody.Write(steps), Updated = clock.GetUtcNow().ToUnixTimeMilliseconds()
        });
        Record(db, null, $"Maßnahmenplan {kind} Version {version + 1} gespeichert", admin.Name);
        db.SaveChanges();
        tx.Commit();
    }

    // Legt die Schritte der zum Eingang gültigen Planversion an. Ohne Plan bleibt die Bearbeitung ohne Schritte.
    private void CreateSteps(StationDatabase db, AlarmRow alarm)
    {
        var byKind = db.Plans.AsNoTracking().Where(x => x.Kind == alarm.Kind).OrderByDescending(x => x.Version);
        PlanRow? plan = null;
        for (long? scope = alarm.AssetId; scope.HasValue && plan == null; scope = FindAsset(db, scope.Value).ParentId)
            plan = byKind.FirstOrDefault(x => x.ScopeAssetId == scope);
        plan ??= byKind.FirstOrDefault(x => x.ScopeAssetId == null);
        if (plan is null) return;
        alarm.PlanVersion = plan.Version;
        var now = clock.GetUtcNow();
        foreach (var step in PlanBody.Parse(plan.Body))
            db.WorkSteps.Add(new WorkStepRow
            {
                AlarmId = alarm.Id, Position = step.Position, Text = step.Text, DueMinutes = step.DueMinutes,
                Due = now.AddMinutes(step.DueMinutes).ToUnixTimeMilliseconds()
            });
    }

    public IReadOnlyList<SettingEntry> Settings()
    {
        using var db = new StationDatabase(options);
        return db.Settings.AsNoTracking().OrderBy(x => x.Key).Select(x => new SettingEntry(x.Key, x.Value, x.Updated)).ToList();
    }

    public void SaveSetting(Session admin, string key, string value)
    {
        RequireAdmin(admin);
        if (!StationSettings.Allowed.Contains(key)) throw new ArgumentException("Unbekannte Einstellung.");
        var text = TextRules.Free(value, StationSettings.MaxLength(key), required: StationSettings.Required(key));
        StationSettings.Validate(key, text);
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var row = db.Settings.Find(key);
        if (row is null) db.Settings.Add(new SettingRow { Key = key, Value = text, Updated = clock.GetUtcNow().ToUnixTimeMilliseconds() });
        else { row.Value = text; row.Updated = clock.GetUtcNow().ToUnixTimeMilliseconds(); }
        Record(db, null, $"Einstellung {key} gespeichert", admin.Name);
        db.SaveChanges();
        tx.Commit();
    }

    public IReadOnlyList<JournalEntry> Audit(long? beforeId = null, int count = 100)
    {
        using var db = new StationDatabase(options);
        var query = db.Journal.AsNoTracking().Where(x => x.AlarmId == null);
        if (beforeId is long cursor) query = query.Where(x => x.Id < cursor);
        return query.OrderByDescending(x => x.Id).Take(Math.Clamp(count, 1, 500)).AsEnumerable()
            .Select(x => new JournalEntry(x.Id, null, x.Action, x.Actor, DateTimeOffset.FromUnixTimeMilliseconds(x.Time))).ToList();
    }

    // SQLite-eigene Online-Sicherung über eine zweite Verbindung, damit WAL-Inhalte mitkommen.
    public string Backup(Session admin, string folder)
    {
        RequireAdmin(admin);
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, $"AMCore-Sicherung-{clock.GetUtcNow():yyyyMMdd-HHmmss}.db");
        using var source = new SqliteConnection(connectionString);
        source.Open();
        using var destination = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = target }.ToString());
        destination.Open();
        source.BackupDatabase(destination);
        destination.Close();
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        Record(db, null, $"Datensicherung erstellt: {Path.GetFileName(target)}", admin.Name);
        db.SaveChanges();
        tx.Commit();
        return target;
    }

    public IReadOnlyList<JournalEntry> Journal(long? beforeId = null, int count = 100)
    {
        using var db = new StationDatabase(options);
        var query = db.Journal.AsNoTracking();
        if (beforeId is long cursor) query = query.Where(x => x.Id < cursor);
        return query.OrderByDescending(x => x.Id).Take(Math.Clamp(count, 1, 500)).AsEnumerable()
            .Select(x => new JournalEntry(x.Id, x.AlarmId, x.Action, x.Actor,
                DateTimeOffset.FromUnixTimeMilliseconds(x.Time), x.AssetId, x.Details)).ToList();
    }
}
