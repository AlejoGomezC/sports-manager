using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sports.Core.Members;
using Sports.Infrastructure.Persistence;

namespace Sports.Infrastructure.Members;

/// <summary>Persistence for the administrative athlete directory and recurring schedules.</summary>
public sealed class MemberDirectoryStore
{
    private readonly SportsDbContext db;

    internal MemberDirectoryStore(SportsDbContext db) => this.db = db;

    /// <summary>Registers the store for the request unit of work.</summary>
    public static void Register(IServiceCollection services) =>
        services.AddScoped(provider => new MemberDirectoryStore(provider.GetRequiredService<SportsDbContext>()));

    /// <summary>Searches and filters in PostgreSQL, returning stable pages and whole-roster counts.</summary>
    public async Task<MemberDirectoryPage> FindMembersAsync(
        MemberDirectoryQuery request, DateOnly today, CancellationToken cancellationToken)
    {
        var cutoff = AdultBirthCutoff(today);
        var roster = db.Set<Athlete>().AsNoTracking();
        var lifecycle = MemberLifecycleStore.Latest(db, today);
        var statuses = roster.Select(athlete => new
        {
            athlete.Id,
            Status = lifecycle.Where(change => change.AthleteId == athlete.Id)
                .Select(change => change.ReturnDate <= today ? "active" : change.Status)
                .FirstOrDefault() ?? athlete.Status,
        });
        var counts = await (from athlete in roster join state in statuses on athlete.Id equals state.Id
            select new { state.Status, athlete.DateOfBirth }).GroupBy(_ => 1).Select(group => new MemberDirectoryCounts(
            group.Count(),
            group.Count(athlete => athlete.Status == "active"),
            group.Count(athlete => athlete.Status == "inactive"),
            group.Count(athlete => athlete.DateOfBirth > cutoff),
            group.Count(athlete => athlete.Status == "suspended")))
            .SingleOrDefaultAsync(cancellationToken) ?? new MemberDirectoryCounts(0, 0, 0, 0, 0);

        var candidates = ApplyScheduleFilters(ApplyCriteria(roster, request, cutoff), request);
        if (request.Status is { } status)
        {
            candidates = candidates.Where(athlete => statuses.Any(state => state.Id == athlete.Id && state.Status == status));
        }
        var total = await candidates.CountAsync(cancellationToken);
        var maxPage = total == 0 ? 1 : (total - 1) / request.PageSize + 1;
        var page = Math.Min(request.Page, maxPage);
        var athletes = await Sort(candidates, request.Sort).ThenBy(athlete => athlete.Id)
            .Skip((page - 1) * request.PageSize).Take(request.PageSize)
            .Select(athlete => new
            {
                athlete.Id,
                athlete.FirstNames,
                athlete.LastNames,
                Status = statuses.Where(state => state.Id == athlete.Id).Select(state => state.Status).First(),
                athlete.DocumentType,
                athlete.DocumentNumber,
                athlete.DateOfBirth,
                athlete.EnrollmentDate,
            })
            .ToArrayAsync(cancellationToken);

        var ids = athletes.Select(athlete => athlete.Id).ToArray();
        var training = await db.Set<AthleteTrainingSlot>().AsNoTracking()
            .Where(slot => ids.Contains(slot.AthleteId))
            .GroupBy(slot => slot.AthleteId)
            .Select(slots => new
            {
                Id = slots.Key,
                Frequency = slots.Count(),
                Minutes = slots.Sum(slot => slot.End - slot.Start),
                HasWeekday = slots.Any(slot => slot.Day <= 5),
                HasWeekend = slots.Any(slot => slot.Day >= 6),
            })
            .ToDictionaryAsync(slots => slots.Id, cancellationToken);
        var items = athletes.Select(athlete =>
        {
            var schedule = training.GetValueOrDefault(athlete.Id);
            return new MemberDirectoryItem(athlete.Id, athlete.FirstNames, athlete.LastNames, athlete.Status,
                athlete.DocumentType, athlete.DocumentNumber, MemberRules.AgeOn(athlete.DateOfBirth, today),
                athlete.EnrollmentDate, schedule?.Frequency ?? 0, schedule?.Minutes ?? 0,
                RecurringTrainingRules.Classify(schedule?.HasWeekday == true, schedule?.HasWeekend == true));
        }).ToArray();

        return new MemberDirectoryPage(items, total, page, request.PageSize, counts);
    }

