using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace AMCore.Infrastructure;

[DbContext(typeof(StationDatabase))]
[Migration("20261129000300_LegacyAlarmState")]
internal sealed class LegacyAlarmStateMigration : Migration
{
    // Quittierte Altalarme hatten noch keine eigenständige Bearbeitungsphase.
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("UPDATE Alarms SET State = 2 WHERE State = 0 AND Acknowledged IS NOT NULL;");
    protected override void Down(MigrationBuilder migrationBuilder) { }
}
