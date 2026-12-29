using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sports.Core.Members;
using Sports.Infrastructure.Persistence;

namespace Sports.Infrastructure.Members;

/// <summary>Operations on athlete profiles and shared guardian records.</summary>
public sealed class MemberStore
{
    private static readonly Expression<Func<Guardian, GuardianRecord>> GuardianProjection = guardian =>
        new GuardianRecord(guardian.Id, guardian.FirstNames, guardian.LastNames, guardian.DocumentType,
            guardian.DocumentNumber, guardian.Phone, guardian.Email);

    private readonly SportsDbContext db;

    internal MemberStore(SportsDbContext db) => this.db = db;

    /// <summary>Registers the scoped members store.</summary>
    public static void Register(IServiceCollection services) =>
        services.AddScoped(provider => new MemberStore(provider.GetRequiredService<SportsDbContext>()));

    /// <summary>Lists minimal athlete data for profile navigation.</summary>
    public async Task<IReadOnlyList<AthleteSummary>> ListAthletesAsync(CancellationToken cancellationToken) =>
        await db.Set<Athlete>().AsNoTracking().OrderBy(athlete => athlete.LastNames)
            .ThenBy(athlete => athlete.FirstNames).ThenBy(athlete => athlete.Id)
            .Select(athlete => new AthleteSummary(athlete.Id, athlete.FirstNames, athlete.LastNames, athlete.Status))
            .ToListAsync(cancellationToken);

    /// <summary>Returns athlete details without loading photo bytes.</summary>
    public async Task<AthleteProfile?> FindAthleteAsync(Guid id, DateOnly today, CancellationToken cancellationToken)
    {
        var profile = await db.Set<Athlete>().AsNoTracking().Where(athlete => athlete.Id == id)
            .Select(athlete => new AthleteProfile(
                athlete.Id, athlete.FirstNames, athlete.LastNames, athlete.DocumentType, athlete.DocumentNumber,
                athlete.DateOfBirth, athlete.EnrollmentDate, athlete.Status, athlete.Sex, athlete.Email,
                athlete.Phone, athlete.Address, athlete.DominantHand, athlete.Notes,
                athlete.EmergencyName == null ? null :
                    new EmergencyContact(athlete.EmergencyName, athlete.EmergencyPhone, athlete.EmergencyRelationship),
                athlete.Guardians.OrderByDescending(link => link.IsPrimaryContact)
                    .ThenBy(link => link.Guardian.LastNames).ThenBy(link => link.Guardian.FirstNames)
                    .ThenBy(link => link.GuardianId)
                    .Select(link => new GuardianLink(
                        new GuardianRecord(link.GuardianId, link.Guardian.FirstNames, link.Guardian.LastNames,
                            link.Guardian.DocumentType, link.Guardian.DocumentNumber, link.Guardian.Phone, link.Guardian.Email),
                        link.Relationship, link.IsPrimaryContact, link.IsResponsibleForPayment)).ToList(),
                0, athlete.Photo != null))
            .SingleOrDefaultAsync(cancellationToken);

        return profile is null ? null : profile with { Age = MemberRules.AgeOn(profile.DateOfBirth, today) };
    }

    /// <summary>Lists reusable guardian records.</summary>
    public async Task<IReadOnlyList<GuardianRecord>> ListGuardiansAsync(CancellationToken cancellationToken) =>
        await db.Set<Guardian>().AsNoTracking().OrderBy(guardian => guardian.LastNames)
            .ThenBy(guardian => guardian.FirstNames).ThenBy(guardian => guardian.Id)
            .Select(GuardianProjection).ToListAsync(cancellationToken);

    /// <summary>Finds an individual guardian record.</summary>
    public Task<GuardianRecord?> FindGuardianAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<Guardian>().AsNoTracking().Where(guardian => guardian.Id == id)
            .Select(GuardianProjection).SingleOrDefaultAsync(cancellationToken);

