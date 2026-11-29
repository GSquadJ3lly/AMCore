using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace AMCore.Infrastructure;

// Erweitert eine bestehende 0.1-Datenbank. Alarminhalte und Journal bleiben erhalten.
// Journal wird ohne NOT NULL auf AlarmId neu aufgebaut, damit Verwaltungsereignisse möglich sind.
[DbContext(typeof(StationDatabase))]
[Migration("20261129000200_Operations")]
internal sealed class Operations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE Alarms ADD COLUMN State INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE Alarms ADD COLUMN Notes TEXT NOT NULL DEFAULT '';
        ALTER TABLE Alarms ADD COLUMN PlanVersion INTEGER NOT NULL DEFAULT 0;
        CREATE TABLE Users (
            Id INTEGER PRIMARY KEY, Account TEXT NOT NULL UNIQUE COLLATE NOCASE,
            Role INTEGER NOT NULL, Password TEXT, Created INTEGER NOT NULL
        );
        CREATE TABLE Plans (
            Id INTEGER PRIMARY KEY, Kind INTEGER NOT NULL, Version INTEGER NOT NULL,
            Body TEXT NOT NULL, Updated INTEGER NOT NULL, UNIQUE(Kind, Version)
        );
        CREATE TABLE WorkSteps (
            Id INTEGER PRIMARY KEY, AlarmId INTEGER NOT NULL REFERENCES Alarms(Id),
            Position INTEGER NOT NULL, Text TEXT NOT NULL, DueMinutes INTEGER NOT NULL,
            State INTEGER NOT NULL DEFAULT 0, Due INTEGER NOT NULL, Done INTEGER, Actor TEXT
        );
        CREATE INDEX WorkByAlarm ON WorkSteps(AlarmId, Position);
        CREATE TABLE Settings (
            Key TEXT PRIMARY KEY, Value TEXT NOT NULL, Updated INTEGER NOT NULL
        );
        CREATE TABLE JournalNew (
            Id INTEGER PRIMARY KEY, AlarmId INTEGER REFERENCES Alarms(Id),
            Action TEXT NOT NULL, Actor TEXT NOT NULL, Time INTEGER NOT NULL
        );
        INSERT INTO JournalNew SELECT Id, AlarmId, Action, Actor, Time FROM Journal;
        DROP TABLE Journal;
        ALTER TABLE JournalNew RENAME TO Journal;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE JournalOld (
            Id INTEGER PRIMARY KEY, AlarmId INTEGER NOT NULL REFERENCES Alarms(Id),
            Action TEXT NOT NULL, Actor TEXT NOT NULL, Time INTEGER NOT NULL
        );
        INSERT INTO JournalOld SELECT Id, AlarmId, Action, Actor, Time FROM Journal WHERE AlarmId IS NOT NULL;
        DROP TABLE Journal;
        ALTER TABLE JournalOld RENAME TO Journal;
        DROP TABLE Settings; DROP TABLE WorkSteps; DROP TABLE Plans; DROP TABLE Users;
        CREATE TABLE AlarmsOld (
            Id INTEGER PRIMARY KEY, DeliveryId TEXT NOT NULL UNIQUE,
            AssetId INTEGER NOT NULL REFERENCES Assets(Id), SourcePath TEXT NOT NULL,
            Kind INTEGER NOT NULL, Priority INTEGER NOT NULL, Occurred INTEGER NOT NULL,
            Acknowledged INTEGER, Operator TEXT,
            CHECK ((Acknowledged IS NULL) = (Operator IS NULL))
        );
        INSERT INTO AlarmsOld SELECT Id, DeliveryId, AssetId, SourcePath, Kind, Priority, Occurred, Acknowledged, Operator FROM Alarms;
        ALTER TABLE Journal RENAME TO JournalTemp;
        DROP TABLE Alarms;
        ALTER TABLE AlarmsOld RENAME TO Alarms;
        CREATE INDEX OpenPriority ON Alarms(Priority DESC, Id DESC) WHERE Acknowledged IS NULL;
        ALTER TABLE JournalTemp RENAME TO Journal;
        """);
}
