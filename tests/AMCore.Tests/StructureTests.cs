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
        if (!station.HasUsers()) station.SetInitialPassword("Testbediener", "Test-12345", "Test-12345");
        return station;
    }

    private static void Seed(SqliteStation station)
    {
        var nord = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Nord");
        var werk = station.Add(station.SignIn("Testbediener", "Test-12345"), nord.Id, "Werk");
        station.Add(station.SignIn("Testbediener", "Test-12345"), werk.Id, "Halle");
        station.Add(station.SignIn("Testbediener", "Test-12345"), nord.Id, "Lager");
        station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Süd");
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
        var plan = target.ImportStructure(target.SignIn("Testbediener", "Test-12345"), StructureFile.Parse(json));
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
        var plan = station.ImportStructure(station.SignIn("Testbediener", "Test-12345"), nodes);
        Assert.Equal(0, plan.AdditionCount);
        Assert.Equal(5, plan.ExistingCount);
        Assert.Equal(before.ToArray(), Open().Assets().ToArray());
    }

    [Fact]
    public void ImportAddsOnlyMissingObjectsAndKeepsIdentityAndHistory()
    {
        var station = Open();
        var nord = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Nord");
        var halle = station.Add(station.SignIn("Testbediener", "Test-12345"), nord.Id, "Halle");
        var alarmId = station.Receive(new PanelSimulator(clock).Emit(halle.Id, SignalKind.Brand));
        var nodes = StructureFile.Parse(Document("""[ { "kind": "Kunde", "name": "NORD", "children": [ { "kind": "Standort", "name": "Halle", "children": [ { "kind": "Gebäude", "name": "Block A" } ] }, { "kind": "Standort", "name": "Neu" } ] } ]"""));
        var preview = station.PreviewStructure(nodes);
        Assert.Equal(2, preview.ExistingCount);
        Assert.Equal(2, preview.AdditionCount);
        Assert.Equal(2, station.Assets().Count);
        var plan = station.ImportStructure(station.SignIn("Testbediener", "Test-12345"), nodes);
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
        Assert.True(station.BeginWork(station.SignIn("Testbediener", "Test-12345"), alarmId));
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("[]")]
    [InlineData("""{ "format": "fremd", "version": 1, "nodes": [] }""")]
    [InlineData("""{ "format": "amcore-structure", "version": 2, "nodes": [] }""")]
    [InlineData("""{ "format": "amcore-structure", "version": 1 }""")]
    [InlineData("""{ "format": "amcore-structure", "version": 1, "nodes": [ { "kind": "Standort", "name": "Falsch" } ] }""")]
    [InlineData("""{ "format": "amcore-structure", "version": 1, "nodes": [ { "kind": "Kunde", "name": "A" }, { "kind": "Kunde", "name": "a" } ] }""")]
    [InlineData("""{ "format": "amcore-structure", "version": 1, "nodes": [ { "kind": "Kunde", "name": "   " } ] }""")]
    [InlineData("""{ "format": "amcore-structure", "version": 1, "nodes": [ { "kind": "Kunde", "name": "A", "extra": 1 } ] }""")]
    public void InvalidFilesAreRejectedWithHints(string json)
    {
        var error = Assert.Throws<StructureFormatException>(() => StructureFile.Parse(json));
        Assert.NotEmpty(error.Problems);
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
        var existing = station.Add(station.SignIn("Testbediener", "Test-12345"), null, "Bestand");
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = FileOf("station.db") }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TRIGGER FailAsset BEFORE INSERT ON Assets WHEN NEW.Name = 'Defekt' BEGIN SELECT RAISE(ABORT,'test asset write failed'); END;";
        command.ExecuteNonQuery();
        var nodes = StructureFile.Parse(Document("""[ { "kind": "Kunde", "name": "Neu", "children": [ { "kind": "Standort", "name": "Defekt" } ] } ]"""));
        Assert.Throws<Microsoft.EntityFrameworkCore.DbUpdateException>(() => station.ImportStructure(station.SignIn("Testbediener", "Test-12345"), nodes));
        Assert.Equal([existing], Open().Assets().ToArray());
        command.CommandText = "DROP TRIGGER FailAsset";
        command.ExecuteNonQuery();
        Assert.Equal(2, station.ImportStructure(station.SignIn("Testbediener", "Test-12345"), nodes).AdditionCount);
    }

    public void Dispose()
    {
        // Release pooled handles before deleting the temporary databases on Windows.
        SqliteConnection.ClearAllPools();
        Directory.Delete(folder, recursive: true);
    }
}
