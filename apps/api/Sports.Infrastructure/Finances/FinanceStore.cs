using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sports.Core.Finances;
using Sports.Infrastructure.Members;
using Sports.Infrastructure.Persistence;

namespace Sports.Infrastructure.Finances;

/// <summary>Outcome of a financial configuration write.</summary>
public enum FinanceWriteStatus
{
    /// <summary>The write succeeded, or an identical request was previously applied.</summary>
    Saved,
    /// <summary>The requested athlete or plan was not found.</summary>
    NotFound,
    /// <summary>The date would retroactively change the membership timeline.</summary>
    PastEffectiveDate,
    /// <summary>A standard assignment needs a plan eligible on the requested effective date.</summary>
    IneligiblePlan,
    /// <summary>The assignment count no longer matches the preview.</summary>
    ImpactChanged,
    /// <summary>An incompatible change already exists, or the record changed concurrently.</summary>
    Conflict,
}

/// <summary>Owns persisted plan and athlete membership configuration.</summary>
public sealed class FinanceStore
{
    private readonly SportsDbContext db;
    private readonly MemberStore members;

    internal FinanceStore(SportsDbContext db, MemberStore members)
    {
        this.db = db;
        this.members = members;
    }

    private DbSet<MembershipPlan> Plans => db.Set<MembershipPlan>();
    private DbSet<MembershipPlanRate> Rates => db.Set<MembershipPlanRate>();
    private DbSet<AthleteMembership> Assignments => db.Set<AthleteMembership>();

    /// <summary>Registers the scoped configuration store.</summary>
    public static void Register(IServiceCollection services) => services.AddScoped(provider =>
        new FinanceStore(provider.GetRequiredService<SportsDbContext>(), provider.GetRequiredService<MemberStore>()));

    /// <summary>Lists plan details and date-effective athlete counts.</summary>
    public async Task<PlansRecord> ListPlansAsync(DateOnly today, CancellationToken cancellationToken) =>
        new(today, await ProjectPlans(Plans, today).ToListAsync(cancellationToken));

    /// <summary>Finds an individual plan with rate history.</summary>
    public Task<PlanRecord?> FindPlanAsync(Guid id, DateOnly today, CancellationToken cancellationToken) =>
        ProjectPlans(Plans.Where(plan => plan.Id == id), today).SingleOrDefaultAsync(cancellationToken);

    /// <summary>Counts athletes assigned to a plan on the proposed effective date.</summary>
    public Task<int?> CountRateImpactAsync(Guid id, DateOnly effectiveFrom, CancellationToken cancellationToken)
    {
        var applicable = ApplicableAssignments(effectiveFrom);
        return Plans.Where(plan => plan.Id == id)
            .Select(plan => (int?)applicable.Count(assignment => assignment.PlanId == plan.Id))
            .SingleOrDefaultAsync(cancellationToken);
    }

    /// <summary>Creates the plan and its initial rate in one transaction.</summary>
    public Task<FinanceWriteStatus> CreatePlanAsync(
        Guid id, CreatePlanInput input, DateOnly today, CancellationToken cancellationToken) =>
        WriteAsync(async () =>
        {
            var name = input.Name!.Trim();
            var schedule = NormalizeSchedule(input.SuggestedSchedule);
            var date = input.EffectiveFrom!.Value;
            var amount = input.Amount!.Value;
            var plan = await Plans.Include(item => item.Rates)
                .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
            if (plan is not null)
            {
                return plan.Name == name && plan.SuggestedSchedule == schedule &&
                    plan.Rates.Exists(rate => rate.EffectiveFrom == date && rate.Amount == amount)
                    ? FinanceWriteStatus.Saved : FinanceWriteStatus.Conflict;
            }

            if (date < today)
            {
                return FinanceWriteStatus.PastEffectiveDate;
            }

            plan = new MembershipPlan { Id = id, Name = name, SuggestedSchedule = schedule, Revision = Guid.NewGuid() };
            plan.Rates.Add(new MembershipPlanRate { PlanId = id, EffectiveFrom = date, Amount = amount });
            Plans.Add(plan);
            return FinanceWriteStatus.Saved;
        }, cancellationToken);

    /// <summary>Updates details or archives a plan without changing its assignment or rate history.</summary>
    public Task<FinanceWriteStatus> UpdatePlanAsync(
        Guid id, PlanDetailsInput input, CancellationToken cancellationToken) =>
        WriteAsync(async () =>
        {
            var plan = await Plans.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
            if (plan is null)
            {
                return FinanceWriteStatus.NotFound;
            }

            var name = input.Name!.Trim();
            var schedule = NormalizeSchedule(input.SuggestedSchedule);
            if (plan.Name == name && plan.SuggestedSchedule == schedule && plan.IsArchived == input.IsArchived)
            {
                return FinanceWriteStatus.Saved;
            }

            if (plan.Revision != input.Revision)
            {
                return FinanceWriteStatus.Conflict;
            }

            plan.Name = name;
            plan.SuggestedSchedule = schedule;
            plan.IsArchived = input.IsArchived!.Value;
            plan.Revision = Guid.NewGuid();
            return FinanceWriteStatus.Saved;
        }, cancellationToken);

    /// <summary>Records a rate without editing or deleting a previous rate.</summary>
    public Task<FinanceWriteStatus> AddPlanRateAsync(
        Guid id, DateOnly effectiveFrom, PlanRateInput input, DateOnly today, CancellationToken cancellationToken) =>
        WriteAsync(async () =>
        {
            var existing = await Rates.FindAsync([id, effectiveFrom], cancellationToken);
            if (existing is not null)
            {
                return existing.Amount == input.Amount ? FinanceWriteStatus.Saved : FinanceWriteStatus.Conflict;
            }

            if (effectiveFrom < today)
            {
                return FinanceWriteStatus.PastEffectiveDate;
            }

            var count = await CountRateImpactAsync(id, effectiveFrom, cancellationToken);
            if (count is null)
            {
                return FinanceWriteStatus.NotFound;
            }

            if (count != input.ExpectedAssignedAthleteCount)
            {
                return FinanceWriteStatus.ImpactChanged;
            }

            Rates.Add(new MembershipPlanRate { PlanId = id, EffectiveFrom = effectiveFrom, Amount = input.Amount!.Value });
            return FinanceWriteStatus.Saved;
        }, cancellationToken);

