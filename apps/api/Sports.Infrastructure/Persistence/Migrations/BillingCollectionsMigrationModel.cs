using Microsoft.EntityFrameworkCore;

namespace Sports.Infrastructure.Persistence.Migrations;

// Immutable model for the billing and collections migration.
internal static class BillingCollectionsMigrationModel
{
    private const string Athlete = "Sports.Infrastructure.Members.Athlete";
    private const string Charge = "Sports.Infrastructure.Finances.MonthlyCharge";
    private const string Payment = "Sports.Infrastructure.Finances.Payment";
    internal const string ValidLifecycleChange = """
        ("Status" = 'suspended' AND "Reason" IS NOT NULL AND length(btrim("Reason")) > 0
          AND ("ReturnDate" IS NULL OR "ReturnDate" > "EffectiveFrom"))
        OR ("Status" IN ('active', 'inactive') AND "Reason" IS NULL AND "ReturnDate" IS NULL)
        """;
    internal const string ValidChargePeriod = "extract(day from \"Period\") = 1 AND \"DueDate\" >= \"Period\"";
    internal const string ValidChargeAmount = "\"Amount\" > 0 AND \"Amount\" <= 999999999999.99 AND \"RateAmount\" > 0 AND \"RateAmount\" <= 999999999999.99 AND (\"SuggestedAmount\" IS NULL OR \"SuggestedAmount\" BETWEEN 0 AND 999999999999.99)";
    internal const string ValidChargeSessions = "(\"SessionsTotal\" IS NULL AND \"SessionsRemaining\" IS NULL) OR (\"SessionsTotal\" >= 0 AND \"SessionsRemaining\" BETWEEN 0 AND \"SessionsTotal\" AND \"SessionsRemaining\" IS NOT NULL AND \"SessionsTotal\" IS NOT NULL)";
    internal const string ValidChargeSuspension = "(\"SuspendedAt\" IS NULL AND \"SuspensionReason\" IS NULL) OR (\"SuspendedAt\" IS NOT NULL AND length(btrim(\"SuspensionReason\")) > 0 AND \"SuspensionReason\" IS NOT NULL)";

