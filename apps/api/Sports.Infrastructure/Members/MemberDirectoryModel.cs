using Microsoft.EntityFrameworkCore;

namespace Sports.Infrastructure.Members;

internal sealed class AthleteTrainingSlot
{
    public Guid AthleteId { get; init; }
    public int Day { get; init; }
    public int Start { get; init; }
    public int End { get; init; }
}

internal static class TrainingModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AthleteTrainingSlot>(entity =>
        {
            entity.ToTable("AthleteTrainingSlots", table =>
            {
                table.HasCheckConstraint("CK_AthleteTrainingSlots_Day", "\"Day\" BETWEEN 1 AND 7");
                table.HasCheckConstraint("CK_AthleteTrainingSlots_Time", "\"Start\" >= 0 AND \"End\" <= 1440 AND \"Start\" < \"End\"");
            });
            entity.HasKey(slot => new { slot.AthleteId, slot.Day, slot.Start });
            entity.HasOne<Athlete>().WithMany().HasForeignKey(slot => slot.AthleteId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.HasDbFunction(() => MemberSearchFunctions.Unaccent(default!)).HasName("unaccent").IsBuiltIn();
        modelBuilder.HasDbFunction(() => MemberSearchFunctions.ReplacePattern(default!, default!, default!, default!))
            .HasName("regexp_replace").IsBuiltIn();
    }
}

internal static class MemberSearchFunctions
{
    internal static string Unaccent(string value) => throw new NotSupportedException("Only used in directory SQL.");

    internal static string ReplacePattern(string value, string pattern, string replacement, string flags) =>
        throw new NotSupportedException("Only used in directory SQL.");
}