    /// <summary>Creates or updates an athlete and the entire guardian relationship set together.</summary>
    public async Task<MemberWriteResult> SaveAthleteAsync(
        Guid? id, AthleteInput input, CancellationToken cancellationToken)
    {
        var athlete = await LoadAthleteAsync(id, cancellationToken);
        if (athlete is null)
        {
            return new(MemberWriteStatus.NotFound);
        }

        var inputs = (input.Guardians ?? []).Cast<GuardianLinkInput>().ToList();
        var guardians = await LoadGuardiansAsync(inputs, cancellationToken);
        if (guardians is null)
        {
            return new(MemberWriteStatus.GuardiansNotFound);
        }

        athlete.Apply(input);
        var links = athlete.Guardians.ToDictionary(link => link.GuardianId);
        foreach (var linkInput in inputs)
        {
            var guardian = ResolveGuardian(linkInput, guardians);
            var link = links.GetValueOrDefault(guardian.Id);
            if (link is null)
            {
                link = new AthleteGuardian { AthleteId = athlete.Id, GuardianId = guardian.Id, Guardian = guardian };
                athlete.Guardians.Add(link);
            }
            else
            {
                links.Remove(guardian.Id);
            }

            link.Apply(linkInput);
        }

        db.RemoveRange(links.Values);
        if (id is null)
        {
            db.Add(athlete);
        }

        return await SaveAsync(athlete.Id, cancellationToken);
    }

    /// <summary>Creates or edits shared guardian identity and contact details.</summary>
    public async Task<MemberWriteResult> SaveGuardianAsync(
        Guid? id, GuardianInput input, CancellationToken cancellationToken)
    {
        var guardian = id is { } existing
            ? await db.Set<Guardian>().SingleOrDefaultAsync(item => item.Id == existing, cancellationToken)
            : new Guardian { Id = Guid.NewGuid() };
        if (guardian is null)
        {
            return new(MemberWriteStatus.NotFound);
        }

        guardian.Apply(input);
        if (id is null)
        {
            db.Add(guardian);
        }

        return await SaveAsync(guardian.Id, cancellationToken);
    }

    /// <summary>Gets a photo separately from the profile and list.</summary>
    public Task<ProfilePhoto?> FindPhotoAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<AthletePhoto>().AsNoTracking().Where(photo => photo.AthleteId == id)
            .Select(photo => new ProfilePhoto(photo.Bytes, photo.MediaType)).SingleOrDefaultAsync(cancellationToken);

    /// <summary>Replaces a photo atomically without creating an athlete.</summary>
    public async Task<bool> SavePhotoAsync(Guid id, ProfilePhoto photo, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "AthletePhotos" ("AthleteId", "Bytes", "MediaType")
            SELECT "Id", {photo.Bytes}, {photo.MediaType} FROM "Athletes" WHERE "Id" = {id}
            ON CONFLICT ("AthleteId") DO UPDATE
            SET "Bytes" = EXCLUDED."Bytes", "MediaType" = EXCLUDED."MediaType"
            """, cancellationToken) == 1;

    /// <summary>Removes an optional photo without modifying the athlete or their relationships.</summary>
    public async Task<bool> RemovePhotoAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await db.Set<Athlete>().AnyAsync(athlete => athlete.Id == id, cancellationToken))
        {
            return false;
        }

        await db.Set<AthletePhoto>().Where(photo => photo.AthleteId == id).ExecuteDeleteAsync(cancellationToken);
        return true;
    }

    private Task<Athlete?> LoadAthleteAsync(Guid? id, CancellationToken cancellationToken) =>
        id is { } existing
            ? db.Set<Athlete>().Include(athlete => athlete.Guardians).ThenInclude(link => link.Guardian)
                .SingleOrDefaultAsync(athlete => athlete.Id == existing, cancellationToken)
            : Task.FromResult<Athlete?>(new Athlete { Id = Guid.NewGuid() });

    private async Task<Dictionary<Guid, Guardian>?> LoadGuardiansAsync(
        List<GuardianLinkInput> links, CancellationToken cancellationToken)
    {
        var ids = links.Where(link => link.GuardianId.HasValue).Select(link => link.GuardianId!.Value).ToArray();
        var guardians = await db.Set<Guardian>().Where(guardian => ids.Contains(guardian.Id))
            .ToDictionaryAsync(guardian => guardian.Id, cancellationToken);
        return guardians.Count == ids.Length ? guardians : null;
    }

    private Guardian ResolveGuardian(GuardianLinkInput input, Dictionary<Guid, Guardian> guardians)
    {
        if (input.GuardianId is { } id)
        {
            return guardians[id];
        }

        var guardian = new Guardian { Id = Guid.NewGuid() };
        guardian.Apply(input.Guardian!);
        db.Add(guardian);
        return guardian;
    }

    private async Task<MemberWriteResult> SaveAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return new(MemberWriteStatus.Saved, id);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(MemberWriteStatus.Conflict);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return new(MemberWriteStatus.Conflict);
        }
    }
}