    internal static void Build(ModelBuilder modelBuilder)
    {
        FinancialFoundationsMigrationModel.Build(modelBuilder);

        modelBuilder.Entity("Sports.Infrastructure.Members.AthleteLifecycleEntry", entity =>
        {
            entity.Property<long>("Id").ValueGeneratedOnAdd().HasColumnType("bigint").UseIdentityByDefaultColumn();
            entity.Property<Guid>("AthleteId").HasColumnType("uuid");
            entity.Property<DateOnly>("EffectiveFrom").HasColumnType("date");
            entity.Property<string>("Status").IsRequired().HasMaxLength(9).HasColumnType("character varying(9)");
            entity.Property<DateOnly?>("ReturnDate").HasColumnType("date");
            entity.Property<string>("Reason").HasMaxLength(500).HasColumnType("character varying(500)");
            entity.HasKey("Id");
            entity.HasIndex("AthleteId", "EffectiveFrom", "Id");
            entity.ToTable("AthleteLifecycleChanges", table =>
                table.HasCheckConstraint("CK_AthleteLifecycleChanges_State", ValidLifecycleChange));
            entity.HasOne(Athlete).WithMany().HasForeignKey("AthleteId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity(Charge, entity =>
        {
            entity.Property<Guid>("Id").ValueGeneratedNever().HasColumnType("uuid");
            entity.Property<Guid>("AthleteId").HasColumnType("uuid");
            entity.Property<DateOnly>("Period").HasColumnType("date");
            entity.Property<DateOnly>("DueDate").HasColumnType("date");
            entity.Property<decimal>("Amount").HasPrecision(14, 2).HasColumnType("numeric(14,2)");
            entity.Property<decimal>("RateAmount").HasPrecision(14, 2).HasColumnType("numeric(14,2)");
            entity.Property<decimal?>("SuggestedAmount").HasPrecision(14, 2).HasColumnType("numeric(14,2)");
            entity.Property<DateOnly?>("RateEffectiveFrom").HasColumnType("date");
            entity.Property<Guid?>("PlanId").HasColumnType("uuid");
            entity.Property<int?>("SessionsTotal").HasColumnType("integer");
            entity.Property<int?>("SessionsRemaining").HasColumnType("integer");
            entity.Property<string>("AdjustmentReason").HasMaxLength(500).HasColumnType("character varying(500)");
            entity.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            entity.Property<string>("SuspensionReason").HasMaxLength(500).HasColumnType("character varying(500)");
            entity.Property<DateTimeOffset?>("SuspendedAt").HasColumnType("timestamp with time zone");
            entity.HasKey("Id");
            entity.HasAlternateKey("Id", "AthleteId");
            entity.HasIndex("AthleteId", "Period").IsUnique();
            entity.HasIndex("Period");
            entity.HasIndex("PlanId");
            entity.ToTable("MonthlyCharges", table =>
            {
                table.HasCheckConstraint("CK_MonthlyCharges_Period", ValidChargePeriod);
                table.HasCheckConstraint("CK_MonthlyCharges_Amount", ValidChargeAmount);
                table.HasCheckConstraint("CK_MonthlyCharges_Sessions", ValidChargeSessions);
                table.HasCheckConstraint("CK_MonthlyCharges_Suspension", ValidChargeSuspension);
            });
            entity.HasOne(Athlete).WithMany().HasForeignKey("AthleteId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("Sports.Infrastructure.Finances.MembershipPlan").WithMany().HasForeignKey("PlanId")
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity(Payment, entity =>
        {
            entity.Property<Guid>("Id").ValueGeneratedNever().HasColumnType("uuid");
            entity.Property<Guid>("AthleteId").HasColumnType("uuid");
            entity.Property<DateOnly>("TransactionDate").HasColumnType("date");
            entity.Property<decimal>("Amount").HasPrecision(14, 2).HasColumnType("numeric(14,2)");
            entity.Property<string>("Method").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            entity.Property<DateTimeOffset>("RecordedAt").HasColumnType("timestamp with time zone");
            entity.HasKey("Id");
            entity.HasAlternateKey("Id", "AthleteId");
            entity.HasIndex("AthleteId", "TransactionDate");
            entity.ToTable("Payments", table =>
            {
                table.HasCheckConstraint("CK_Payments_Amount", "\"Amount\" > 0 AND \"Amount\" <= 999999999999.99");
                table.HasCheckConstraint("CK_Payments_Method", "\"Method\" IN ('cash', 'transfer', 'card', 'other')");
            });
            entity.HasOne(Athlete).WithMany().HasForeignKey("AthleteId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        const string allocation = "Sports.Infrastructure.Finances.PaymentAllocation";
        modelBuilder.Entity(allocation, entity =>
        {
            entity.Property<Guid>("ChargeId").HasColumnType("uuid");
            entity.Property<Guid>("PaymentId").HasColumnType("uuid");
            entity.Property<Guid>("AthleteId").HasColumnType("uuid");
            entity.HasKey("ChargeId");
            entity.HasIndex("ChargeId", "AthleteId").IsUnique();
            entity.HasIndex("PaymentId", "AthleteId");
            entity.ToTable("PaymentAllocations");
            entity.HasOne(Charge, "Charge").WithOne("Allocation").HasForeignKey(allocation, "ChargeId", "AthleteId")
                .HasPrincipalKey(Charge, "Id", "AthleteId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne(Payment).WithMany("Allocations").HasForeignKey("PaymentId", "AthleteId")
                .HasPrincipalKey("Id", "AthleteId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity("Sports.Infrastructure.Finances.BillingProgress", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedNever().HasColumnType("integer");
            entity.Property<DateOnly>("LastPeriod").HasColumnType("date");
            entity.HasKey("Id");
            entity.ToTable("BillingProgress", table =>
                table.HasCheckConstraint("CK_BillingProgress_Singleton", "\"Id\" = 1 AND extract(day from \"LastPeriod\") = 1"));
        });
    }
}
