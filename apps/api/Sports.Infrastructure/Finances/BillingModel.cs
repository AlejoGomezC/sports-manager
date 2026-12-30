using Microsoft.EntityFrameworkCore;
using Sports.Infrastructure.Members;

namespace Sports.Infrastructure.Finances;

internal sealed class MonthlyCharge
{
    public Guid Id { get; init; }
    public Guid AthleteId { get; init; }
    public DateOnly Period { get; init; }
    public DateOnly DueDate { get; init; }
    public decimal Amount { get; init; }
    public decimal RateAmount { get; init; }
    public decimal? SuggestedAmount { get; init; }
    public DateOnly? RateEffectiveFrom { get; init; }
    public Guid? PlanId { get; init; }
    public int? SessionsTotal { get; init; }
    public int? SessionsRemaining { get; init; }
    public string? AdjustmentReason { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public string? SuspensionReason { get; set; }
    public DateTimeOffset? SuspendedAt { get; set; }
    public PaymentAllocation? Allocation { get; init; }
}

internal sealed class Payment
{
    public Guid Id { get; init; }
    public Guid AthleteId { get; init; }
    public DateOnly TransactionDate { get; init; }
    public decimal Amount { get; init; }
    public required string Method { get; init; }
    public DateTimeOffset RecordedAt { get; init; }
    public List<PaymentAllocation> Allocations { get; } = [];
}

internal sealed class PaymentAllocation
{
    public Guid ChargeId { get; init; }
    public Guid PaymentId { get; init; }
    public Guid AthleteId { get; init; }
    public required MonthlyCharge Charge { get; init; }
}

internal sealed class BillingProgress
{
    public int Id { get; init; }
    public DateOnly LastPeriod { get; set; }
}

internal static class BillingModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MonthlyCharge>(entity =>
        {
            entity.ToTable("MonthlyCharges", table =>
            {
                table.HasCheckConstraint("CK_MonthlyCharges_Period", "extract(day from \"Period\") = 1 AND \"DueDate\" >= \"Period\"");
                table.HasCheckConstraint("CK_MonthlyCharges_Amount", "\"Amount\" > 0 AND \"Amount\" <= 999999999999.99 AND \"RateAmount\" > 0 AND \"RateAmount\" <= 999999999999.99 AND (\"SuggestedAmount\" IS NULL OR \"SuggestedAmount\" BETWEEN 0 AND 999999999999.99)");
                table.HasCheckConstraint("CK_MonthlyCharges_Sessions", "(\"SessionsTotal\" IS NULL AND \"SessionsRemaining\" IS NULL) OR (\"SessionsTotal\" >= 0 AND \"SessionsRemaining\" BETWEEN 0 AND \"SessionsTotal\" AND \"SessionsRemaining\" IS NOT NULL AND \"SessionsTotal\" IS NOT NULL)");
                table.HasCheckConstraint("CK_MonthlyCharges_Suspension", "(\"SuspendedAt\" IS NULL AND \"SuspensionReason\" IS NULL) OR (\"SuspendedAt\" IS NOT NULL AND length(btrim(\"SuspensionReason\")) > 0 AND \"SuspensionReason\" IS NOT NULL)");
            });
            entity.Property(charge => charge.Id).ValueGeneratedNever();
            entity.Property(charge => charge.Amount).HasPrecision(14, 2);
            entity.Property(charge => charge.RateAmount).HasPrecision(14, 2);
            entity.Property(charge => charge.SuggestedAmount).HasPrecision(14, 2);
            entity.Property(charge => charge.AdjustmentReason).HasMaxLength(500);
            entity.Property(charge => charge.SuspensionReason).HasMaxLength(500);
            entity.HasAlternateKey(charge => new { charge.Id, charge.AthleteId });
            entity.HasIndex(charge => new { charge.AthleteId, charge.Period }).IsUnique();
            entity.HasIndex(charge => charge.Period);
            entity.HasOne<Athlete>().WithMany().HasForeignKey(charge => charge.AthleteId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<MembershipPlan>().WithMany().HasForeignKey(charge => charge.PlanId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Payment>(entity =>
        {
            entity.ToTable("Payments", table =>
            {
                table.HasCheckConstraint("CK_Payments_Amount", "\"Amount\" > 0 AND \"Amount\" <= 999999999999.99");
                table.HasCheckConstraint("CK_Payments_Method", "\"Method\" IN ('cash', 'transfer', 'card', 'other')");
            });
            entity.Property(payment => payment.Id).ValueGeneratedNever();
            entity.Property(payment => payment.Amount).HasPrecision(14, 2);
            entity.Property(payment => payment.Method).HasMaxLength(20);
            entity.HasAlternateKey(payment => new { payment.Id, payment.AthleteId });
            entity.HasIndex(payment => new { payment.AthleteId, payment.TransactionDate });
            entity.HasOne<Athlete>().WithMany().HasForeignKey(payment => payment.AthleteId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<PaymentAllocation>(entity =>
        {
            entity.ToTable("PaymentAllocations");
            entity.HasKey(allocation => allocation.ChargeId);
            entity.HasOne(allocation => allocation.Charge).WithOne(charge => charge.Allocation)
                .HasForeignKey<PaymentAllocation>(allocation => new { allocation.ChargeId, allocation.AthleteId })
                .HasPrincipalKey<MonthlyCharge>(charge => new { charge.Id, charge.AthleteId }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Payment>().WithMany(payment => payment.Allocations)
                .HasForeignKey(allocation => new { allocation.PaymentId, allocation.AthleteId })
                .HasPrincipalKey(payment => new { payment.Id, payment.AthleteId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<BillingProgress>(entity =>
        {
            entity.ToTable("BillingProgress", table =>
                table.HasCheckConstraint("CK_BillingProgress_Singleton", "\"Id\" = 1 AND extract(day from \"LastPeriod\") = 1"));
            entity.Property(progress => progress.Id).ValueGeneratedNever();
        });
    }
}
