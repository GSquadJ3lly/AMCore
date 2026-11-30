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
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Rückbau würde Bearbeitungsdaten verwerfen.");
}
