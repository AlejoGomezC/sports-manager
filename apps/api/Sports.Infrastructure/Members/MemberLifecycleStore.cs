using Microsoft.EntityFrameworkCore;
using Sports.Core.Members;
using Sports.Infrastructure.Persistence;

namespace Sports.Infrastructure.Members;

internal sealed class AthleteLifecycleEntry
{
    public long Id { get; init; }
    public Guid AthleteId { get; init; }
    public DateOnly EffectiveFrom { get; init; }
    public required string Status { get; init; }
    public DateOnly? ReturnDate { get; init; }
    public string? Reason { get; init; }

    internal AthleteLifecycleChange ToRecord() => new(EffectiveFrom, Status, ReturnDate, Reason);
}

internal static class MemberLifecycleStore
{
    internal const string ValidChange =
        """
        ("Status" = 'suspended' AND "Reason" IS NOT NULL AND length(btrim("Reason")) > 0
          AND ("ReturnDate" IS NULL OR "ReturnDate" > "EffectiveFrom"))
        OR ("Status" IN ('active', 'inactive') AND "Reason" IS NULL AND "ReturnDate" IS NULL)
        """;

    internal static void Configure(ModelBuilder builder) =>
        builder.Entity<AthleteLifecycleEntry>(entity =>
        {
            entity.ToTable("AthleteLifecycleChanges", table =>
                table.HasCheckConstraint("CK_AthleteLifecycleChanges_State", ValidChange));
            entity.HasOne<Athlete>().WithMany().HasForeignKey(change => change.AthleteId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(change => new { change.AthleteId, change.EffectiveFrom, change.Id });
            entity.Property(change => change.Status).HasMaxLength(9);
            entity.Property(change => change.Reason).HasMaxLength(500);
        });

    internal static IOrderedQueryable<AthleteLifecycleEntry> History(SportsDbContext db, Guid id) =>
        db.Set<AthleteLifecycleEntry>().AsNoTracking().Where(change => change.AthleteId == id)
            .OrderBy(change => change.EffectiveFrom).ThenBy(change => change.Id);

    // Leaving the club cancels any suspension previously scheduled to begin afterward.
    // Keep the original suspension in the audit history without allowing its return to reactivate the athlete.
    internal static IQueryable<AthleteLifecycleEntry> Applicable(SportsDbContext db) =>
        db.Set<AthleteLifecycleEntry>().Where(change => change.Status != "suspended" ||
            !db.Set<AthleteLifecycleEntry>().Any(departure => departure.AthleteId == change.AthleteId &&
                departure.Status == "inactive" && departure.Id > change.Id &&
                departure.EffectiveFrom <= change.EffectiveFrom));

    internal static IQueryable<AthleteLifecycleEntry> Latest(SportsDbContext db, DateOnly today)
    {
        var applicable = Applicable(db);
        return applicable.Where(change => change.EffectiveFrom <= today &&
            !applicable.Any(later =>
                later.AthleteId == change.AthleteId && later.EffectiveFrom <= today &&
                (later.EffectiveFrom > change.EffectiveFrom ||
                 (later.EffectiveFrom == change.EffectiveFrom && later.Id > change.Id))));
    }
}
