using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Sports.Infrastructure.Persistence.Migrations;

[DbContext(typeof(SportsDbContext))]
[Migration("20261228000500_FinancialFoundations")]
internal sealed class FinancialFoundations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "MembershipPlans",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                SuggestedSchedule = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                IsArchived = table.Column<bool>(type: "boolean", nullable: false),
                Revision = table.Column<Guid>(type: "uuid", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MembershipPlans", plan => plan.Id);
                table.CheckConstraint("CK_MembershipPlans_Name", """length(btrim("Name")) > 0""");
            });

        migrationBuilder.CreateTable(
            name: "MembershipPlanRates",
            columns: table => new
            {
                PlanId = table.Column<Guid>(type: "uuid", nullable: false),
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MembershipPlanRates", rate => new { rate.PlanId, rate.EffectiveFrom });
                table.CheckConstraint("CK_MembershipPlanRates_Amount",
                    "\"Amount\" > 0 AND \"Amount\" <= 999999999999.99");
                table.ForeignKey("FK_MembershipPlanRates_MembershipPlans_PlanId", rate => rate.PlanId,
                    "MembershipPlans", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AthleteMemberships",
            columns: table => new
            {
                AthleteId = table.Column<Guid>(type: "uuid", nullable: false),
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                PlanId = table.Column<Guid>(type: "uuid", nullable: true),
                CustomAmount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AthleteMemberships", membership => new { membership.AthleteId, membership.EffectiveFrom });
                table.CheckConstraint("CK_AthleteMemberships_Source", "\"PlanId\" IS NULL OR \"CustomAmount\" IS NULL");
                table.CheckConstraint("CK_AthleteMemberships_Amount",
                    "\"CustomAmount\" IS NULL OR (\"CustomAmount\" > 0 AND \"CustomAmount\" <= 999999999999.99)");
                table.ForeignKey("FK_AthleteMemberships_Athletes_AthleteId", membership => membership.AthleteId,
                    "Athletes", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_AthleteMemberships_MembershipPlans_PlanId", membership => membership.PlanId,
                    "MembershipPlans", "Id", onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_AthleteMemberships_PlanId", "AthleteMemberships", "PlanId");
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Restore the pre-upgrade database backup to roll back financial foundations.");

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => FinancialFoundationsMigrationModel.Build(modelBuilder);
}
