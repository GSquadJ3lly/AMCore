using AMCore.Domain;
using AMCore.Infrastructure;
using AMCore.Simulator;
using Microsoft.Data.Sqlite;
using Xunit;

namespace AMCore.Tests;

public sealed class StationTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("amcore-tests-").FullName;
    private string FileName => Path.Combine(folder, "station.db");
    private readonly TimeProvider clock = TimeProvider.System;
    private SqliteStation Open()
    {
        var station = new SqliteStation(FileName, clock);
        station.Initialize();
        if (!station.HasUsers()) station.SetInitialPassword("Testbediener", "Test-12345", "Test-12345");
        return station;
    }

    [Fact]
    public void HierarchyPersistsThroughAllSevenLevels()
    {
        var station = Open();
        long? parent = null;
        foreach (var kind in Enum.GetValues<NodeKind>())
        {
            var node = station.Add(station.SignIn("Testbediener", "Test-12345"), parent, kind.ToString());
            Assert.Equal(kind, node.Kind);
            Assert.Equal(parent, node.ParentId);
            parent = node.Id;
        }
        Assert.Throws<InvalidOperationException>(() => station.Add(station.SignIn("Testbediener", "Test-12345"), parent, "Noch tiefer"));
        Assert.Equal(station.Assets().ToArray(), Open().Assets().ToArray());
    }

    [Fact]
    public void NamesAreUniqueWithinParentAndValidatedOnRename()
    {
        var station = Open();
        var root = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Nord");
        Assert.Throws<InvalidOperationException>(() => station.Add(station.SignIn("Testbediener", "Test-12345"), null, "nord"));
        var child = station.Add(station.SignIn("Testbediener", "Test-12345"), root.Id, "Nord");
        Assert.Throws<ArgumentException>(() => station.Rename(station.SignIn("Testbediener", "Test-12345"), child.Id, " "));
        Assert.Throws<KeyNotFoundException>(() => station.Add(station.SignIn("Testbediener", "Test-12345"), -1, "Quelle"));
        station.Rename(station.SignIn("Testbediener", "Test-12345"), child.Id, "  Halle  ");
        Assert.Equal("Halle", Open().Assets().Last().Name);
    }

    [Theory]
    [InlineData(SignalKind.Brand, Priority.Notfall)]
    [InlineData(SignalKind.Überfall, Priority.Notfall)]
    [InlineData(SignalKind.Einbruch, Priority.Alarm)]
    [InlineData(SignalKind.Sabotage, Priority.Alarm)]
    [InlineData(SignalKind.Störung, Priority.Betriebsstörung)]
    [InlineData(SignalKind.Technik, Priority.Information)]
    public void SimulateAcknowledgeAndReopen(SignalKind kind, Priority expected)
    {
        var station = Open();
        var root = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Werk");
        var source = station.Add(station.SignIn("Testbediener", "Test-12345"), root.Id, "Halle");
        var signal = new PanelSimulator(clock).Emit(source.Id, kind);
        var id = station.Receive(signal);
        var pending = Assert.Single(Open().Alarms(true));
        Assert.Equal(expected, pending.Priority);
        Assert.Equal("Werk / Halle", pending.SourcePath);
        Assert.Equal(1, station.OpenCount());
        station.Rename(station.SignIn("Testbediener", "Test-12345"), source.Id, "Halle 2");
        Assert.True(station.BeginWork(station.SignIn("Testbediener", "Test-12345"), id));
        Assert.False(station.BeginWork(station.SignIn("Testbediener", "Test-12345"), id));
        Assert.Equal(id, Open().Receive(signal));
        Assert.Single(Open().Alarms(true));
        station.CompleteAlarm(station.SignIn("Testbediener", "Test-12345"), id, "Fertig");
        Assert.Empty(station.Alarms(true));
        var historical = Assert.Single(station.Alarms(false));
        Assert.Equal(pending.SourcePath, historical.SourcePath);
        Assert.Equal("Testbediener", historical.Operator);
        Assert.NotNull(historical.Acknowledged);
        Assert.Collection(Open().Journal().Where(x => x.AlarmId != null), done => Assert.Contains("abgeschlossen", done.Action), ack => Assert.Equal("Bearbeitung übernommen", ack.Action),
            receipt => Assert.Equal("Simulator", receipt.Actor));
    }

    [Fact]
    public async Task ConcurrentDeliveryIsIdempotentAndConflictsAreVisible()
    {
        var station = Open();
        var source = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Nord");
        var signal = new PanelSimulator(clock).Emit(source.Id, SignalKind.Brand);
        var ids = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => station.Receive(signal))));
        Assert.Single(ids.Distinct());
        Assert.Throws<InvalidOperationException>(() => station.Receive(signal with { Kind = SignalKind.Störung }));
        Assert.Single(Open().Journal(), x => x.AlarmId != null);
        var acks = await Task.WhenAll(Enumerable.Range(0, 4).Select(i => Task.Run(() => station.BeginWork(station.SignIn("Testbediener", "Test-12345"), ids[0]))));
        Assert.Single(acks, x => x);
        Assert.Equal(2, Open().Journal().Count(x => x.AlarmId != null));
    }

    [Fact]
    public void FailedJournalInsertRollsBackBothReceiptAndAcknowledgement()
    {
        var station = Open();
        var source = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Nord");
        var simulator = new PanelSimulator(clock);
        long id = station.Receive(simulator.Emit(source.Id, SignalKind.Störung));
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = FileName }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TRIGGER FailJournal BEFORE INSERT ON Journal BEGIN SELECT RAISE(ABORT,'test journal unavailable'); END;";
        command.ExecuteNonQuery();
        var failed = simulator.Emit(source.Id, SignalKind.Brand);
        Assert.Throws<Microsoft.EntityFrameworkCore.DbUpdateException>(() => station.Receive(failed));
        Assert.Throws<Microsoft.EntityFrameworkCore.DbUpdateException>(() => station.BeginWork(station.SignIn("Testbediener", "Test-12345"), id));
        Assert.Equal(id, Assert.Single(Open().Alarms(true)).Id);
        Assert.Single(station.Journal(), x => x.AlarmId != null);
        command.CommandText = "DROP TRIGGER FailJournal";
        command.ExecuteNonQuery();
        Assert.NotEqual(id, station.Receive(failed));
    }

    [Fact]
    public void KeysetPagesRespectPriorityAndJournalSequence()
    {
        var station = Open();
        var source = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "West");
        var simulator = new PanelSimulator(clock);
        var urgent = station.Receive(simulator.Emit(source.Id, SignalKind.Brand));
        var normal = station.Receive(simulator.Emit(source.Id, SignalKind.Technik));
        Assert.Equal(urgent, Assert.Single(station.Alarms(true, count: 1)).Id);
        station.BeginWork(station.SignIn("Testbediener", "Test-12345"), urgent);
        Assert.Equal(normal, Assert.Single(station.Alarms(true, urgent)).Id);
        Assert.Equal(urgent, Assert.Single(station.Alarms(false, normal)).Id);
        var first = Assert.Single(station.Journal(count: 1));
        Assert.Equal(2, station.Journal(first.Id).Count(x => x.AlarmId != null));
    }

    [Fact]
    public void MovingPreservesAlarmSourceAndRecordsBothPaths()
    {
        var station = Open();
        var nord = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Nord");
        var nordWerk = station.Add(station.SignIn("Testbediener", "Test-12345"), nord.Id, "Werk");
        var halle = station.Add(station.SignIn("Testbediener", "Test-12345"), nordWerk.Id, "Halle");
        var sued = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Süd");
        var suedWerk = station.Add(station.SignIn("Testbediener", "Test-12345"), sued.Id, "Lager");
        var alarmId = station.Receive(new PanelSimulator(clock).Emit(halle.Id, SignalKind.Brand));

        station.Move(nordWerk.Id, sued.Id, station.SignIn("Testbediener", "Test-12345"));

        Assert.Equal(sued.Id, Assert.Single(station.Assets(), x => x.Id == nordWerk.Id).ParentId);
        Assert.Equal("Nord / Werk / Halle", Assert.Single(Open().Alarms(false)).SourcePath);
        var audit = Assert.Single(Open().Journal(), x => x.Action == "Objekt verschoben");
        Assert.Null(audit.AlarmId);
        Assert.Equal(nordWerk.Id, audit.AssetId);
        Assert.Contains("Von: Nord / Werk → Nach: Süd / Werk", audit.Details);
        Assert.Equal(alarmId, Assert.Single(Open().Alarms(false)).Id);
        Assert.Equal(suedWerk.Id, station.Assets().Single(x => x.Name == "Lager" && x.ParentId == sued.Id).Id);
    }

    [Fact]
    public void MoveRejectsNameConflictWithoutChangingTheTree()
    {
        var station = Open();
        var priorJournal = station.Journal().ToArray();
        var nord = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Nord");
        var sued = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Süd");
        var existing = station.Add(station.SignIn("Testbediener", "Test-12345"), nord.Id, "Werk");
        var candidate = station.Add(station.SignIn("Testbediener", "Test-12345"), sued.Id, "Werk");

        Assert.Throws<InvalidOperationException>(() => station.Move(candidate.Id, nord.Id, station.SignIn("Testbediener", "Test-12345")));

        Assert.Equal(sued.Id, station.Assets().Single(x => x.Id == candidate.Id).ParentId);
        Assert.Equal(priorJournal, station.Journal().ToArray());
        Assert.Equal(existing.Id, station.Assets().Single(x => x.ParentId == nord.Id).Id);
    }

    [Fact]
    public void FailedStructureJournalWriteRollsBackMoveAndArchive()
    {
        var station = Open();
        var priorJournal = station.Journal().ToArray();
        var nord = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Nord");
        var sued = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Süd");
        var werk = station.Add(station.SignIn("Testbediener", "Test-12345"), nord.Id, "Werk");
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = FileName }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TRIGGER FailAssetJournal BEFORE INSERT ON Journal WHEN NEW.AssetId IS NOT NULL BEGIN SELECT RAISE(ABORT,'test asset journal unavailable'); END;";
        command.ExecuteNonQuery();

        Assert.Throws<Microsoft.EntityFrameworkCore.DbUpdateException>(() => station.Move(werk.Id, sued.Id, station.SignIn("Testbediener", "Test-12345")));
        Assert.Equal(nord.Id, station.Assets().Single(x => x.Id == werk.Id).ParentId);
        Assert.Throws<Microsoft.EntityFrameworkCore.DbUpdateException>(() => station.Archive(werk.Id, station.SignIn("Testbediener", "Test-12345")));
        Assert.DoesNotContain(station.Assets(includeArchived: true), x => x.IsArchived);
        Assert.Equal(priorJournal, station.Journal().ToArray());
    }

    [Fact]
    public void ArchiveAndRestoreKeepHistoryAndBlockOperationsWhileArchived()
    {
        var station = Open();
        var nord = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Nord");
        var werk = station.Add(station.SignIn("Testbediener", "Test-12345"), nord.Id, "Werk");
        var halle = station.Add(station.SignIn("Testbediener", "Test-12345"), werk.Id, "Halle");
        var signal = new PanelSimulator(clock).Emit(halle.Id, SignalKind.Brand);
        var alarmId = station.Receive(signal);

        station.Archive(werk.Id, station.SignIn("Testbediener", "Test-12345"));

        Assert.Single(station.Assets());
        Assert.Equal(2, station.Assets(includeArchived: true).Count(x => x.IsArchived));
        Assert.Throws<InvalidOperationException>(() => station.Add(station.SignIn("Testbediener", "Test-12345"), werk.Id, "Neues Gebäude"));
        Assert.Throws<InvalidOperationException>(() => station.Receive(new PanelSimulator(clock).Emit(halle.Id, SignalKind.Störung)));
        Assert.Contains(station.Journal(), x => x.Action == "Objekt archiviert" && x.AssetId == werk.Id);

        station.Restore(werk.Id, station.SignIn("Testbediener", "Test-12345"));

        Assert.Equal(3, station.Assets().Count);
        Assert.DoesNotContain(station.Assets(includeArchived: true), x => x.IsArchived);
        Assert.Equal(alarmId, Assert.Single(station.Alarms(false)).Id);
        Assert.Equal("Nord / Werk / Halle", Assert.Single(station.Alarms(false)).SourcePath);
        Assert.Contains(station.Journal(), x => x.Action == "Objekt wiederhergestellt" && x.AssetId == werk.Id);
    }

    [Fact]
    public void RestoringAnOuterArchiveKeepsPreviouslyArchivedNestedGroupsArchived()
    {
        var station = Open();
        var nord = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Nord");
        var werk = station.Add(station.SignIn("Testbediener", "Test-12345"), nord.Id, "Werk");
        var halle = station.Add(station.SignIn("Testbediener", "Test-12345"), werk.Id, "Halle");

        station.Archive(halle.Id, station.SignIn("Testbediener", "Test-12345"));
        station.Archive(nord.Id, station.SignIn("Testbediener", "Test-12345"));
        Assert.Throws<InvalidOperationException>(() => station.Restore(halle.Id, station.SignIn("Testbediener", "Test-12345")));
        station.Restore(nord.Id, station.SignIn("Testbediener", "Test-12345"));

        Assert.Equal(2, station.Assets().Count);
        Assert.Equal(halle.Id, Assert.Single(station.Assets(includeArchived: true), x => x.IsArchived).Id);

        station.Restore(halle.Id, station.SignIn("Testbediener", "Test-12345"));

        Assert.Equal(3, station.Assets().Count);
    }

    [Fact]
    public void AreasSupportManyToManyAssignmentsAndJournalChanges()
    {
        var station = Open();
        var first = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Nord");
        var second = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Süd");
        var area = station.CreateArea(" Feuerwehr ", station.SignIn("Testbediener", "Test-12345"));

        Assert.Equal("Feuerwehr", area.Name);
        Assert.Throws<InvalidOperationException>(() => station.CreateArea("feuerwehr", station.SignIn("Testbediener", "Test-12345")));
        station.AssignArea(first.Id, area.Id, station.SignIn("Testbediener", "Test-12345"));
        station.AssignArea(second.Id, area.Id, station.SignIn("Testbediener", "Test-12345"));
        station.AssignArea(first.Id, area.Id, station.SignIn("Testbediener", "Test-12345"));

        Assert.Equal(2, station.AreaAssignments(areaId: area.Id).Count);
        Assert.Contains(station.AreaAssignments(assetId: first.Id), assignment => assignment.AreaName == area.Name);
        Assert.Equal(2, station.Journal().Count(entry => entry.Action == "Bereichszuordnung hinzugefügt"));

        station.RenameArea(area.Id, "Branddienst", station.SignIn("Testbediener", "Test-12345"));
        Assert.Equal("Branddienst", Assert.Single(station.Areas()).Name);
        station.UnassignArea(first.Id, area.Id, station.SignIn("Testbediener", "Test-12345"));
        Assert.Single(station.AreaAssignments(areaId: area.Id));
        station.DeleteArea(area.Id, station.SignIn("Testbediener", "Test-12345"));
        Assert.Empty(station.Areas());
        Assert.Empty(station.AreaAssignments());
        Assert.Contains(station.Journal(), entry => entry.Action == "Bereich umbenannt");
        Assert.Contains(station.Journal(), entry => entry.Action == "Bereich gelöscht");
    }

    [Fact]
    public void AreaAssignmentRejectsArchivedAssetsAndRollsBackWhenJournalFails()
    {
        var station = Open();
        var asset = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Nord");
        var area = station.CreateArea("Feuerwehr", station.SignIn("Testbediener", "Test-12345"));
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = FileName }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TRIGGER FailAreaJournal BEFORE INSERT ON Journal WHEN NEW.Action = 'Bereichszuordnung hinzugefügt' BEGIN SELECT RAISE(ABORT,'test area journal unavailable'); END;";
        command.ExecuteNonQuery();

        Assert.Throws<Microsoft.EntityFrameworkCore.DbUpdateException>(() => station.AssignArea(asset.Id, area.Id, station.SignIn("Testbediener", "Test-12345")));
        Assert.Empty(station.AreaAssignments());
        command.CommandText = "DROP TRIGGER FailAreaJournal";
        command.ExecuteNonQuery();
        station.AssignArea(asset.Id, area.Id, station.SignIn("Testbediener", "Test-12345"));
        station.Archive(asset.Id, station.SignIn("Testbediener", "Test-12345"));
        Assert.Throws<InvalidOperationException>(() => station.AssignArea(asset.Id, area.Id, station.SignIn("Testbediener", "Test-12345")));
        station.Restore(asset.Id, station.SignIn("Testbediener", "Test-12345"));
        Assert.Single(station.AreaAssignments());
    }

    [Fact]
    public void MigrationPreservesExistingAssetsAlarmsAndJournal()
    {
        var path = Path.Combine(folder, "legacy.db");
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString()))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE "__EFMigrationsHistory" ("MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY, "ProductVersion" TEXT NOT NULL);
                INSERT INTO "__EFMigrationsHistory" VALUES ('20261129000100_Station', '10.0.15');
                CREATE TABLE Assets (Id INTEGER PRIMARY KEY, ParentId INTEGER REFERENCES Assets(Id), Kind INTEGER NOT NULL CHECK(Kind BETWEEN 0 AND 6), Name TEXT NOT NULL CHECK(length(Name) BETWEEN 1 AND 100));
                CREATE UNIQUE INDEX AssetName ON Assets(ifnull(ParentId, 0), Name COLLATE NOCASE);
                CREATE TABLE Alarms (Id INTEGER PRIMARY KEY, DeliveryId TEXT NOT NULL UNIQUE, AssetId INTEGER NOT NULL REFERENCES Assets(Id), SourcePath TEXT NOT NULL, Kind INTEGER NOT NULL, Priority INTEGER NOT NULL, Occurred INTEGER NOT NULL, Acknowledged INTEGER, Operator TEXT, CHECK ((Acknowledged IS NULL) = (Operator IS NULL)));
                CREATE INDEX OpenPriority ON Alarms(Priority DESC, Id DESC) WHERE Acknowledged IS NULL;
                CREATE TABLE Journal (Id INTEGER PRIMARY KEY, AlarmId INTEGER NOT NULL REFERENCES Alarms(Id), Action TEXT NOT NULL, Actor TEXT NOT NULL, Time INTEGER NOT NULL);
                INSERT INTO Assets VALUES (1, NULL, 0, 'Altbestand');
                INSERT INTO Alarms VALUES (1, 'a23e4567-e89b-12d3-a456-426614174000', 1, 'Altbestand', 0, 4, 1000, NULL, NULL);
                INSERT INTO Journal VALUES (1, 1, 'Simulationsmeldung empfangen', 'Simulator', 1000);
                """;
            command.ExecuteNonQuery();
        }

        var station = new SqliteStation(path, clock);
        station.Initialize();
        station.Initialize();

        Assert.Equal("Altbestand", Assert.Single(station.Assets()).Name);
        Assert.Equal("Altbestand", Assert.Single(station.Alarms(false)).SourcePath);
        var journal = Assert.Single(station.Journal());
        Assert.Equal(1, journal.AlarmId);
        Assert.Null(journal.AssetId);
        Assert.Equal("Simulationsmeldung empfangen", journal.Action);
        station.SetInitialPassword("Testbediener", "Test-12345", "Test-12345");
        station.Move(1, null, station.SignIn("Testbediener", "Test-12345"));
        Assert.Equal("Altbestand", Assert.Single(station.Assets()).Name);
    }

    public void Dispose()
    {
        // Release pooled handles before deleting the temporary database on Windows.
        SqliteConnection.ClearAllPools();
        Directory.Delete(folder, recursive: true);
    }
}
