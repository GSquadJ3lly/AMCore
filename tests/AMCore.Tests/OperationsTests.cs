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
        station.SetInitialPassword("Chef", "Test-12345", "Test-12345");
        var admin = station.SignIn("Chef", "Test-12345");
        Assert.Throws<UnauthorizedAccessException>(() => station.SignIn("Chef", null));
        Assert.Throws<UnauthorizedAccessException>(() => station.SignIn("Chef", "falsch"));
        Assert.Equal(StationRole.Administrator, admin.Role);
        Assert.True(station.HasUsers());
        station.CreateUser(admin, "Op", StationRole.Operator, "geheim123");
        station.CreateUser(admin, "Gast", StationRole.Betrachter, "Test-12345");
        Assert.Equal(3, station.Users().Count);
        var op = Open().SignIn("Op", "geheim123");
        Assert.Equal(StationRole.Operator, op.Role);
        Assert.Throws<UnauthorizedAccessException>(() => Open().SignIn("Op", "falsch"));
        Assert.Throws<UnauthorizedAccessException>(() => Open().SignIn("Unbekannt", null));
        Assert.Throws<UnauthorizedAccessException>(() => station.CreateUser(op, "X", StationRole.Operator, "Test-12345"));
        Assert.Throws<InvalidOperationException>(() => station.SetRole(admin, "Chef", StationRole.Operator));
    }

    [Fact]
    public void PlanSurvivesRestartAndStepsFollowAlarm()
    {
        var station = Open();
        station.SetInitialPassword("Admin", "Test-12345", "Test-12345");
        var admin = station.SignIn("Admin", "Test-12345");
        var source = station.Add(admin, null, "Werk");
        station.SavePlan(admin, SignalKind.Brand,
        [
            new PlanStep(0, "Objekt anrufen", 5),
            new PlanStep(0, "Leitstelle informieren", 10)
        ]);
        var id = station.Receive(new PanelSimulator(clock).Emit(source.Id, SignalKind.Brand));
        Assert.Equal(0, station.Detail(id).PlanVersion);
        Assert.Throws<InvalidOperationException>(() => station.CompleteAlarm(admin, id, "Zu früh"));
        station.BeginWork(admin, id);
        station = Open();
        admin = station.SignIn("Admin", "Test-12345");
        Assert.Equal(id, Assert.Single(station.Alarms(true)).Id);
        Assert.Equal((0, 1, 1), station.Counts());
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
        station.SetInitialPassword("Admin", "Test-12345", "Test-12345");
        var admin = station.SignIn("Admin", "Test-12345");
        station.CreateUser(admin, "Gast", StationRole.Betrachter, "Test-12345");
        var viewer = station.SignIn("Gast", "Test-12345");
        var source = station.Add(admin, null, "Werk");
        var id = station.Receive(new PanelSimulator(clock).Emit(source.Id, SignalKind.Einbruch));
        Assert.Throws<UnauthorizedAccessException>(() => station.Add(viewer, null, "Fremd"));
        station.SignOut(admin);
        Assert.Throws<UnauthorizedAccessException>(() => station.Rename(admin, source.Id, "Fremd"));
        admin = station.SignIn("Admin", "Test-12345");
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
        station.SetInitialPassword("Admin", "Test-12345", "Test-12345");
        var admin = station.SignIn("Admin", "Test-12345");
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
        station.SetInitialPassword("Admin", "Test-12345", "Test-12345");
        var admin = station.SignIn("Admin", "Test-12345");
        station.CreateUser(admin, "Op", StationRole.Operator, "Test-12345");
        var op = station.SignIn("Op", "Test-12345");
        var source = station.Add(admin, null, "Werk");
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
        station.SetInitialPassword("Admin", "Test-12345", "Test-12345");
        var admin = station.SignIn("Admin", "Test-12345");
        station.BeginWork(admin, alarm.Id);
        Assert.Equal(AlarmState.InBearbeitung, station.Detail(alarm.Id).State);
    }

    [Fact]
    public void StackPagesIncludeAllActiveAlarms()
    {
        var station = Open();
        station.SetInitialPassword("Admin", "Test-12345", "Test-12345");
        var admin = station.SignIn("Admin", "Test-12345");
        var asset = station.Add(admin, null, "Standort");
        var simulator = new PanelSimulator(clock);
        var first = station.Receive(simulator.Emit(asset.Id, SignalKind.Brand));
        station.BeginWork(admin, first);
        for (var i = 0; i < 100; i++) station.Receive(simulator.Emit(asset.Id, SignalKind.Brand));
        var page = station.Alarms(true);
        Assert.Equal(100, page.Count);
        Assert.Equal(first, Assert.Single(station.Alarms(true, page[^1].Id)).Id);
        Assert.Equal((100, 1, 101), station.Counts());
    }

    [Fact]
    public void LegacyPasswordlessAccountRequiresMatchingWindowsIdentityAndConfirmation()
    {
        var station = Open();
        using var connection = new SqliteConnection($"Data Source={FileOf("station.db")}");
        connection.Open();
        using var insert = connection.CreateCommand();
        insert.CommandText = "INSERT INTO Users(Account,Role,Password,Created) VALUES ($account,0,NULL,0)";
        insert.Parameters.AddWithValue("$account", Environment.UserName);
        insert.ExecuteNonQuery();
        Assert.Throws<UnauthorizedAccessException>(() => station.SignIn(Environment.UserName, ""));
        Assert.Throws<ArgumentException>(() => station.SetInitialPassword(Environment.UserName, "Test-12345", "anders"));
        station.SetInitialPassword(Environment.UserName, "Test-12345", "Test-12345");
        Assert.True(station.SignIn(Environment.UserName, "Test-12345").IsAdmin);
        Assert.Throws<UnauthorizedAccessException>(() => station.SetInitialPassword(Environment.UserName, "Test-67890", "Test-67890"));
    }

    [Fact]
    public void ReportFreezesCustomerPlanAndRecordsOperatorProtocol()
    {
        var station = Open();
        station.SetInitialPassword("Admin", "Test-12345", "Test-12345");
        var admin = station.SignIn("Admin", "Test-12345");
        var customer = station.Add(admin, null, "Prüfkunde");
        var site = station.Add(admin, customer.Id, "Standort");
        station.SavePlan(admin, SignalKind.Brand, [new(1, "Global", 10)]);
        station.SavePlan(admin, SignalKind.Brand, [new(1, "Kundenplan", 5)], customer.Id);
        Assert.Throws<UnauthorizedAccessException>(() => station.RecordReport(new("", StationRole.Betrachter, ""),
            site.Id, SignalKind.Brand, IntakeChannel.Telefon, "Anruf"));
        var id = station.RecordReport(admin, site.Id, SignalKind.Brand, IntakeChannel.Telefon, "Rauch gemeldet");
        station.SavePlan(admin, SignalKind.Brand, [new(1, "Neue Fassung", 5)], customer.Id);
        var detail = Open().Detail(id);
        Assert.Equal("Rauch gemeldet", detail.Alarm.Report);
        Assert.Equal(IntakeChannel.Telefon, detail.Alarm.Channel);
        Assert.Equal("Kundenplan", Assert.Single(detail.Steps).Text);
        Assert.Equal("Admin", Assert.Single(detail.Protocol).Actor);
        station.BeginWork(admin, id);
        station.CompleteStep(admin, id, detail.Steps[0].Id);
        station.CompleteAlarm(admin, id, "Dokumentiert");
        Assert.Equal(4, Open().Detail(id).Protocol.Count);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(folder, recursive: true);
    }
}