    /// <summary>Changes status without replacing the athlete or related data.</summary>
    public async Task<MemberWriteStatus> SetStatusAsync(
        Guid id, DateOnly today, AthleteLifecycleChange change, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var revision = Guid.NewGuid();
        if (await db.Set<Athlete>().Where(athlete => athlete.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(athlete => athlete.Revision, revision), cancellationToken) == 0)
        {
            return MemberWriteStatus.NotFound;
        }

        var latest = await MemberLifecycleStore.Latest(db, change.EffectiveFrom)
            .SingleOrDefaultAsync(entry => entry.AthleteId == id, cancellationToken);
        if (change.Status == "suspended" && latest?.ToRecord() != change &&
            (latest?.ToRecord().StatusOn(change.EffectiveFrom) != "active" ||
             await MemberLifecycleStore.Applicable(db).AnyAsync(entry =>
                 entry.AthleteId == id && entry.EffectiveFrom > change.EffectiveFrom &&
                 (change.ReturnDate == null || entry.EffectiveFrom < change.ReturnDate), cancellationToken)))
        {
            return MemberWriteStatus.Conflict;
        }

        if (latest?.ToRecord() != change && (change.Status == "suspended" ||
            latest?.ToRecord().StatusOn(today) != change.Status))
        {
            db.Add(new AthleteLifecycleEntry { AthleteId = id, EffectiveFrom = change.EffectiveFrom,
                Status = change.Status, ReturnDate = change.ReturnDate, Reason = change.Reason });
            await db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return MemberWriteStatus.Saved;
    }

    /// <summary>Reads administrative status and effective-dated history.</summary>
    public async Task<AthleteLifecycle?> ReadLifecycleAsync(Guid id, DateOnly today, CancellationToken cancellationToken)
    {
        var status = await db.Set<Athlete>().Where(athlete => athlete.Id == id)
            .Select(athlete => athlete.Status).SingleOrDefaultAsync(cancellationToken);
        if (status is null)
        {
            return null;
        }

        var entries = await MemberLifecycleStore.History(db, id).ToListAsync(cancellationToken);
        var changes = entries.Select(entry => entry.ToRecord() with
        {
            Superseded = entry.Status == "suspended" && entries.Exists(departure =>
                departure.Status == "inactive" && departure.Id > entry.Id &&
                departure.EffectiveFrom <= entry.EffectiveFrom),
        }).ToList();
        var current = changes.FindLast(change => !change.Superseded && change.EffectiveFrom <= today);
        return new(today, current?.StatusOn(today) ?? status, changes);
    }

    /// <summary>Returns enrollment, lifecycle history and actual recurring slots for billing.</summary>
    public async Task<IReadOnlyList<BillingAthlete>> ListBillingAthletesAsync(
        CancellationToken cancellationToken, Guid? athleteId = null)
    {
        var athletes = await db.Set<Athlete>().AsNoTracking()
            .Where(athlete => athleteId == null || athlete.Id == athleteId)
            .Select(athlete => new { athlete.Id, athlete.FirstNames, athlete.LastNames, athlete.EnrollmentDate })
            .ToListAsync(cancellationToken);
        var history = (await MemberLifecycleStore.Applicable(db).AsNoTracking()
            .Where(change => athleteId == null || change.AthleteId == athleteId)
            .OrderBy(change => change.EffectiveFrom).ThenBy(change => change.Id).ToListAsync(cancellationToken))
            .ToLookup(change => change.AthleteId, change => change.ToRecord());
        var training = (await db.Set<AthleteTrainingSlot>().AsNoTracking()
            .Where(slot => athleteId == null || slot.AthleteId == athleteId).ToListAsync(cancellationToken))
            .ToLookup(slot => slot.AthleteId, slot => new RecurringTrainingSlot(slot.Day, slot.Start, slot.End));
        return athletes.Select(athlete => new BillingAthlete(athlete.Id, athlete.FirstNames + " " + athlete.LastNames,
            athlete.EnrollmentDate, training[athlete.Id].ToArray(), history[athlete.Id].ToArray())).ToArray();
    }

    /// <summary>Returns null for an unknown athlete and an empty schedule for unassigned times.</summary>
    public async Task<RecurringTrainingSchedule?> ReadScheduleAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await db.Set<Athlete>().AnyAsync(athlete => athlete.Id == id, cancellationToken))
        {
            return null;
        }

