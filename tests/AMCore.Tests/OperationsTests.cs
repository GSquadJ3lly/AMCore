using AMCore.Application;
using AMCore.Domain;
using AMCore.Infrastructure;
using AMCore.Simulator;
using Microsoft.Data.Sqlite;
using Xunit;

namespace AMCore.Tests;

public sealed class OperationsTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("amcore-ops-").FullName;
    private readonly TimeProvider clock = TimeProvider.System;
    private string FileOf(string name) => Path.Combine(folder, name);

    private SqliteStation Open(string name = "station.db")
    {
        var station = new SqliteStation(FileOf(name), clock);
        station.Initialize();
        return station;
    }

    [Fact]
    public void FirstSignInCreatesLocalAdminAndSecondAccountNeedsPassword()
    {
        var station = Open();
        Assert.False(station.HasUsers());
        var admin = station.SignIn("Chef", null);
        Assert.Equal(StationRole.Administrator, admin.Role);
        Assert.True(station.HasUsers());
        station.CreateUser(admin, "Op", StationRole.Operator, "geheim123");
        station.CreateUser(admin, "Gast", StationRole.Betrachter, null);
        Assert.Equal(3, station.Users().Count);
        var op = Open().SignIn("Op", "geheim123");
        Assert.Equal(StationRole.Operator, op.Role);
        Assert.Throws<UnauthorizedAccessException>(() => Open().SignIn("Op", "falsch"));
        Assert.Throws<UnauthorizedAccessException>(() => Open().SignIn("Unbekannt", null));
        Assert.Throws<UnauthorizedAccessException>(() => station.CreateUser(op, "X", StationRole.Operator, null));
        Assert.Throws<InvalidOperationException>(() => station.SetRole(admin, "Chef", StationRole.Operator));
    }

    [Fact]
    public void PlanSurvivesRestartAndStepsFollowAlarm()
    {
        var station = Open();
        var admin = station.SignIn("Admin", null);
        var source = station.Add(null, "Werk");
        station.SavePlan(admin, SignalKind.Brand,
        [
            new PlanStep(0, "Objekt anrufen", 5),
            new PlanStep(0, "Leitstelle informieren", 10)
        ]);
        var id = station.Receive(new PanelSimulator(clock).Emit(source.Id, SignalKind.Brand));
        Assert.Equal(0, station.Detail(id).PlanVersion);
        station.BeginWork(admin, id);
        var detail = station.Detail(id);
        Assert.Equal(1, detail.PlanVersion);
        Assert.Equal(2, detail.Steps.Count);
        Assert.All(detail.Steps, x => Assert.Equal(StepState.Ausstehend, x.State));
        station.CompleteStep(admin, id, detail.Steps[0].Id);
        Assert.Throws<InvalidOperationException>(() => station.CompleteAlarm(admin, id, "Fertig"));
        station.CompleteStep(admin, id, detail.Steps[1].Id);
        station.CompleteAlarm(admin, id, "Fertig");
        var done = Open().Detail(id);
        Assert.Equal(AlarmState.Erledigt, done.State);
        Assert.All(done.Steps, x => Assert.Equal(StepState.Erledigt, x.State));
        Assert.Contains("Fertig", done.Notes);
        Assert.Equal(1, Open().Plans().Single().Version);
    }

    [Fact]
    public void ViewerCannotOperateAndNotesAreJournaled()
    {
        var station = Open();
        var admin = station.SignIn("Admin", null);
        station.CreateUser(admin, "Gast", StationRole.Betrachter, null);
        var viewer = station.SignIn("Gast", null);
        var source = station.Add(null, "Werk");
        var id = station.Receive(new PanelSimulator(clock).Emit(source.Id, SignalKind.Einbruch));
        Assert.Throws<UnauthorizedAccessException>(() => station.BeginWork(viewer, id));
        Assert.Throws<UnauthorizedAccessException>(() => station.AddNote(viewer, id, "X"));
        Assert.Throws<UnauthorizedAccessException>(() => station.CompleteAlarm(viewer, id, "X"));
        station.BeginWork(admin, id);
        station.AddNote(admin, id, "Kunde erreicht");
        station.CompleteAlarm(admin, id, "Abschluss");
        var journal = Open().Journal();
        Assert.Contains(journal, x => x.Action.Contains("Kunde erreicht"));
        Assert.Contains(journal, x => x.Action.Contains("Abschluss"));
    }

    [Fact]
    public void SettingsAreValidatedAndAudited()
    {
        var station = Open();
        var admin = station.SignIn("Admin", null);
        station.SaveSetting(admin, StationSettings.Company, "Mein Betrieb");
        station.SaveSetting(admin, StationSettings.AutoRefresh, "30");
        Assert.Throws<ArgumentException>(() => station.SaveSetting(admin, StationSettings.AutoRefresh, "999"));
        Assert.Throws<ArgumentException>(() => station.SaveSetting(admin, "unbekannt", "x"));
        Assert.Throws<ArgumentException>(() => station.SaveSetting(admin, StationSettings.Accent, "lila"));
        var settings = station.Settings();
        Assert.Equal("Mein Betrieb", settings.Single(x => x.Key == StationSettings.Company).Value);
        var audit = station.Audit();
        Assert.Contains(audit, x => x.Action.Contains(StationSettings.Company));
        Assert.All(audit, x => Assert.Null(x.AlarmId));
    }

    [Fact]
    public void BackupIsConsistentAndOnlyForAdmins()
    {
        var station = Open();
        var admin = station.SignIn("Admin", null);
        station.CreateUser(admin, "Op", StationRole.Operator, null);
        var op = station.SignIn("Op", null);
        var source = station.Add(null, "Werk");
        station.Receive(new PanelSimulator(clock).Emit(source.Id, SignalKind.Brand));
        Assert.Throws<UnauthorizedAccessException>(() => station.Backup(op, folder));
        var file = station.Backup(admin, Path.Combine(folder, "backup"));
        Assert.True(File.Exists(file));
        var copy = new SqliteStation(file, clock);
        copy.Initialize();
        Assert.Single(copy.Alarms(false));
        Assert.Single(copy.Assets());
        Assert.Contains(Open().Audit(), x => x.Action.Contains("Datensicherung"));
    }

    [Fact]
    public void MigrationKeepsExistingAlarmsAndJournal()
    {
        var file = FileOf("alt.db");
        using (var connection = new SqliteConnection($"Data Source={file}"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE Assets (Id INTEGER PRIMARY KEY, ParentId INTEGER REFERENCES Assets(Id), Kind INTEGER NOT NULL, Name TEXT NOT NULL);
                CREATE TABLE Alarms (Id INTEGER PRIMARY KEY, DeliveryId TEXT NOT NULL UNIQUE, AssetId INTEGER NOT NULL REFERENCES Assets(Id),
                    SourcePath TEXT NOT NULL, Kind INTEGER NOT NULL, Priority INTEGER NOT NULL, Occurred INTEGER NOT NULL,
                    Acknowledged INTEGER, Operator TEXT, CHECK ((Acknowledged IS NULL) = (Operator IS NULL)));
                CREATE TABLE Journal (Id INTEGER PRIMARY KEY, AlarmId INTEGER NOT NULL REFERENCES Alarms(Id), Action TEXT NOT NULL, Actor TEXT NOT NULL, Time INTEGER NOT NULL);
                INSERT INTO Assets VALUES (1, NULL, 0, 'Werk');
                INSERT INTO Alarms VALUES (1, '11111111-1111-1111-1111-111111111111', 1, 'Werk', 0, 4, 1000, NULL, NULL);
                INSERT INTO Journal VALUES (1, 1, 'Alt', 'Alt', 1000);
                CREATE TABLE __EFMigrationsHistory (MigrationId TEXT NOT NULL PRIMARY KEY, ProductVersion TEXT NOT NULL);
                INSERT INTO __EFMigrationsHistory VALUES ('20261129000100_Station', '10.0.0');
                """;
            command.ExecuteNonQuery();
        }
        var station = new SqliteStation(file, clock);
        station.Initialize();
        var alarm = Assert.Single(station.Alarms(false));
        Assert.Equal("Werk", alarm.SourcePath);
        Assert.Single(station.Journal());
        var admin = station.SignIn("Admin", null);
        station.BeginWork(admin, alarm.Id);
        Assert.Equal(AlarmState.InBearbeitung, station.Detail(alarm.Id).State);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(folder, recursive: true);
    }
}
