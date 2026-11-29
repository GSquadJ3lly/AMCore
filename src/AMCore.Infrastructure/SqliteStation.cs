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

    public IReadOnlyList<Asset> Assets()
    {
        using var db = new StationDatabase(options);
        return db.Assets.OrderBy(x => x.Id).Select(x => new Asset(x.Id, x.ParentId, x.Kind, x.Name)).ToList();
    }

    public Asset Add(long? parentId, string name)
    {
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var parent = parentId is long id ? FindAsset(db, id) : null;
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
        FindAsset(db, id).Name = Hierarchy.Name(name);
        SaveAsset(db);
    }

    private static void SaveAsset(StationDatabase db)
    {
        try { db.SaveChanges(); }
        catch (DbUpdateException e) when (e.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
        { throw new InvalidOperationException("Dieser Name ist auf der Ebene bereits vergeben.", e); }
    }

    private static AssetRow FindAsset(StationDatabase db, long id) =>
        db.Assets.Find(id) ?? throw new KeyNotFoundException("Das Objekt wurde nicht gefunden.");

    public StructurePlan PreviewStructure(IReadOnlyList<StructureNode> nodes) =>
        StructurePlanner.Plan(Assets(), nodes);

    // Plant gegen den Bestand innerhalb der Schreibtransaktion. Jeder Fehler verwirft alle neuen Objekte.
    public StructurePlan ImportStructure(IReadOnlyList<StructureNode> nodes)
    {
        using var db = new StationDatabase(options);
        using var tx = db.Database.BeginTransaction();
        var assets = db.Assets.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new Asset(x.Id, x.ParentId, x.Kind, x.Name)).ToList();
        var plan = StructurePlanner.Plan(assets, nodes);
        ApplyPlan(db, null, plan.Roots);
        tx.Commit();
        return plan;
    }

    private static void ApplyPlan(StationDatabase db, long? parentId, IReadOnlyList<PlanEntry> entries)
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
            ApplyPlan(db, row?.Id ?? entry.ExistingId, entry.Children);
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
            .Select(x => new JournalEntry(x.Id, x.AlarmId, x.Action, x.Actor, DateTimeOffset.FromUnixTimeMilliseconds(x.Time))).ToList();
    }
}
