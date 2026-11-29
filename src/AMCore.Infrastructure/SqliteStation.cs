using AMCore.Application;
using AMCore.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AMCore.Infrastructure;

public sealed class SqliteStation : IStation
{
    private readonly DbContextOptions<StationDatabase> options;
    private readonly TimeProvider clock;

    public SqliteStation(string databasePath, TimeProvider clock)
    {
        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = Path.GetFullPath(databasePath), ForeignKeys = true, DefaultTimeout = 10
        };
        options = new DbContextOptionsBuilder<StationDatabase>().UseSqlite(connection.ToString()).Options;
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

    public Asset Add(long? parentId, string name)
    {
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

    public void Rename(long id, string name)
    {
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

    public Area CreateArea(string name, string actor)
    {
        var identity = Hierarchy.Name(actor);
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

    public void RenameArea(long areaId, string name, string actor)
    {
        var identity = Hierarchy.Name(actor);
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

    public void DeleteArea(long areaId, string actor)
    {
        var identity = Hierarchy.Name(actor);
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

    public void AssignArea(long assetId, long areaId, string actor)
    {
        var identity = Hierarchy.Name(actor);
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

    public void UnassignArea(long assetId, long areaId, string actor)
    {
        var identity = Hierarchy.Name(actor);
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

    public void Move(long id, long? newParentId, string actor)
    {
        var identity = Hierarchy.Name(actor);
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

    public void Archive(long id, string actor)
    {
        var identity = Hierarchy.Name(actor);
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

    public void Restore(long id, string actor)
    {
        var identity = Hierarchy.Name(actor);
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
    public StructurePlan ImportStructure(IReadOnlyList<StructureNode> nodes)
    {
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

    public long Receive(SimulatedSignal signal)
    {
        if (signal.DeliveryId == Guid.Empty || !Enum.IsDefined(signal.Kind))
            throw new ArgumentException("Ungültige simulierte Meldung.");
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var existing = db.Alarms.SingleOrDefault(x => x.DeliveryId == signal.DeliveryId);
        if (existing != null)
        {
            if (existing.AssetId != signal.AssetId || existing.Kind != signal.Kind ||
                existing.Occurred != signal.Occurred.ToUnixTimeMilliseconds())
                throw new InvalidOperationException("Abweichende Meldung mit gleicher Zustell-ID.");
            return existing.Id;
        }
        var node = FindAsset(db, signal.AssetId);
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
            DeliveryId = signal.DeliveryId, AssetId = signal.AssetId, Kind = signal.Kind,
            Priority = signal.Kind switch
            {
                SignalKind.Brand or SignalKind.Überfall => Priority.Notfall,
                SignalKind.Einbruch or SignalKind.Sabotage => Priority.Alarm,
                SignalKind.Störung => Priority.Betriebsstörung,
                _ => Priority.Information
            },
            Occurred = signal.Occurred.ToUnixTimeMilliseconds(), SourcePath = string.Join(" / ", names)
        };
        db.Alarms.Add(row);
        db.SaveChanges();
        Record(db, row.Id, "Simulationsmeldung empfangen", "Simulator");
        db.SaveChanges();
        tx.Commit();
        return row.Id;
    }

    public bool Acknowledge(long id, string actor)
    {
        var identity = Hierarchy.Name(actor);
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var row = db.Alarms.Find(id) ?? throw new KeyNotFoundException("Unbekannte Meldung.");
        if (row.Acknowledged.HasValue) return false;
        row.Acknowledged = clock.GetUtcNow().ToUnixTimeMilliseconds();
        row.Operator = identity;
        Record(db, id, "Quittiert", identity);
        db.SaveChanges();
        tx.Commit();
        return true;
    }

    private void Record(StationDatabase db, long alarmId, string action, string actor) =>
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
        return db.Alarms.Count(x => x.Acknowledged == null);
    }

    public IReadOnlyList<Alarm> Alarms(bool openOnly, long? beforeId = null, int count = 100)
    {
        using var db = new StationDatabase(options);
        var query = db.Alarms.AsNoTracking();
        if (openOnly)
        {
            query = query.Where(x => x.Acknowledged == null);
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
            x.Acknowledged is long t ? DateTimeOffset.FromUnixTimeMilliseconds(t) : null, x.Operator)).ToList();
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
