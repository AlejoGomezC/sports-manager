namespace Sports.Core.Finances;

/// <summary>A standard membership plan and its first monthly rate in COP.</summary>
public sealed record CreatePlanInput(
    string? Name, string? SuggestedSchedule, DateOnly? EffectiveFrom, decimal? Amount, Guid? Id);

/// <summary>Editable plan details; changing them does not alter rate history.</summary>
public sealed record PlanDetailsInput(string? Name, string? SuggestedSchedule, bool? IsArchived, Guid? Revision);

/// <summary>A dated plan rate and the assignment count confirmed by the administrator.</summary>
public sealed record PlanRateInput(decimal? Amount, int? ExpectedAssignedAthleteCount);

/// <summary>An effective-dated athlete membership configuration.</summary>
public sealed record MembershipInput(string? Kind, Guid? PlanId, decimal? Amount);

/// <summary>A standard plan rate in COP.</summary>
public sealed record PlanRate(DateOnly EffectiveFrom, decimal Amount);

/// <summary>Plan details, rate history, and the club-date assignment count.</summary>
public sealed record PlanRecord(Guid Id, string Name, string? SuggestedSchedule, bool IsArchived,
    Guid Revision, int AssignedAthleteCount, IReadOnlyList<PlanRate> Rates);

/// <summary>Standard plans as of the current local club date.</summary>
public sealed record PlansRecord(DateOnly Today, IReadOnlyList<PlanRecord> Plans);

/// <summary>The configuration in effect on a local date and its resolved rate in COP.</summary>
public sealed record MembershipRecord(DateOnly EffectiveFrom, string Kind, Guid? PlanId,
    string? PlanName, decimal? Amount, DateOnly? RateEffectiveFrom);

/// <summary>Current assignment (if any) and all effective-dated configuration changes.</summary>
public sealed record MembershipTimeline(
    DateOnly Today, MembershipRecord? Current, IReadOnlyList<MembershipRecord> Changes);
