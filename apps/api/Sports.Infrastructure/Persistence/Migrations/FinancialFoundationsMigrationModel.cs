using Microsoft.EntityFrameworkCore;

namespace Sports.Infrastructure.Persistence.Migrations;

// Immutable model for the financial foundations migration.
internal static class FinancialFoundationsMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        TrainingMigrationModel.Build(modelBuilder);

        const string planType = "Sports.Infrastructure.Finances.MembershipPlan";
        const string athleteType = "Sports.Infrastructure.Members.Athlete";

        modelBuilder.Entity(planType, entity =>
        {
            entity.Property<Guid>("Id").ValueGeneratedNever().HasColumnType("uuid");
            entity.Property<string>("Name").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)");
            entity.Property<string>("SuggestedSchedule").HasMaxLength(250).HasColumnType("character varying(250)");
            entity.Property<bool>("IsArchived").HasColumnType("boolean");
            entity.Property<Guid>("Revision").IsConcurrencyToken().HasColumnType("uuid");
            entity.HasKey("Id");
            entity.ToTable("MembershipPlans", table => table.HasCheckConstraint(
                "CK_MembershipPlans_Name", """length(btrim("Name")) > 0"""));
        });

        modelBuilder.Entity("Sports.Infrastructure.Finances.MembershipPlanRate", entity =>
        {
            entity.Property<Guid>("PlanId").HasColumnType("uuid");
            entity.Property<DateOnly>("EffectiveFrom").HasColumnType("date");
            entity.Property<decimal>("Amount").HasPrecision(14, 2).HasColumnType("numeric(14,2)");
            entity.HasKey("PlanId", "EffectiveFrom");
            entity.ToTable("MembershipPlanRates", table => table.HasCheckConstraint(
                "CK_MembershipPlanRates_Amount", "\"Amount\" > 0 AND \"Amount\" <= 999999999999.99"));
            entity.HasOne(planType).WithMany("Rates").HasForeignKey("PlanId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity("Sports.Infrastructure.Finances.AthleteMembership", entity =>
        {
            entity.Property<Guid>("AthleteId").HasColumnType("uuid");
            entity.Property<DateOnly>("EffectiveFrom").HasColumnType("date");
            entity.Property<Guid?>("PlanId").HasColumnType("uuid");
            entity.Property<decimal?>("CustomAmount").HasPrecision(14, 2).HasColumnType("numeric(14,2)");
            entity.HasKey("AthleteId", "EffectiveFrom");
            entity.HasIndex("PlanId");
            entity.ToTable("AthleteMemberships", table =>
            {
                table.HasCheckConstraint("CK_AthleteMemberships_Source", "\"PlanId\" IS NULL OR \"CustomAmount\" IS NULL");
                table.HasCheckConstraint("CK_AthleteMemberships_Amount",
                    "\"CustomAmount\" IS NULL OR (\"CustomAmount\" > 0 AND \"CustomAmount\" <= 999999999999.99)");
            });
            entity.HasOne(athleteType).WithMany().HasForeignKey("AthleteId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne(planType, "Plan").WithMany().HasForeignKey("PlanId").OnDelete(DeleteBehavior.Restrict);
        });
    }
}