    /// <summary>Returns the active configuration and chronological assignment history.</summary>
    public async Task<MembershipTimeline?> FindMembershipAsync(
        Guid athleteId, DateOnly today, CancellationToken cancellationToken)
    {
        if (!await members.AthleteExistsAsync(athleteId, cancellationToken))
        {
            return null;
        }

        // Load the dated inputs together so both the current value and history use the same statement snapshot.
        var assignments = await Assignments.AsNoTrackingWithIdentityResolution()
            .Where(assignment => assignment.AthleteId == athleteId).OrderBy(assignment => assignment.EffectiveFrom)
            .Include(assignment => assignment.Plan).ThenInclude(plan => plan!.Rates)
            .ToListAsync(cancellationToken);
        var current = assignments.FindLast(assignment => assignment.EffectiveFrom <= today);
        var changes = assignments.Select(assignment => Resolve(assignment, assignment.EffectiveFrom)).ToList();
        return new MembershipTimeline(today, current is null ? null : Resolve(current, today), changes);
    }

    /// <summary>Adds a historical timeline entry effective today or later.</summary>
    public Task<FinanceWriteStatus> AddMembershipAsync(
        Guid athleteId, DateOnly effectiveFrom, MembershipInput input, DateOnly today, CancellationToken cancellationToken) =>
        WriteAsync(async () =>
        {
            if (!await members.AthleteExistsAsync(athleteId, cancellationToken))
            {
                return FinanceWriteStatus.NotFound;
            }

            var existing = await Assignments.FindAsync([athleteId, effectiveFrom], cancellationToken);
            if (existing is not null)
            {
                return existing.PlanId == input.PlanId && existing.CustomAmount == input.Amount
                    ? FinanceWriteStatus.Saved : FinanceWriteStatus.Conflict;
            }

            if (effectiveFrom < today)
            {
                return FinanceWriteStatus.PastEffectiveDate;
            }

            if (input.PlanId is { } planId && !await Plans.AnyAsync(
                plan => plan.Id == planId && !plan.IsArchived &&
                    plan.Rates.Any(rate => rate.EffectiveFrom <= effectiveFrom), cancellationToken))
            {
                return FinanceWriteStatus.IneligiblePlan;
            }

            Assignments.Add(new AthleteMembership
            {
                AthleteId = athleteId, EffectiveFrom = effectiveFrom, PlanId = input.PlanId, CustomAmount = input.Amount,
            });
            return FinanceWriteStatus.Saved;
        }, cancellationToken);

    private IQueryable<AthleteMembership> ApplicableAssignments(DateOnly date) =>
        Assignments.Where(assignment => assignment.EffectiveFrom <= date && !Assignments.Any(later =>
            later.AthleteId == assignment.AthleteId && later.EffectiveFrom <= date
            && later.EffectiveFrom > assignment.EffectiveFrom));

    private IQueryable<PlanRecord> ProjectPlans(IQueryable<MembershipPlan> plans, DateOnly date)
    {
        var applicable = ApplicableAssignments(date);
        return plans.AsNoTracking().OrderBy(plan => plan.IsArchived).ThenBy(plan => plan.Name).ThenBy(plan => plan.Id)
            .Select(plan => new PlanRecord(plan.Id, plan.Name, plan.SuggestedSchedule, plan.IsArchived, plan.Revision,
                applicable.Count(assignment => assignment.PlanId == plan.Id),
                plan.Rates.OrderByDescending(rate => rate.EffectiveFrom)
                    .Select(rate => new PlanRate(rate.EffectiveFrom, rate.Amount)).ToList()));
    }

    private static MembershipRecord Resolve(AthleteMembership assignment, DateOnly date)
    {
        if (assignment.Plan is { } plan)
        {
            var rate = plan.Rates.Where(rate => rate.EffectiveFrom <= date).MaxBy(rate => rate.EffectiveFrom);
            return new(assignment.EffectiveFrom, FinanceRules.StandardPlan, plan.Id, plan.Name, rate?.Amount, rate?.EffectiveFrom);
        }

        return assignment.CustomAmount is { } custom
            ? new(assignment.EffectiveFrom, FinanceRules.CustomRate, null, null, custom, assignment.EffectiveFrom)
            : new(assignment.EffectiveFrom, FinanceRules.Unconfigured, null, null, null, null);
    }

    private async Task<FinanceWriteStatus> WriteAsync(
        Func<Task<FinanceWriteStatus>> apply, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var status = await apply();
            if (status == FinanceWriteStatus.Saved)
            {
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }

            return status;
        }
        catch (DbUpdateConcurrencyException)
        {
            return FinanceWriteStatus.Conflict;
        }
        catch (DbUpdateException exception) when (IsConflict(exception))
        {
            return FinanceWriteStatus.Conflict;
        }
        catch (InvalidOperationException exception) when (IsConflict(exception))
        {
            return FinanceWriteStatus.Conflict;
        }
        catch (PostgresException exception) when (IsConflict(exception))
        {
            return FinanceWriteStatus.Conflict;
        }
    }

    private static string? NormalizeSchedule(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool IsConflict(Exception exception) => exception.GetBaseException() is PostgresException
    {
        SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected,
    };
}
