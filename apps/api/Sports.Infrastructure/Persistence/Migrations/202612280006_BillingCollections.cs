using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace Sports.Infrastructure.Persistence.Migrations;

[DbContext(typeof(SportsDbContext))]
[Migration("20261228000600_BillingCollections")]
internal sealed class BillingCollections : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AthleteLifecycleChanges",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                AthleteId = table.Column<Guid>(type: "uuid", nullable: false),
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                Status = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: false),
                ReturnDate = table.Column<DateOnly>(type: "date", nullable: true),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AthleteLifecycleChanges", change => change.Id);
                table.CheckConstraint("CK_AthleteLifecycleChanges_State", BillingCollectionsMigrationModel.ValidLifecycleChange);
                table.ForeignKey("FK_AthleteLifecycleChanges_Athletes_AthleteId", change => change.AthleteId,
                    "Athletes", "Id", onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_AthleteLifecycleChanges_AthleteId_EffectiveFrom_Id",
            "AthleteLifecycleChanges", ["AthleteId", "EffectiveFrom", "Id"]);

        migrationBuilder.Sql("""
            INSERT INTO "AthleteLifecycleChanges" ("AthleteId", "EffectiveFrom", "Status")
            SELECT "Id", GREATEST("EnrollmentDate", date_trunc('month', now() AT TIME ZONE 'America/Bogota')::date), "Status"
            FROM "Athletes";
            """);

        CreateCharges(migrationBuilder);
        CreatePayments(migrationBuilder);
        migrationBuilder.CreateTable(
            name: "BillingProgress",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                LastPeriod = table.Column<DateOnly>(type: "date", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BillingProgress", progress => progress.Id);
                table.CheckConstraint("CK_BillingProgress_Singleton", "\"Id\" = 1 AND extract(day from \"LastPeriod\") = 1");
            });
        migrationBuilder.Sql("""
            INSERT INTO "BillingProgress" ("Id", "LastPeriod")
            VALUES (1, (date_trunc('month', now() AT TIME ZONE 'America/Bogota') - interval '1 month')::date);
            """);
    }

    private static void CreateCharges(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "MonthlyCharges",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AthleteId = table.Column<Guid>(type: "uuid", nullable: false),
                Period = table.Column<DateOnly>(type: "date", nullable: false),
                DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                RateAmount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                SuggestedAmount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                RateEffectiveFrom = table.Column<DateOnly>(type: "date", nullable: true),
                PlanId = table.Column<Guid>(type: "uuid", nullable: true),
                SessionsTotal = table.Column<int>(type: "integer", nullable: true),
                SessionsRemaining = table.Column<int>(type: "integer", nullable: true),
                AdjustmentReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SuspensionReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                SuspendedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MonthlyCharges", charge => charge.Id);
                table.UniqueConstraint("AK_MonthlyCharges_Id_AthleteId", charge => new { charge.Id, charge.AthleteId });
                table.CheckConstraint("CK_MonthlyCharges_Period", BillingCollectionsMigrationModel.ValidChargePeriod);
                table.CheckConstraint("CK_MonthlyCharges_Amount", BillingCollectionsMigrationModel.ValidChargeAmount);
                table.CheckConstraint("CK_MonthlyCharges_Sessions", BillingCollectionsMigrationModel.ValidChargeSessions);
                table.CheckConstraint("CK_MonthlyCharges_Suspension", BillingCollectionsMigrationModel.ValidChargeSuspension);
                table.ForeignKey("FK_MonthlyCharges_Athletes_AthleteId", charge => charge.AthleteId,
                    "Athletes", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_MonthlyCharges_MembershipPlans_PlanId", charge => charge.PlanId,
                    "MembershipPlans", "Id", onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_MonthlyCharges_AthleteId_Period", "MonthlyCharges", ["AthleteId", "Period"], unique: true);
        migrationBuilder.CreateIndex("IX_MonthlyCharges_Period", "MonthlyCharges", "Period");
        migrationBuilder.CreateIndex("IX_MonthlyCharges_PlanId", "MonthlyCharges", "PlanId");
    }

    private static void CreatePayments(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Payments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AthleteId = table.Column<Guid>(type: "uuid", nullable: false),
                TransactionDate = table.Column<DateOnly>(type: "date", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                Method = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Payments", payment => payment.Id);
                table.UniqueConstraint("AK_Payments_Id_AthleteId", payment => new { payment.Id, payment.AthleteId });
                table.CheckConstraint("CK_Payments_Amount", "\"Amount\" > 0 AND \"Amount\" <= 999999999999.99");
                table.CheckConstraint("CK_Payments_Method", "\"Method\" IN ('cash', 'transfer', 'card', 'other')");
                table.ForeignKey("FK_Payments_Athletes_AthleteId", payment => payment.AthleteId,
                    "Athletes", "Id", onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_Payments_AthleteId_TransactionDate", "Payments", ["AthleteId", "TransactionDate"]);

        migrationBuilder.CreateTable(
            name: "PaymentAllocations",
            columns: table => new
            {
                ChargeId = table.Column<Guid>(type: "uuid", nullable: false),
                PaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                AthleteId = table.Column<Guid>(type: "uuid", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaymentAllocations", allocation => allocation.ChargeId);
                table.ForeignKey("FK_PaymentAllocations_MonthlyCharges_ChargeId_AthleteId",
                    allocation => new { allocation.ChargeId, allocation.AthleteId },
                    "MonthlyCharges", ["Id", "AthleteId"], onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_PaymentAllocations_Payments_PaymentId_AthleteId",
                    allocation => new { allocation.PaymentId, allocation.AthleteId },
                    "Payments", ["Id", "AthleteId"], onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_PaymentAllocations_PaymentId_AthleteId", "PaymentAllocations", ["PaymentId", "AthleteId"]);
        migrationBuilder.CreateIndex("IX_PaymentAllocations_ChargeId_AthleteId", "PaymentAllocations", ["ChargeId", "AthleteId"], unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Restore the pre-upgrade database backup to roll back billing and collections.");

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => BillingCollectionsMigrationModel.Build(modelBuilder);
}
