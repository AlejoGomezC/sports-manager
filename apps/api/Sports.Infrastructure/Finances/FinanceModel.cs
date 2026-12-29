using Microsoft.EntityFrameworkCore;
using Sports.Infrastructure.Members;

namespace Sports.Infrastructure.Finances;

internal sealed class MembershipPlan
{
    public Guid Id { get; init; }
    public required string Name { get; set; }
    public string? SuggestedSchedule { get; set; }
    public bool IsArchived { get; set; }
    public Guid Revision { get; set; }
    public List<MembershipPlanRate> Rates { get; } = [];
}

internal sealed class MembershipPlanRate
{
    public Guid PlanId { get; init; }
    public DateOnly EffectiveFrom { get; init; }
    public decimal Amount { get; init; }
}

internal sealed class AthleteMembership
{
    public Guid AthleteId { get; init; }
    public DateOnly EffectiveFrom { get; init; }
    public Guid? PlanId { get; init; }
    public decimal? CustomAmount { get; init; }
    public MembershipPlan? Plan { get; init; }
}

internal static class FinanceModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MembershipPlan>(entity =>
        {
            entity.ToTable("MembershipPlans", table => table.HasCheckConstraint(
                "CK_MembershipPlans_Name", """length(btrim("Name")) > 0"""));
            entity.Property(plan => plan.Id).ValueGeneratedNever();
            entity.Property(plan => plan.Revision).IsConcurrencyToken();
            entity.Property(plan => plan.Name).HasMaxLength(100);
            entity.Property(plan => plan.SuggestedSchedule).HasMaxLength(250);
        });

        modelBuilder.Entity<MembershipPlanRate>(entity =>
        {
            entity.ToTable("MembershipPlanRates", table => table.HasCheckConstraint(
                "CK_MembershipPlanRates_Amount", "\"Amount\" > 0 AND \"Amount\" <= 999999999999.99"));
            entity.HasKey(rate => new { rate.PlanId, rate.EffectiveFrom });
            entity.Property(rate => rate.Amount).HasPrecision(14, 2);
            entity.HasOne<MembershipPlan>().WithMany(plan => plan.Rates).HasForeignKey(rate => rate.PlanId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AthleteMembership>(entity =>
        {
            entity.ToTable("AthleteMemberships", table =>
            {
                table.HasCheckConstraint("CK_AthleteMemberships_Source",
                    "\"PlanId\" IS NULL OR \"CustomAmount\" IS NULL");
                table.HasCheckConstraint("CK_AthleteMemberships_Amount",
                    "\"CustomAmount\" IS NULL OR (\"CustomAmount\" > 0 AND \"CustomAmount\" <= 999999999999.99)");
            });
            entity.HasKey(change => new { change.AthleteId, change.EffectiveFrom });
            entity.Property(change => change.CustomAmount).HasPrecision(14, 2);
            entity.HasOne<Athlete>().WithMany().HasForeignKey(change => change.AthleteId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(change => change.Plan).WithMany().HasForeignKey(change => change.PlanId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(change => change.PlanId);
        });
    }
}
