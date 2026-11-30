using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace AMCore.Infrastructure;

[DbContext(typeof(StationDatabase))]
[Migration("20261129000400_OperatorIntake")]
internal sealed class OperatorIntakeMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE Plans ADD COLUMN ScopeAssetId INTEGER REFERENCES Assets(Id);
        CREATE INDEX PlanScope ON Plans(Kind, ScopeAssetId, Version DESC);
        ALTER TABLE Alarms ADD COLUMN Channel INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE Alarms ADD COLUMN Report TEXT NOT NULL DEFAULT '';
        """);
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP INDEX PlanScope;
        ALTER TABLE Plans DROP COLUMN ScopeAssetId;
        ALTER TABLE Alarms DROP COLUMN Report;
        ALTER TABLE Alarms DROP COLUMN Channel;
        """);
}