        var slots = await db.Set<AthleteTrainingSlot>().AsNoTracking().Where(slot => slot.AthleteId == id)
            .OrderBy(slot => slot.Day).ThenBy(slot => slot.Start)
            .Select(slot => new RecurringTrainingSlot(slot.Day, slot.Start, slot.End)).ToArrayAsync(cancellationToken);
        return Summarize(slots);
    }

    /// <summary>Replaces the weekly schedule atomically, serializing writes on the owning athlete row.</summary>
    public async Task<RecurringTrainingSchedule?> ReplaceScheduleAsync(
        Guid id, IReadOnlyList<RecurringTrainingSlot> slots, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var revision = Guid.NewGuid();
        var updated = await db.Set<Athlete>().Where(athlete => athlete.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(athlete => athlete.Revision, revision), cancellationToken);
        if (updated == 0)
        {
            return null;
        }

        await db.Set<AthleteTrainingSlot>().Where(slot => slot.AthleteId == id).ExecuteDeleteAsync(cancellationToken);
        var ordered = slots.OrderBy(slot => slot.Day).ThenBy(slot => slot.Start).ToArray();
        db.Set<AthleteTrainingSlot>().AddRange(ordered.Select(slot => new AthleteTrainingSlot
        {
            AthleteId = id,
            Day = slot.Day,
            Start = slot.Start,
            End = slot.End,
        }));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Summarize(ordered);
    }

    private static DateOnly AdultBirthCutoff(DateOnly today)
    {
        var cutoff = today.AddYears(-18);
        // AgeOn treats February 29 as February 28 on non-leap birthdays.
        return today is { Month: 2, Day: 28 } && !DateTime.IsLeapYear(today.Year) && DateTime.IsLeapYear(cutoff.Year)
            ? cutoff.AddDays(1)
            : cutoff;
    }

    private static RecurringTrainingSchedule Summarize(RecurringTrainingSlot[] slots) =>
        new(slots, slots.Length, slots.Sum(slot => slot.End - slot.Start),
            RecurringTrainingRules.Classify(slots.Any(slot => slot.Day <= 5), slots.Any(slot => slot.Day >= 6)));

    private static IQueryable<Athlete> ApplyCriteria(IQueryable<Athlete> query, MemberDirectoryQuery request, DateOnly cutoff)
    {
        if (request.Search is { Length: > 0 } search)
        {
            query = Search(query, search);
        }

        query = request.Age switch
        {
            "minor" => query.Where(athlete => athlete.DateOfBirth > cutoff),
            "adult" => query.Where(athlete => athlete.DateOfBirth <= cutoff),
            _ => query,
        };

        if (request.DocumentType is { } document)
        {
            query = query.Where(athlete => athlete.DocumentType == document);
        }

        if (request.EnrolledFrom is { } from)
        {
            query = query.Where(athlete => athlete.EnrollmentDate >= from);
        }

        if (request.EnrolledTo is { } to)
        {
            query = query.Where(athlete => athlete.EnrollmentDate <= to);
        }

        return query;
    }

    private static IQueryable<Athlete> Search(IQueryable<Athlete> query, string search)
    {
        var pattern = "%" + search.Replace("!", "!!", StringComparison.Ordinal)
            .Replace("%", "!%", StringComparison.Ordinal).Replace("_", "!_", StringComparison.Ordinal) + "%";
        var phoneSearch = search.All(character => char.IsAsciiDigit(character) || "+()- .".Contains(character));
        var digits = string.Concat(search.Where(char.IsAsciiDigit));
        var searchPhone = phoneSearch && digits.Length != 0;
        var phonePattern = "%" + digits + "%";

        return query.Where(athlete =>
            EF.Functions.ILike(MemberSearchFunctions.Unaccent(athlete.FirstNames + " " + athlete.LastNames),
                MemberSearchFunctions.Unaccent(pattern), "!") ||
            EF.Functions.ILike(MemberSearchFunctions.Unaccent(athlete.LastNames + " " + athlete.FirstNames),
                MemberSearchFunctions.Unaccent(pattern), "!") ||
            EF.Functions.ILike(athlete.DocumentNumber, pattern, "!") ||
            EF.Functions.ILike(MemberSearchFunctions.Unaccent(athlete.Email ?? ""), MemberSearchFunctions.Unaccent(pattern), "!") ||
            EF.Functions.ILike(athlete.Phone ?? "", pattern, "!") ||
            (searchPhone && EF.Functions.Like(
                MemberSearchFunctions.ReplacePattern(athlete.Phone ?? "", "[^0-9]", "", "g"), phonePattern, "!")) ||
            athlete.Contacts.Any(association => association.IsGuardian &&
                (EF.Functions.ILike(MemberSearchFunctions.Unaccent(
                    association.Contact.FirstNames + " " + (association.Contact.LastNames ?? "")),
                    MemberSearchFunctions.Unaccent(pattern), "!") ||
                EF.Functions.ILike(MemberSearchFunctions.Unaccent(
                    (association.Contact.LastNames ?? "") + " " + association.Contact.FirstNames),
                    MemberSearchFunctions.Unaccent(pattern), "!"))));
    }

    private IQueryable<Athlete> ApplyScheduleFilters(IQueryable<Athlete> query, MemberDirectoryQuery request)
    {
        var slots = db.Set<AthleteTrainingSlot>();
        query = request.Schedule switch
        {
            "weekday" => query.Where(athlete => slots.Any(s => s.AthleteId == athlete.Id && s.Day <= 5) &&
                !slots.Any(s => s.AthleteId == athlete.Id && s.Day >= 6)),
            "weekend" => query.Where(athlete => slots.Any(s => s.AthleteId == athlete.Id && s.Day >= 6) &&
                !slots.Any(s => s.AthleteId == athlete.Id && s.Day <= 5)),
            "both" => query.Where(athlete => slots.Any(s => s.AthleteId == athlete.Id && s.Day <= 5) &&
                slots.Any(s => s.AthleteId == athlete.Id && s.Day >= 6)),
            "none" => query.Where(athlete => !slots.Any(s => s.AthleteId == athlete.Id)),
            _ => query,
        };

        var days = request.Days;
        if (days.Length == 0 && request.TrainingFrom is null && request.TrainingTo is null)
        {
            return query;
        }

        var start = request.TrainingFrom ?? 0;
        var end = request.TrainingTo ?? RecurringTrainingRules.MinutesPerDay;
        return query.Where(athlete => slots.Any(slot => slot.AthleteId == athlete.Id &&
            (days.Length == 0 || days.Contains(slot.Day)) && slot.Start < end && slot.End > start));
    }

    private static IOrderedQueryable<Athlete> Sort(IQueryable<Athlete> query, string sort) => sort switch
    {
        "name-desc" => query.OrderByDescending(athlete => athlete.LastNames).ThenByDescending(athlete => athlete.FirstNames),
        "enrollment" => query.OrderBy(athlete => athlete.EnrollmentDate),
        "enrollment-desc" => query.OrderByDescending(athlete => athlete.EnrollmentDate),
        "age" => query.OrderByDescending(athlete => athlete.DateOfBirth),
        "age-desc" => query.OrderBy(athlete => athlete.DateOfBirth),
        _ => query.OrderBy(athlete => athlete.LastNames).ThenBy(athlete => athlete.FirstNames),
    };
}
