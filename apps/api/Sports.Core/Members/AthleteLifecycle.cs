namespace Sports.Core.Members;

/// <summary>A recorded administrative status, optionally ending on a return date.</summary>
public sealed record AthleteLifecycleChange(DateOnly EffectiveFrom, string Status, DateOnly? ReturnDate, string? Reason,
    bool Superseded = false)
{
    /// <summary>Returns the state on a date covered by this entry.</summary>
    public string StatusOn(DateOnly date) => ReturnDate is { } end && end <= date ? "active" : Status;
}

/// <summary>The current administrative state and recorded changes.</summary>
public sealed record AthleteLifecycle(DateOnly Today, string Status, IReadOnlyList<AthleteLifecycleChange> Changes);

/// <summary>Minimal Members contract for resolving billing candidates.</summary>
public sealed record BillingAthlete(Guid Id, string Name, DateOnly EnrollmentDate,
    IReadOnlyList<RecurringTrainingSlot> Slots, IReadOnlyList<AthleteLifecycleChange> Changes)
{
    /// <summary>Returns null where historical eligibility is unknown.</summary>
    public string? StatusOn(DateOnly date) =>
        date < EnrollmentDate ? null : Changes.LastOrDefault(change => change.EffectiveFrom <= date)?.StatusOn(date);
}
