namespace Sports.Core.Members;

/// <summary>Member directory criteria, combined with logical AND.</summary>
public sealed record MemberDirectoryQuery(
    string? Search,
    string? Status,
    string? Age,
    string? DocumentType,
    DateOnly? EnrolledFrom,
    DateOnly? EnrolledTo,
    string Sort,
    int Page,
    int PageSize,
    string? Schedule,
    int[] Days,
    int? TrainingFrom,
    int? TrainingTo);

/// <summary>Whole-roster statistics, unaffected by filters or pagination.</summary>
public sealed record MemberDirectoryCounts(int Total, int Active, int Inactive, int Under18, int Suspended);

/// <summary>Minimal information needed to locate and distinguish directory results.</summary>
public sealed record MemberDirectoryItem(
    Guid Id,
    string FirstNames,
    string LastNames,
    string Status,
    string? DocumentType,
    string DocumentNumber,
    int Age,
    DateOnly EnrollmentDate,
    int Frequency,
    int TotalMinutes,
    string Classification);

/// <summary>Server-paginated roster results and whole-roster statistics.</summary>
public sealed record MemberDirectoryPage(
    IReadOnlyList<MemberDirectoryItem> Items, int TotalMatches, int Page, int PageSize, MemberDirectoryCounts Counts);

/// <summary>A recurring club-local slot, stored as minutes after midnight.</summary>
/// <param name="Day">ISO weekday, Monday 1 through Sunday 7.</param>
/// <param name="Start">Inclusive start minute.</param>
/// <param name="End">Exclusive end minute, with 1440 representing 24:00.</param>
public sealed record RecurringTrainingSlot(int Day, int Start, int End);

/// <summary>Current weekly slots and their derived totals.</summary>
public sealed record RecurringTrainingSchedule(
    IReadOnlyList<RecurringTrainingSlot> Slots, int Frequency, int TotalMinutes, string Classification);

/// <summary>Rules for recurring club-local training slots, not attendance.</summary>
public static class RecurringTrainingRules
{
    /// <summary>The number of minutes in one club-local calendar day.</summary>
    public const int MinutesPerDay = 1440;

    /// <summary>Tests slot boundaries without applying athlete or club-level scheduling constraints.</summary>
    public static bool IsValidSlot(RecurringTrainingSlot slot) =>
        slot.Day is >= 1 and <= 7 && slot.Start >= 0 && slot.End <= MinutesPerDay && slot.End > slot.Start;

    /// <summary>Rejects duplicate or overlapping slots; adjacent slots do not overlap.</summary>
    public static bool HasOverlaps(IEnumerable<RecurringTrainingSlot> slots)
    {
        RecurringTrainingSlot? previous = null;
        foreach (var slot in slots.OrderBy(slot => slot.Day).ThenBy(slot => slot.Start))
        {
            if (previous is not null && previous.Day == slot.Day && previous.End > slot.Start)
            {
                return true;
            }

            previous = slot;
        }

        return false;
    }

    /// <summary>Classifies a schedule from the presence of weekday and weekend slots.</summary>
    public static string Classify(bool hasWeekday, bool hasWeekend) => (hasWeekday, hasWeekend) switch
    {
        (true, true) => "both",
        (true, false) => "weekday",
        (false, true) => "weekend",
        _ => "none",
    };
}
