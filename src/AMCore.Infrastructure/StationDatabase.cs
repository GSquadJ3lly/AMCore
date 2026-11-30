using AMCore.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace AMCore.Infrastructure;

internal sealed class AssetRow
{
    public long Id { get; set; }
    public long? ParentId { get; set; }
    public NodeKind Kind { get; set; }
    public string Name { get; set; } = "";
    public long? ArchiveRootId { get; set; }
}

internal sealed class UserRow
{
    public long Id { get; set; }
    public string Account { get; set; } = "";
    public StationRole Role { get; set; }
    public string? Password { get; set; }
    public long Created { get; set; }
}

internal sealed class PlanRow
{
    public long? ScopeAssetId { get; set; }
    public long Id { get; set; }
    public SignalKind Kind { get; set; }
    public int Version { get; set; }
    public string Body { get; set; } = "";
    public long Updated { get; set; }
}

internal sealed class WorkStepRow
{
    public long Id { get; set; }
    public long AlarmId { get; set; }
    public int Position { get; set; }
    public string Text { get; set; } = "";
    public int DueMinutes { get; set; }
    public StepState State { get; set; }
    public long Due { get; set; }
    public long? Done { get; set; }
    public string? Actor { get; set; }
}

internal sealed class SettingRow
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
    public long Updated { get; set; }
}

internal sealed class AlarmRow
{
    public long Id { get; set; }
    public IntakeChannel Channel { get; set; }
    public string Report { get; set; } = "";
    public Guid DeliveryId { get; set; }
    public long AssetId { get; set; }
    public string SourcePath { get; set; } = "";
    public SignalKind Kind { get; set; }
    public Priority Priority { get; set; }
    public long Occurred { get; set; }
    public AlarmState State { get; set; }
    public string Notes { get; set; } = "";
    public int PlanVersion { get; set; }
    public long? Acknowledged { get; set; }
    public string? Operator { get; set; }
}

internal sealed class JournalRow
{
    public long Id { get; set; }
    public long? AlarmId { get; set; }
    public long? AssetId { get; set; }
    public string Action { get; set; } = "";
    public string Actor { get; set; } = "";
    public long Time { get; set; }
    public string? Details { get; set; }
}

internal sealed class AreaRow
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
}

internal sealed class AreaAssignmentRow
{
    public long AssetId { get; set; }
    public long AreaId { get; set; }
}

internal sealed class StationDatabase(DbContextOptions<StationDatabase> options) : DbContext(options)
{
    public DbSet<AssetRow> Assets => Set<AssetRow>();
    public DbSet<AlarmRow> Alarms => Set<AlarmRow>();
    public DbSet<JournalRow> Journal => Set<JournalRow>();
    public DbSet<AreaRow> Areas => Set<AreaRow>();
    public DbSet<AreaAssignmentRow> AreaAssignments => Set<AreaAssignmentRow>();

    public DbSet<UserRow> Users => Set<UserRow>();
    public DbSet<PlanRow> Plans => Set<PlanRow>();
    public DbSet<WorkStepRow> WorkSteps => Set<WorkStepRow>();
    public DbSet<SettingRow> Settings => Set<SettingRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AreaAssignmentRow>().ToTable("AreaAssignments").HasKey(x => new { x.AssetId, x.AreaId });
        modelBuilder.Entity<AssetRow>().ToTable("Assets").HasKey(x => x.Id);
        modelBuilder.Entity<AlarmRow>().ToTable("Alarms").HasKey(x => x.Id);
        modelBuilder.Entity<JournalRow>().ToTable("Journal").HasKey(x => x.Id);
        modelBuilder.Entity<JournalRow>().Property(x => x.AlarmId).IsRequired(false);
        modelBuilder.Entity<UserRow>().ToTable("Users").HasKey(x => x.Id);
        modelBuilder.Entity<PlanRow>().ToTable("Plans").HasKey(x => x.Id);
        modelBuilder.Entity<WorkStepRow>().ToTable("WorkSteps").HasKey(x => x.Id);
        modelBuilder.Entity<SettingRow>().ToTable("Settings").HasKey(x => x.Key);
    }
}

