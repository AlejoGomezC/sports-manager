using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Sports.Infrastructure.Persistence.Migrations;

[DbContext(typeof(SportsDbContext))]
[Migration("20261228000400_MemberDirectoryAndSchedules")]
internal sealed class MemberDirectoryAndSchedules : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS unaccent;");
        migrationBuilder.CreateTable(
            name: "AthleteTrainingSlots",
            columns: table => new
            {
                AthleteId = table.Column<Guid>(type: "uuid", nullable: false),
                Day = table.Column<int>(type: "integer", nullable: false),
                Start = table.Column<int>(type: "integer", nullable: false),
                End = table.Column<int>(type: "integer", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AthleteTrainingSlots", slot => new { slot.AthleteId, slot.Day, slot.Start });
                table.CheckConstraint("CK_AthleteTrainingSlots_Day", "\"Day\" BETWEEN 1 AND 7");
                table.CheckConstraint("CK_AthleteTrainingSlots_Time",
                    "\"Start\" >= 0 AND \"End\" <= 1440 AND \"Start\" < \"End\"");
                table.ForeignKey("FK_AthleteTrainingSlots_Athletes_AthleteId", slot => slot.AthleteId,
                    "Athletes", "Id", onDelete: ReferentialAction.Cascade);
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("AthleteTrainingSlots");
        // Keep the extension; it may predate this migration or be shared by other features.
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => TrainingMigrationModel.Build(modelBuilder);
}
