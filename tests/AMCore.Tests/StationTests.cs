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

    public void Dispose()
    {
        // Release pooled handles before deleting the temporary database on Windows.
        SqliteConnection.ClearAllPools();
        Directory.Delete(folder, recursive: true);
    }
}