[DbContext(typeof(StationDatabase))]
[Migration("20261129000100_Station")]
internal sealed class InitialStation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE Assets (
            Id INTEGER PRIMARY KEY, ParentId INTEGER REFERENCES Assets(Id),
            Kind INTEGER NOT NULL CHECK(Kind BETWEEN 0 AND 6),
            Name TEXT NOT NULL CHECK(length(Name) BETWEEN 1 AND 100)
        );
        CREATE UNIQUE INDEX AssetName ON Assets(ifnull(ParentId, 0), Name COLLATE NOCASE);
        CREATE TABLE Alarms (
            Id INTEGER PRIMARY KEY, DeliveryId TEXT NOT NULL UNIQUE,
            AssetId INTEGER NOT NULL REFERENCES Assets(Id), SourcePath TEXT NOT NULL,
            Kind INTEGER NOT NULL, Priority INTEGER NOT NULL, Occurred INTEGER NOT NULL,
            Acknowledged INTEGER, Operator TEXT,
            CHECK ((Acknowledged IS NULL) = (Operator IS NULL))
        );
        CREATE INDEX OpenPriority ON Alarms(Priority DESC, Id DESC) WHERE Acknowledged IS NULL;
        CREATE TABLE Journal (
            Id INTEGER PRIMARY KEY, AlarmId INTEGER NOT NULL REFERENCES Alarms(Id),
            Action TEXT NOT NULL, Actor TEXT NOT NULL, Time INTEGER NOT NULL
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP TABLE Journal; DROP TABLE Alarms; DROP TABLE Assets;");
}

[DbContext(typeof(StationDatabase))]
[Migration("20261129000200_AssetLifecycle")]
internal sealed class AssetLifecycle : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE Assets ADD COLUMN ArchiveRootId INTEGER NULL REFERENCES Assets(Id);
        DROP INDEX IF EXISTS AssetName;
        CREATE UNIQUE INDEX AssetName ON Assets(ifnull(ParentId, 0), Name COLLATE NOCASE)
            WHERE ArchiveRootId IS NULL;

        CREATE TABLE JournalNext (
            Id INTEGER PRIMARY KEY, AlarmId INTEGER REFERENCES Alarms(Id),
            AssetId INTEGER REFERENCES Assets(Id), Action TEXT NOT NULL, Actor TEXT NOT NULL,
            Time INTEGER NOT NULL, Details TEXT
        );
        INSERT INTO JournalNext (Id, AlarmId, Action, Actor, Time)
            SELECT Id, AlarmId, Action, Actor, Time FROM Journal;
        DROP TABLE Journal;
        ALTER TABLE JournalNext RENAME TO Journal;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Ein Rückbau würde das unveränderliche Strukturjournal verlieren.");
}

[DbContext(typeof(StationDatabase))]
[Migration("20261129000300_Areas")]
internal sealed class AreasMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE Areas (
            Id INTEGER PRIMARY KEY,
            Name TEXT NOT NULL CHECK(length(Name) BETWEEN 1 AND 100)
        );
        CREATE UNIQUE INDEX AreaName ON Areas(Name COLLATE NOCASE);
        CREATE TABLE AreaAssignments (
            AssetId INTEGER NOT NULL REFERENCES Assets(Id) ON DELETE CASCADE,
            AreaId INTEGER NOT NULL REFERENCES Areas(Id) ON DELETE CASCADE,
            PRIMARY KEY (AssetId, AreaId)
        );
        CREATE INDEX AreaAssignmentsByArea ON AreaAssignments(AreaId, AssetId);
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Ein Rückbau würde Bereichszuordnungen und deren Journal verlieren.");
}
