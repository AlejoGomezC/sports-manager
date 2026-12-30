using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sports.Core.Finances;
using Sports.Core.Members;
using Sports.Infrastructure.Members;
using Sports.Infrastructure.Persistence;

namespace Sports.Infrastructure.Finances;

/// <summary>A billing operation cannot be completed without changing the requested terms.</summary>
public sealed class BillingConflictException(string detail, bool notFound = false) : Exception(detail)
{
    /// <summary>Whether the requested resource did not exist.</summary>
    public bool NotFound { get; } = notFound;
}

/// <summary>Owns charge snapshots, receipt allocation and billing recovery.</summary>
public sealed partial class BillingStore
{
    private readonly SportsDbContext db;
    private readonly MemberDirectoryStore members;
    private DbSet<MonthlyCharge> Charges => db.Set<MonthlyCharge>();
    private DbSet<Payment> Payments => db.Set<Payment>();

    internal BillingStore(SportsDbContext db, MemberDirectoryStore members)
    {
        this.db = db;
        this.members = members;
    }

    /// <summary>Registers billing for the request or hosted-job unit of work.</summary>
    public static void Register(IServiceCollection services) => services.AddScoped(provider =>
        new BillingStore(provider.GetRequiredService<SportsDbContext>(), provider.GetRequiredService<MemberDirectoryStore>()));

