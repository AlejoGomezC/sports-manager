using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Sports.Infrastructure.Persistence.Migrations;

[DbContext(typeof(SportsDbContext))]
[Migration("20261228000100_AdministratorAuthentication")]
internal sealed class AdministratorAuthentication : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Administrators",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                PasswordHash = table.Column<string>(type: "text", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Administrators", admin => admin.Id);
                table.CheckConstraint("CK_Administrators_Singleton", "\"Id\" = 1");
            });

        migrationBuilder.CreateTable(
            name: "AdministratorSessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AdministratorId = table.Column<int>(type: "integer", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AdministratorSessions", session => session.Id);
                table.ForeignKey("FK_AdministratorSessions_Administrators_AdministratorId",
                    session => session.AdministratorId, "Administrators", "Id", onDelete: ReferentialAction.Cascade);
            });
        migrationBuilder.CreateIndex("IX_AdministratorSessions_AdministratorId", "AdministratorSessions", "AdministratorId");
        migrationBuilder.CreateIndex("IX_AdministratorSessions_ExpiresAt", "AdministratorSessions", "ExpiresAt");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("AdministratorSessions");
        migrationBuilder.DropTable("Administrators");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => AdministratorAuthenticationModel.Build(modelBuilder);
}
