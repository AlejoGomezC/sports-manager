namespace Sports.Core.Finances;

/// <summary>A monthly obligation, with collection state derived as of the club date.</summary>
public sealed record ChargeRecord(Guid Id, DateOnly Period, DateOnly DueDate, decimal Amount, string State,
    string? SuspensionReason);

/// <summary>A cash receipt and its independently billed periods.</summary>
public sealed record PaymentRecord(Guid Id, DateOnly TransactionDate, decimal Amount, string Method,
    IReadOnlyList<DateOnly> Periods);

/// <summary>All financial activity attached to one athlete.</summary>
public sealed record AthleteBillingRecord(DateOnly Today, decimal Outstanding, IReadOnlyList<ChargeRecord> Charges,
    IReadOnlyList<PaymentRecord> Payments);

/// <summary>Per-athlete status for a selected period.</summary>
public sealed record CollectionAthlete(Guid AthleteId, string Name, string MembershipKind,
    string? AdministrativeStatus, ChargeRecord? Charge, string? MembershipName);

/// <summary>Billing-period collections, not a report of receipts by transaction date.</summary>
public sealed record CollectionRecord(DateOnly Today, DateOnly Period, decimal Expected, decimal Collected,
    decimal Outstanding, decimal Overdue, IReadOnlyList<CollectionAthlete> Athletes);

/// <summary>Proposed terms for a charge that has not yet been confirmed.</summary>
public sealed record ChargePreview(DateOnly Period, DateOnly DueDate, decimal? Amount, string? Issue, bool Prorated);

/// <summary>Optional override and reason for a first-month obligation.</summary>
public sealed record ChargeInput(decimal? Amount, string? Reason, decimal? ExpectedAmount = null,
    DateOnly? ExpectedDueDate = null);

/// <summary>Reason required to suspend an unpaid obligation.</summary>
public sealed record ChargeSuspensionInput(string? Reason);

/// <summary>Client idempotency identifier, transaction terms, and selected billing periods.</summary>
public sealed record PaymentInput(Guid Id, DateOnly TransactionDate, decimal Amount, string? Method, DateOnly[]? Periods,
    ExpectedCharge[]? ExpectedCharges);

/// <summary>The individual charge terms approved in a payment preview.</summary>
public sealed record ExpectedCharge(DateOnly Period, decimal Amount, DateOnly DueDate);
