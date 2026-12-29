using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Sports.Infrastructure.Persistence.Migrations;

[DbContext(typeof(SportsDbContext))]
[Migration("20261228000200_MemberManagement")]
internal sealed class MemberManagement : Migration
{
    private static readonly string[] DocumentColumns = ["DocumentType", "DocumentNumber"];

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Athletes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Revision = table.Column<Guid>(type: "uuid", nullable: false),
                FirstNames = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                LastNames = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                DocumentType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                DocumentNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                DateOfBirth = table.Column<DateOnly>(type: "date", nullable: false),
                EnrollmentDate = table.Column<DateOnly>(type: "date", nullable: false),
                Status = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                Sex = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                Phone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                Address = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                DominantHand = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                EmergencyName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                EmergencyPhone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                EmergencyRelationship = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Athletes", row => row.Id);
                table.CheckConstraint("CK_Athletes_Status", "\"Status\" IN ('active', 'inactive')");
                table.CheckConstraint("CK_Athletes_Enrollment", "\"EnrollmentDate\" >= \"DateOfBirth\"");
                table.CheckConstraint("CK_Athletes_Emergency", "(\"EmergencyName\" IS NULL AND \"EmergencyPhone\" IS NULL AND \"EmergencyRelationship\" IS NULL) OR (\"EmergencyName\" IS NOT NULL AND \"EmergencyPhone\" IS NOT NULL)");
            });

        migrationBuilder.CreateTable(
            name: "Guardians",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FirstNames = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                LastNames = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                DocumentType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                DocumentNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Phone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Guardians", row => row.Id);
            });

        migrationBuilder.CreateTable(
            name: "AthleteGuardians",
            columns: table => new
            {
                AthleteId = table.Column<Guid>(type: "uuid", nullable: false),
                GuardianId = table.Column<Guid>(type: "uuid", nullable: false),
                Relationship = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                IsPrimaryContact = table.Column<bool>(type: "boolean", nullable: false),
                IsResponsibleForPayment = table.Column<bool>(type: "boolean", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AthleteGuardians", row => new { row.AthleteId, row.GuardianId });
                table.ForeignKey("FK_AthleteGuardians_Athletes_AthleteId", row => row.AthleteId,
                    "Athletes", "Id", onDelete: ReferentialAction.Cascade);
                table.ForeignKey("FK_AthleteGuardians_Guardians_GuardianId", row => row.GuardianId,
                    "Guardians", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AthletePhotos",
            columns: table => new
            {
                AthleteId = table.Column<Guid>(type: "uuid", nullable: false),
                Bytes = table.Column<byte[]>(type: "bytea", nullable: false),
                MediaType = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AthletePhotos", row => row.AthleteId);
                table.CheckConstraint("CK_AthletePhotos_Payload", "\"MediaType\" IN ('image/jpeg', 'image/png') AND octet_length(\"Bytes\") BETWEEN 1 AND 2097152");
                table.ForeignKey("FK_AthletePhotos_Athletes_AthleteId", row => row.AthleteId,
                    "Athletes", "Id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex("IX_Athletes_DocumentType_DocumentNumber", "Athletes",
            DocumentColumns, unique: true);
        migrationBuilder.CreateIndex("IX_Guardians_DocumentType_DocumentNumber", "Guardians",
            DocumentColumns, unique: true);
        migrationBuilder.CreateIndex("IX_AthleteGuardians_GuardianId", "AthleteGuardians",
            "GuardianId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("AthletePhotos");
        migrationBuilder.DropTable("AthleteGuardians");
        migrationBuilder.DropTable("Guardians");
        migrationBuilder.DropTable("Athletes");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => MemberManagementModel.Build(modelBuilder);
}
