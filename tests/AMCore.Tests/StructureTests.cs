using AMCore.Application;
using AMCore.Domain;
using AMCore.Infrastructure;
using AMCore.Simulator;
using Microsoft.Data.Sqlite;
using Xunit;

namespace AMCore.Tests;

public sealed class StructureTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("amcore-structure-").FullName;
    private readonly TimeProvider clock = TimeProvider.System;
    private string FileOf(string name) => Path.Combine(folder, name);

    private SqliteStation Open(string name = "station.db")
    {
        var station = new SqliteStation(FileOf(name), clock);
        station.Initialize();
        return station;
    }

    private static void Seed(SqliteStation station)
    {
        var nord = station.Add(null, "Nord");
        var werk = station.Add(nord.Id, "Werk");
        station.Add(werk.Id, "Halle");
        station.Add(nord.Id, "Lager");
        station.Add(null, "Süd");
    }

    private static string Document(string nodes) =>
        $$"""{ "format": "amcore-structure", "version": 1, "nodes": {{nodes}} }""";

    private static string[] Paths(IReadOnlyList<Asset> assets)
    {
        var byId = assets.ToDictionary(x => x.Id);
        string PathOf(Asset asset) => asset.ParentId is long parent ? PathOf(byId[parent]) + " / " + asset.Name : asset.Name;
        return assets.Select(x => $"{x.Kind}: {PathOf(x)}").Order(StringComparer.Ordinal).ToArray();
    }

    [Fact]
    public void ExportedStructureRebuildsIdenticalTreeInEmptyStation()
    {
        var source = Open("a.db");
        Seed(source);
        var json = StructureFile.Serialize(source.Assets());
        var target = Open("b.db");
        var plan = target.ImportStructure(StructureFile.Parse(json));
        Assert.Equal(5, plan.AdditionCount);
        Assert.Equal(0, plan.ExistingCount);
        Assert.Equal(Paths(source.Assets()), Paths(Open("b.db").Assets()));
        Assert.Equal(json, StructureFile.Serialize(target.Assets()));
    }

    [Fact]
    public void RepeatedImportChangesNothing()
    {
        var station = Open();
        Seed(station);
        var before = station.Assets();
        var nodes = StructureFile.Parse(StructureFile.Serialize(before));
        Assert.Equal(0, station.PreviewStructure(nodes).AdditionCount);
        var plan = station.ImportStructure(nodes);
        Assert.Equal(0, plan.AdditionCount);
        Assert.Equal(5, plan.ExistingCount);
        Assert.Equal(before.ToArray(), Open().Assets().ToArray());
    }

    [Fact]
    public void ImportAddsOnlyMissingObjectsAndKeepsIdentityAndHistory()
    {
        var station = Open();
        var nord = station.Add(null, "Nord");
        var halle = station.Add(nord.Id, "Halle");
        var alarmId = station.Receive(new PanelSimulator(clock).Emit(halle.Id, SignalKind.Brand));
        var nodes = StructureFile.Parse(Document("""[ { "kind": "Kunde", "name": "NORD", "children": [ { "kind": "Standort", "name": "Halle", "children": [ { "kind": "Gebäude", "name": "Block A" } ] }, { "kind": "Standort", "name": "Neu" } ] } ]"""));
        var preview = station.PreviewStructure(nodes);
        Assert.Equal(2, preview.ExistingCount);
        Assert.Equal(2, preview.AdditionCount);
        Assert.Equal(2, station.Assets().Count);
        var plan = station.ImportStructure(nodes);
        Assert.Equal(2, plan.AdditionCount);
        var assets = Open().Assets();
        Assert.Equal(4, assets.Count);
        Assert.Contains(nord, assets);
        Assert.Contains(halle, assets);
        Assert.Equal(
            ["Gebäude: Nord / Halle / Block A", "Kunde: Nord", "Standort: Nord / Halle", "Standort: Nord / Neu"],
            Paths(assets));
        var alarm = Assert.Single(Open().Alarms(false));
        Assert.Equal("Nord / Halle", alarm.SourcePath);
        Assert.True(Open().Acknowledge(alarmId, "Testbediener"));
    }

    [Fact]
    public void StructureV2ImportsAreaMembershipsAdditivelyAndIdempotently()
    {
        var source = Open("source.db");
        var root = source.Add(null, "Nord");
        var child = source.Add(root.Id, "Werk");
        var sourceArea = source.CreateArea("Einsatz", "Operator");
        source.AssignArea(root.Id, sourceArea.Id, "Operator");
        source.AssignArea(child.Id, sourceArea.Id, "Operator");
        var json = StructureFile.Serialize(source.Assets(), source.AreaAssignments());

        Assert.Contains("\"version\": 2", json);
        Assert.Contains("\"areas\"", json);
        var nodes = StructureFile.Parse(json);
        var target = Open("target.db");
        var existingRoot = target.Add(null, "Nord");
        var localArea = target.CreateArea("Lokal", "Operator");
        target.AssignArea(existingRoot.Id, localArea.Id, "Operator");

        Assert.Equal(1, target.ImportStructure(nodes).AdditionCount);

        var areas = target.Areas();
        var importedArea = Assert.Single(areas, area => area.Name == "Einsatz");
        Assert.Equal(1, areas.Count(area => area.Name.Equals("Einsatz", StringComparison.OrdinalIgnoreCase)));
        Assert.Contains(target.AreaAssignments(assetId: existingRoot.Id), assignment => assignment.AreaId == localArea.Id);
        Assert.Contains(target.AreaAssignments(assetId: existingRoot.Id), assignment => assignment.AreaId == importedArea.Id);
        var importedChild = Assert.Single(target.Assets(), asset => asset.ParentId == existingRoot.Id);
        Assert.Contains(target.AreaAssignments(assetId: importedChild.Id), assignment => assignment.AreaId == importedArea.Id);
        var journalCount = target.Journal().Count;

        Assert.Equal(0, target.ImportStructure(nodes).AdditionCount);
        Assert.Equal(journalCount, target.Journal().Count);
        Assert.Equal(2, target.AreaAssignments(areaId: importedArea.Id).Count);
    }

    [Fact]
    public void VersionOneStructureRemainsReadableWithoutAreaAssignments()
    {
        var nodes = StructureFile.Parse(Document("""[ { "kind": "Kunde", "name": "Alt" } ]"""));

        Assert.Empty(Assert.Single(nodes).Areas);
        var station = Open();
        Assert.Equal(1, station.ImportStructure(nodes).AdditionCount);
        Assert.Empty(station.AreaAssignments());
    }

    [Fact]
    public void ExportPreservesNamesDistinctUnderSqliteNoCase()
    {
        var source = Open("source.db");
        var root = source.Add(null, "Nord");
        var lower = source.CreateArea("über", "Operator");
        var upper = source.CreateArea("ÜBER", "Operator");
        source.AssignArea(root.Id, lower.Id, "Operator");
        source.AssignArea(root.Id, upper.Id, "Operator");

        var nodes = StructureFile.Parse(StructureFile.Serialize(source.Assets(), source.AreaAssignments()));
        Assert.Equal(2, Assert.Single(nodes).Areas.Count);
        var target = Open("target.db");
        target.ImportStructure(nodes);
        Assert.Equal(2, target.Areas().Count);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("[]")]
    [InlineData("""{ "format": "fremd", "version": 1, "nodes": [] }""")]
    [InlineData("""{ "format": "amcore-structure", "version": 3, "nodes": [] }""")]
    [InlineData("""{ "format": "amcore-structure", "version": 1 }""")]
    [InlineData("""{ "format": "amcore-structure", "version": 1, "nodes": [ { "kind": "Standort", "name": "Falsch" } ] }""")]
    [InlineData("""{ "format": "amcore-structure", "version": 1, "nodes": [ { "kind": "Kunde", "name": "A" }, { "kind": "Kunde", "name": "a" } ] }""")]
    [InlineData("""{ "format": "amcore-structure", "version": 1, "nodes": [ { "kind": "Kunde", "name": "   " } ] }""")]
    [InlineData("""{ "format": "amcore-structure", "version": 1, "nodes": [ { "kind": "Kunde", "name": "A", "extra": 1 } ] }""")]
    [InlineData("""{ "format": "amcore-structure", "version": 1, "nodes": [ { "kind": "Kunde", "name": "A", "areas": ["Bereich"] } ] }""")]
    [InlineData("""{ "format": "amcore-structure", "version": 2, "nodes": [ { "kind": "Kunde", "name": "A", "areas": ["Bereich", "bereich"] } ] }""")]
    public void InvalidFilesAreRejectedWithHints(string json)
    {
        var error = Assert.Throws<StructureFormatException>(() => StructureFile.Parse(json));
        Assert.NotEmpty(error.Problems);
    }

    [Theory]
    [InlineData("""{ "format": "amcore-structure", "format": "amcore-structure", "version": 1, "nodes": [] }""")]
    [InlineData("""{ "format": "amcore-structure", "version": 1, "nodes": [], "nodes": [] }""")]
    public void DuplicateRootFieldsAreRejected(string json)
    {
        var error = Assert.Throws<StructureFormatException>(() => StructureFile.Parse(json));
        Assert.Contains(error.Problems, problem => problem.Contains("kommt doppelt vor"));
    }

    [Fact]
    public void LevelBelowDetectorIsRejected()
    {
        var kinds = Enum.GetValues<NodeKind>();
        var open = string.Concat(kinds.Select((kind, i) => $$"""{ "kind": "{{kind}}", "name": "N{{i}}", "children": [ """));
        var close = string.Concat(kinds.Select(_ => "] }"));
        var json = Document("[" + open + """{ "kind": "Melder", "name": "Zu tief" }""" + close + "]");
        var error = Assert.Throws<StructureFormatException>(() => StructureFile.Parse(json));
        Assert.Contains(error.Problems, x => x.Contains("keine weitere Ebene"));
    }

    [Fact]
    public void FailureInTheMiddleOfImportRollsBackEveryNewObject()
    {
        var station = Open();
        var existing = station.Add(null, "Bestand");
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = FileOf("station.db") }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TRIGGER FailAsset BEFORE INSERT ON Assets WHEN NEW.Name = 'Defekt' BEGIN SELECT RAISE(ABORT,'test asset write failed'); END;";
        command.ExecuteNonQuery();
        var nodes = StructureFile.Parse(Document("""[ { "kind": "Kunde", "name": "Neu", "children": [ { "kind": "Standort", "name": "Defekt" } ] } ]"""));
        Assert.Throws<Microsoft.EntityFrameworkCore.DbUpdateException>(() => station.ImportStructure(nodes));
        Assert.Equal([existing], Open().Assets().ToArray());
        command.CommandText = "DROP TRIGGER FailAsset";
        command.ExecuteNonQuery();
        Assert.Equal(2, station.ImportStructure(nodes).AdditionCount);
    }

    [Fact]
    public void AreaJournalFailureRollsBackImportedObjectsAndAreas()
    {
        var station = Open();
        var existing = station.Add(null, "Bestand");
        var journalCount = station.Journal().Count;
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = FileOf("station.db") }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TRIGGER FailImportedAreaJournal BEFORE INSERT ON Journal WHEN NEW.Action = 'Bereichszuordnung hinzugefügt' BEGIN SELECT RAISE(ABORT,'test imported area journal failed'); END;";
        command.ExecuteNonQuery();
        var nodes = StructureFile.Parse("""{ "format": "amcore-structure", "version": 2, "nodes": [ { "kind": "Kunde", "name": "Neu", "areas": ["Einsatz"] } ] }""");

        Assert.Throws<Microsoft.EntityFrameworkCore.DbUpdateException>(() => station.ImportStructure(nodes));
        Assert.Equal([existing], station.Assets().ToArray());
        Assert.Empty(station.Areas());
        Assert.Empty(station.AreaAssignments());
        Assert.Equal(journalCount, station.Journal().Count);
        command.CommandText = "DROP TRIGGER FailImportedAreaJournal";
        command.ExecuteNonQuery();
        Assert.Equal(1, station.ImportStructure(nodes).AdditionCount);
        Assert.Single(station.AreaAssignments());
    }

    public void Dispose()
    {
        // Release pooled handles before deleting the temporary databases on Windows.
        SqliteConnection.ClearAllPools();
        Directory.Delete(folder, recursive: true);
    }
}
