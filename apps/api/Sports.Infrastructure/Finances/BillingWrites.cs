using Microsoft.EntityFrameworkCore;
using Sports.Core.Finances;

namespace Sports.Infrastructure.Finances;

public sealed partial class BillingStore
{
    /// <summary>Creates missing standard charges, leaving first-month proration for individual confirmation.</summary>
    public Task<int> GenerateAsync(DateOnly period, DateTimeOffset now, int dueDay, CancellationToken token) =>
        WriteAsync(() => GenerateMissingAsync(period, now, dueDay, token), token);

    /// <summary>Processes one uncompleted month, or rechecks the current month for newly configured memberships.</summary>
    public Task<bool> ProcessNextPeriodAsync(DateOnly today, DateTimeOffset now, int dueDay, CancellationToken token) =>
        WriteAsync(async () =>
        {
            var current = BillingRules.Month(today);
            var progress = await db.Set<BillingProgress>().FindAsync([1], token);
            if (progress is null)
            {
                progress = new BillingProgress { Id = 1, LastPeriod = current.AddMonths(-1) };
                db.Add(progress);
            }

            var next = progress.LastPeriod < current ? progress.LastPeriod.AddMonths(1) : current;
            await GenerateMissingAsync(next, now, dueDay, token);
            if (next > progress.LastPeriod)
            {
                progress.LastPeriod = next;
            }

            return next < current;
        }, token);

    /// <summary>Persists a complete receipt and all of its distinct allocations atomically.</summary>
    public Task<PaymentRecord> RegisterPaymentAsync(Guid athleteId, PaymentInput input,
        DateOnly today, DateTimeOffset now, int dueDay, CancellationToken token) =>
        WriteAsync(async () =>
        {
            var periods = input.Periods!.Order().ToArray();
            var prior = await Payments.Include(payment => payment.Allocations).ThenInclude(item => item.Charge)
                .SingleOrDefaultAsync(payment => payment.Id == input.Id, token);
            if (prior is not null)
            {
                var record = Record(prior);
                return prior.AthleteId == athleteId && record.TransactionDate == input.TransactionDate &&
                    record.Amount == input.Amount && record.Method == input.Method && record.Periods.SequenceEqual(periods)
                    ? record : throw new BillingConflictException("The request identifier is already used by a different payment.");
            }

            var athlete = await FindAthleteAsync(athleteId, token);
            var charges = await Charges.Include(charge => charge.Allocation)
                .Where(charge => charge.AthleteId == athleteId && periods.Contains(charge.Period))
                .ToDictionaryAsync(charge => charge.Period, token);
            var terms = await LoadTermsAsync(athleteId, periods[^1], token);
            var expected = input.ExpectedCharges?.ToDictionary(item => item.Period);
            var payment = new Payment
            {
                Id = input.Id, AthleteId = athleteId, TransactionDate = input.TransactionDate,
                Amount = input.Amount, Method = input.Method!, RecordedAt = now,
            };
            foreach (var period in periods)
            {
                if (!charges.TryGetValue(period, out var charge))
                {
                    var currentPeriod = BillingRules.Month(today);
                    if (period < currentPeriod || (period == currentPeriod && expected is null))
                    {
                        throw new BillingConflictException("Generate missing past or current obligations before accepting payment.");
                    }

                    var suggestion = Suggest(athlete, terms.GetValueOrDefault(athleteId), period, dueDay);
                    charge = BuildCharge(athleteId, suggestion, new(null, null), now);
                    Charges.Add(charge);
                }

                if (charge.Allocation is not null || charge.SuspendedAt.HasValue)
                {
                    throw new BillingConflictException("A selected charge is already paid or suspended.");
                }

                if (expected is not null && expected[period] is { } quoted &&
                    (quoted.Amount != charge.Amount || quoted.DueDate != charge.DueDate))
                {
                    throw new BillingConflictException("A selected charge changed. Review the individual amounts and due dates before paying.");
                }

                payment.Allocations.Add(new PaymentAllocation
                {
                    ChargeId = charge.Id, Charge = charge, AthleteId = athleteId, PaymentId = payment.Id,
                });
            }

            if (payment.Allocations.Sum(allocation => allocation.Charge.Amount) != payment.Amount)
            {
                throw new BillingConflictException("Payment must equal the exact total of all selected monthly charges. Review the current amounts.");
            }

            Payments.Add(payment);
            return Record(payment);
        }, token);

    private async Task<int> GenerateMissingAsync(DateOnly period, DateTimeOffset now, int dueDay, CancellationToken token)
    {
        var athletes = await members.ListBillingAthletesAsync(token);
        var alreadyCharged = (await Charges.Where(charge => charge.Period == period)
            .Select(charge => charge.AthleteId).ToListAsync(token)).ToHashSet();
        var terms = await LoadTermsAsync(null, period, token);
        var created = 0;
        foreach (var athlete in athletes.Where(athlete => !alreadyCharged.Contains(athlete.Id)))
        {
            var suggestion = Suggest(athlete, terms.GetValueOrDefault(athlete.Id), period, dueDay);
            if (suggestion.Preview is { Prorated: false, Amount: > 0 })
            {
                Charges.Add(BuildCharge(athlete.Id, suggestion, new(null, null), now));
                created++;
            }
        }

        return created;
    }
}