    /// <summary>Lists collection balances and athletes for a billing period, independent of receipt dates.</summary>
    public async Task<CollectionRecord> CollectionsAsync(DateOnly period, DateOnly today, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
        var athletes = await members.ListBillingAthletesAsync(token);
        var terms = await LoadTermsAsync(null, period, token);
        var charges = await Charges.AsNoTracking().Include(charge => charge.Allocation)
            .Where(charge => charge.Period == period).ToDictionaryAsync(charge => charge.AthleteId, token);
        var rows = athletes.Select(athlete =>
        {
            var date = ReferenceDate(athlete, period);
            terms.TryGetValue(athlete.Id, out var entries);
            var membership = ResolveBillingTerm(entries, athlete.EnrollmentDate, period, date);
            charges.TryGetValue(athlete.Id, out var charge);
            return new CollectionAthlete(athlete.Id, athlete.Name, membership.Kind, athlete.StatusOn(date),
                charge is null ? null : Record(charge, today), membership.PlanName);
        }).OrderBy(athlete => athlete.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        var records = rows.Select(row => row.Charge).OfType<ChargeRecord>().ToArray();
        await transaction.CommitAsync(token);
        return new(today, period, records.Where(charge => charge.State != "suspended").Sum(charge => charge.Amount),
            records.Where(charge => charge.State == "paid").Sum(charge => charge.Amount),
            Outstanding(records), records.Where(charge => charge.State == "overdue").Sum(charge => charge.Amount), rows);
    }

    /// <summary>Returns charge snapshots, receipts, and remaining collectible balance.</summary>
    public async Task<AthleteBillingRecord> HistoryAsync(Guid athleteId, DateOnly today, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
        await FindAthleteAsync(athleteId, token);
        var charges = await Charges.AsNoTracking().Include(charge => charge.Allocation)
            .Where(charge => charge.AthleteId == athleteId).OrderByDescending(charge => charge.Period).ToListAsync(token);
        var receipts = await Payments.AsNoTracking().Include(payment => payment.Allocations).ThenInclude(item => item.Charge)
            .Where(payment => payment.AthleteId == athleteId).OrderByDescending(payment => payment.TransactionDate)
            .ThenByDescending(payment => payment.RecordedAt).ToListAsync(token);
        var records = charges.Select(charge => Record(charge, today)).ToArray();
        await transaction.CommitAsync(token);
        return new(today, Outstanding(records), records, receipts.Select(Record).ToArray());
    }

    /// <summary>Previews the terms that would be used when a missing charge is recorded.</summary>
    public async Task<ChargePreview> PreviewAsync(Guid athleteId, DateOnly period, int dueDay, CancellationToken token)
    {
        var athlete = await FindAthleteAsync(athleteId, token);
        var existing = await Charges.AsNoTracking().Include(charge => charge.Allocation)
            .SingleOrDefaultAsync(charge => charge.AthleteId == athleteId && charge.Period == period, token);
        if (existing is not null)
        {
            return new(period, existing.DueDate, existing.Amount, existing.SuspensionReason, existing.SessionsTotal.HasValue);
        }

        var entries = await LoadTermsAsync(athleteId, period, token);
        return Suggest(athlete, entries.GetValueOrDefault(athleteId), period, dueDay).Preview;
    }

    /// <summary>Creates a missing monthly charge after validating any adjustment against the current terms.</summary>
    public Task<ChargeRecord> AddChargeAsync(Guid athleteId, DateOnly period, ChargeInput input,
        DateOnly today, DateTimeOffset now, int dueDay, CancellationToken token) =>
        WriteAsync(async () =>
        {
            var athlete = await FindAthleteAsync(athleteId, token);
            var existing = await Charges.Include(charge => charge.Allocation)
                .SingleOrDefaultAsync(charge => charge.AthleteId == athleteId && charge.Period == period, token);
            if (existing is not null)
            {
                if (input.Amount.HasValue && (existing.Amount != input.Amount || existing.AdjustmentReason != Normalize(input.Reason)))
                {
                    throw new BillingConflictException("A charge already exists with different terms.");
                }

                var expected = existing.SessionsTotal.HasValue ? existing.SuggestedAmount : existing.Amount;
                CheckExpectedCharge(input, expected, existing.DueDate);
                return Record(existing, today);
            }

            var terms = await LoadTermsAsync(athleteId, period, token);
            var suggestion = Suggest(athlete, terms.GetValueOrDefault(athleteId), period, dueDay);
            CheckExpectedCharge(input, suggestion.Preview.Amount, suggestion.Preview.DueDate);
            var charge = BuildCharge(athleteId, suggestion, input, now);
            Charges.Add(charge);
            return Record(charge, today);
        }, token);

    /// <summary>Suspends an unpaid charge without erasing its terms.</summary>
    public Task<ChargeRecord> SuspendChargeAsync(Guid id, string reason,
        DateOnly today, DateTimeOffset now, CancellationToken token) =>
        WriteAsync(async () =>
        {
            var charge = await Charges.Include(item => item.Allocation).SingleOrDefaultAsync(item => item.Id == id, token)
                ?? throw new BillingConflictException("The charge was not found.", notFound: true);
            if (charge.Allocation is not null)
            {
                throw new BillingConflictException("A paid charge cannot be suspended. No financial records were changed.");
            }

            if (charge.SuspensionReason is not null && charge.SuspensionReason != reason)
            {
                throw new BillingConflictException("The obligation already has a recorded suspension.");
            }

            charge.SuspensionReason = reason;
            charge.SuspendedAt ??= now;
            return Record(charge, today);
        }, token);

    private async Task<BillingAthlete> FindAthleteAsync(Guid id, CancellationToken token) =>
        (await members.ListBillingAthletesAsync(token, id)).SingleOrDefault()
        ?? throw new BillingConflictException("The athlete was not found.", notFound: true);

    private async Task<Dictionary<Guid, AthleteMembership[]>> LoadTermsAsync(Guid? athleteId, DateOnly period, CancellationToken token)
    {
        var end = period.AddMonths(1);
        var terms = await db.Set<AthleteMembership>().AsNoTrackingWithIdentityResolution()
            .Where(term => (!athleteId.HasValue || term.AthleteId == athleteId) && term.EffectiveFrom < end)
            .Include(term => term.Plan).ThenInclude(plan => plan!.Rates).ToListAsync(token);
        return terms.GroupBy(term => term.AthleteId).ToDictionary(group => group.Key, group => group.ToArray());
    }

    private static DateOnly ReferenceDate(BillingAthlete athlete, DateOnly period) =>
        athlete.EnrollmentDate > period ? athlete.EnrollmentDate : period;

    private static (string Kind, decimal? Amount, DateOnly? EffectiveFrom, Guid? PlanId, string? PlanName) ResolveTerm(
        AthleteMembership[]? entries, DateOnly date)
    {
        var term = entries?.Where(entry => entry.EffectiveFrom <= date).MaxBy(entry => entry.EffectiveFrom);
        if (term?.Plan is { } plan)
        {
            var rate = plan.Rates.Where(rate => rate.EffectiveFrom <= date).MaxBy(rate => rate.EffectiveFrom);
            return (FinanceRules.StandardPlan, rate?.Amount, rate?.EffectiveFrom, plan.Id, plan.Name);
        }

        return term?.CustomAmount is { } amount
            ? (FinanceRules.CustomRate, amount, term.EffectiveFrom, null, null)
            : (FinanceRules.Unconfigured, null, null, null, null);
    }

    private static (string Kind, decimal? Amount, DateOnly? EffectiveFrom, Guid? PlanId, string? PlanName) ResolveBillingTerm(
        AthleteMembership[]? entries, DateOnly enrollment, DateOnly period, DateOnly reference)
    {
        var term = ResolveTerm(entries, reference);
        if (term.Amount is not null || term.Kind != FinanceRules.Unconfigured ||
            BillingRules.Month(enrollment) != period || entries is null)
        {
            return term;
        }

        // Initial setup cannot backdate the agreement. Allow a first agreement in the enrollment
        // month to price that first obligation without changing either recorded effective date.
        var first = entries.Where(entry => entry.EffectiveFrom > reference &&
            BillingRules.Month(entry.EffectiveFrom) == period &&
            (entry.PlanId.HasValue || entry.CustomAmount.HasValue)).MinBy(entry => entry.EffectiveFrom);
        return first is null ? term : ResolveTerm(entries, first.EffectiveFrom);
    }

    private static Suggestion Suggest(BillingAthlete athlete, AthleteMembership[]? terms, DateOnly period, int dueDay)
    {
        var date = ReferenceDate(athlete, period);
        var dueDate = BillingRules.DueDate(period, athlete.EnrollmentDate, dueDay);
        if (BillingRules.Month(date) != period || athlete.StatusOn(date) != "active")
        {
            return new(new(period, dueDate, null, "The athlete is not eligible in this billing period.", false));
        }

        var (_, rate, effective, planId, _) = ResolveBillingTerm(terms, athlete.EnrollmentDate, period, date);
        if (rate is null)
        {
            return new(new(period, dueDate, null, "No applicable financial membership is configured.", false));
        }

        if (date == period)
        {
            return new(new(period, dueDate, rate, null, false), rate, effective, planId);
        }

        var (total, remaining) = BillingRules.Sessions(period, date, athlete.Slots);
        decimal? amount = total > 0 ? BillingRules.Prorate(rate.Value, remaining, total) : null;
        var issue = amount is null or <= 0
            ? "There are no billable remaining sessions. Enter an agreed amount and record the reason, or leave the period uncharged."
            : null;
        return new(new(period, dueDate, amount, issue, true), rate, effective, planId, total, remaining);
    }

    private static MonthlyCharge BuildCharge(Guid id, Suggestion suggestion, ChargeInput input, DateTimeOffset now)
    {
        var (preview, rate, effective, planId, total, remaining) = suggestion;
        var reason = Normalize(input.Reason);
        var amount = input.Amount ?? preview.Amount;
        if (amount is null or <= 0 || rate is null)
        {
            throw new BillingConflictException(preview.Issue ?? "An eligible amount is required.");
        }

        if (input.Amount.HasValue && (preview.Amount != input.Amount || reason is not null) &&
            (!preview.Prorated || reason is null))
        {
            throw new BillingConflictException("Only a first-month charge can be adjusted, with a recorded justification.");
        }

        return new MonthlyCharge
        {
            Id = Guid.NewGuid(), AthleteId = id, Period = preview.Period, DueDate = preview.DueDate, Amount = amount.Value,
            RateAmount = rate.Value, SuggestedAmount = preview.Prorated ? preview.Amount : null, PlanId = planId,
            RateEffectiveFrom = effective, SessionsTotal = total, SessionsRemaining = remaining, AdjustmentReason = reason,
            CreatedAt = now,
        };
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void CheckExpectedCharge(ChargeInput input, decimal? suggestedAmount, DateOnly dueDate)
    {
        if (input.ExpectedDueDate.HasValue && (input.ExpectedDueDate != dueDate || input.ExpectedAmount != suggestedAmount))
        {
            throw new BillingConflictException("The suggested charge changed. Preview the current amount and due date again.");
        }
    }

    private static decimal Outstanding(IEnumerable<ChargeRecord> charges) =>
        charges.Where(charge => charge.State is "pending" or "overdue").Sum(charge => charge.Amount);

    private static ChargeRecord Record(MonthlyCharge charge, DateOnly today) =>
        new(charge.Id, charge.Period, charge.DueDate, charge.Amount,
            BillingRules.State(charge.Allocation is not null, charge.SuspendedAt.HasValue, charge.DueDate, today),
            charge.SuspensionReason);

    private static PaymentRecord Record(Payment payment) => new(payment.Id, payment.TransactionDate,
        payment.Amount, payment.Method, payment.Allocations.Select(item => item.Charge.Period).Order().ToArray());

    private async Task<T> WriteAsync<T>(Func<Task<T>> operation, CancellationToken token)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
            var result = await operation();
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return result;
        }
        catch (Exception exception) when (IsConcurrencyConflict(exception))
        {
            throw new BillingConflictException("A concurrent billing operation changed these records. Reload and try again.");
        }
    }

    private static bool IsConcurrencyConflict(Exception exception) => exception.GetBaseException() is PostgresException
    {
        SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.DeadlockDetected,
    };

    private sealed record Suggestion(ChargePreview Preview, decimal? Rate = null, DateOnly? Effective = null,
        Guid? PlanId = null, int? Total = null, int? Remaining = null);
}
