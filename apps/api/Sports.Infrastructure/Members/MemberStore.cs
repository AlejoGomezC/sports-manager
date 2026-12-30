using System.Data;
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
    private static readonly Expression<Func<RelatedContact, RelatedContactRecord>> ContactProjection = contact =>
        new RelatedContactRecord(contact.Id, contact.FirstNames, contact.LastNames, contact.DocumentType,
            contact.DocumentNumber, contact.Phone, contact.Email, contact.LegacyDocumentType,
            contact.AthleteLinks.Any(link => link.IsGuardian));

    private readonly SportsDbContext db;

    internal MemberStore(SportsDbContext db) => this.db = db;

    /// <summary>Registers the scoped members store.</summary>
    public static void Register(IServiceCollection services) =>
        services.AddScoped(provider => new MemberStore(provider.GetRequiredService<SportsDbContext>()));

    /// <summary>Checks an athlete identity without exposing private profile data.</summary>
    public Task<bool> AthleteExistsAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<Athlete>().AnyAsync(athlete => athlete.Id == id, cancellationToken);

    /// <summary>Lists minimal athlete data for profile navigation.</summary>
    public async Task<IReadOnlyList<AthleteSummary>> ListAthletesAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var lifecycle = MemberLifecycleStore.Latest(db, today);
        return await db.Set<Athlete>().AsNoTracking().OrderBy(athlete => athlete.LastNames)
            .ThenBy(athlete => athlete.FirstNames).ThenBy(athlete => athlete.Id)
            .Select(athlete => new AthleteSummary(athlete.Id, athlete.FirstNames, athlete.LastNames,
                lifecycle.Where(change => change.AthleteId == athlete.Id)
                    .Select(change => change.ReturnDate <= today ? "active" : change.Status)
                    .FirstOrDefault() ?? athlete.Status))
            .ToListAsync(cancellationToken);
    }

    /// <summary>Returns athlete details without loading photo bytes.</summary>
    public async Task<AthleteProfile?> FindAthleteAsync(Guid id, DateOnly today, CancellationToken cancellationToken)
    {
        var profile = await db.Set<Athlete>().AsNoTracking().Where(athlete => athlete.Id == id)
            .Select(athlete => new AthleteProfile(
                athlete.Id, athlete.FirstNames, athlete.LastNames, athlete.DocumentType, athlete.DocumentNumber,
                athlete.DateOfBirth, athlete.EnrollmentDate, athlete.Status, athlete.Sex, athlete.Email,
                athlete.Phone, athlete.Address, athlete.DominantHand, athlete.Notes,
                athlete.Contacts.OrderByDescending(link => link.IsPrimaryContact)
                    .ThenBy(link => link.Contact.LastNames).ThenBy(link => link.Contact.FirstNames)
                    .ThenBy(link => link.ContactId)
                    .Select(link => new ContactLink(
                        new RelatedContactRecord(link.ContactId, link.Contact.FirstNames, link.Contact.LastNames,
                            link.Contact.DocumentType, link.Contact.DocumentNumber, link.Contact.Phone, link.Contact.Email,
                            link.Contact.LegacyDocumentType, link.Contact.AthleteLinks.Any(item => item.IsGuardian)),
                        link.Relationship, link.IsGuardian, link.IsPrimaryContact, link.IsResponsibleForPayment,
                        link.IsEmergencyContact, link.LegacyEmergencyRelationship)).ToList(),
                0, athlete.Photo != null, athlete.LegacyDocumentType))
            .SingleOrDefaultAsync(cancellationToken);

        if (profile is null)
        {
            return null;
        }

        var change = await MemberLifecycleStore.Latest(db, today)
            .SingleOrDefaultAsync(entry => entry.AthleteId == id, cancellationToken);
        return profile with { Age = MemberRules.AgeOn(profile.DateOfBirth, today),
            Status = change?.ToRecord().StatusOn(today) ?? profile.Status };
    }

    /// <summary>Lists reusable related contacts.</summary>
    public async Task<IReadOnlyList<RelatedContactRecord>> ListContactsAsync(CancellationToken cancellationToken) =>
        await db.Set<RelatedContact>().AsNoTracking().OrderBy(contact => contact.LastNames)
            .ThenBy(contact => contact.FirstNames).ThenBy(contact => contact.Id)
            .Select(ContactProjection).ToListAsync(cancellationToken);

    /// <summary>Finds an individual related contact.</summary>
    public Task<RelatedContactRecord?> FindContactAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<RelatedContact>().AsNoTracking().Where(contact => contact.Id == id)
            .Select(ContactProjection).SingleOrDefaultAsync(cancellationToken);

    /// <summary>Creates or updates an athlete and their related contact links atomically.</summary>
    public Task<MemberWriteResult> SaveAthleteAsync(Guid? id, AthleteInput input, DateOnly today, CancellationToken cancellationToken) =>
        SaveAsync(() => ApplyAthleteAsync(id, input, today, cancellationToken), cancellationToken);

    /// <summary>Creates or edits one shared contact without changing relationship-specific roles.</summary>
    public Task<MemberWriteResult> SaveContactAsync(Guid? id, RelatedContactInput input, CancellationToken cancellationToken) =>
        SaveAsync(() => ApplyContactAsync(id, input, cancellationToken), cancellationToken);

    private async Task<MemberWriteResult> ApplyAthleteAsync(Guid? id, AthleteInput input, DateOnly today, CancellationToken cancellationToken)
    {
        var athlete = id is { } existing
            ? await db.Set<Athlete>().Include(item => item.Contacts)
                .SingleOrDefaultAsync(item => item.Id == existing, cancellationToken)
            : new Athlete { Id = Guid.NewGuid() };
        if (athlete is null)
        {
            return new(MemberWriteStatus.NotFound);
        }

        var inputs = (input.Contacts ?? []).Cast<ContactLinkInput>().ToArray();
        var ids = inputs.Where(link => link.ContactId.HasValue).Select(link => link.ContactId!.Value).ToArray();
        var people = await db.Set<RelatedContact>().Where(contact => ids.Contains(contact.Id))
            .ToDictionaryAsync(contact => contact.Id, cancellationToken);
        if (people.Count != ids.Length)
        {
            return new(MemberWriteStatus.ContactsNotFound);
        }

        var baseline = athlete.Status;
        athlete.Apply(input);
        if (id is null)
        {
            db.Add(new AthleteLifecycleEntry { AthleteId = athlete.Id, EffectiveFrom = athlete.EnrollmentDate,
                Status = athlete.Status });
        }
        else
        {
            athlete.Status = baseline;
            var last = await MemberLifecycleStore.Latest(db, today)
                .SingleOrDefaultAsync(entry => entry.AthleteId == athlete.Id, cancellationToken);
            if (input.Status is ("active" or "inactive") &&
                input.Status != (last?.ToRecord().StatusOn(today) ?? baseline))
            {
                db.Add(new AthleteLifecycleEntry { AthleteId = athlete.Id, EffectiveFrom = today, Status = input.Status });
            }
        }
        var links = athlete.Contacts.ToDictionary(link => link.ContactId);
        foreach (var linkInput in inputs)
        {
            var contact = ResolveContact(linkInput, people);
            var link = links.GetValueOrDefault(contact.Id);
            if (linkInput.IsGuardian && !CanLinkAsGuardian(contact, link))
            {
                return new(MemberWriteStatus.GuardianDocumentRequired);
            }

            if (link is null)
            {
                link = new AthleteContact { AthleteId = athlete.Id, ContactId = contact.Id, Contact = contact };
                athlete.Contacts.Add(link);
            }
            else
            {
                links.Remove(contact.Id);
            }

            link.Apply(linkInput);
        }

        db.RemoveRange(links.Values);
        if (id is null)
        {
            db.Add(athlete);
        }

        return new(MemberWriteStatus.Saved, athlete.Id);
    }

    private async Task<MemberWriteResult> ApplyContactAsync(
        Guid? id, RelatedContactInput input, CancellationToken cancellationToken)
    {
        var contact = id is { } existing
            ? await db.Set<RelatedContact>().SingleOrDefaultAsync(item => item.Id == existing, cancellationToken)
            : new RelatedContact { Id = Guid.NewGuid() };
        if (contact is null)
        {
            return new(MemberWriteStatus.NotFound);
        }

        // This read and the related-contact writes share a serializable transaction,
        // so adding a guardian link cannot race with removing the required document.
        var isGuardian = id.HasValue && await db.Set<AthleteContact>().AnyAsync(
            link => link.ContactId == id && link.IsGuardian, cancellationToken);
        var errors = MemberRules.ValidateContact(input, isGuardian);
        if (errors.Count != 0)
        {
            return new(MemberWriteStatus.InvalidContact, Errors: errors);
        }

        contact.Apply(input);
        if (id is null)
        {
            db.Add(contact);
        }

        return new(MemberWriteStatus.Saved, contact.Id);
    }

    private static bool CanLinkAsGuardian(RelatedContact contact, AthleteContact? previousLink) =>
        !string.IsNullOrWhiteSpace(contact.LastNames) &&
        !string.IsNullOrWhiteSpace(contact.DocumentNumber) &&
        (MemberRules.IsDocumentType(contact.DocumentType) ||
            (previousLink?.IsGuardian == true && contact.LegacyDocumentType is not null));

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

    private RelatedContact ResolveContact(ContactLinkInput input, Dictionary<Guid, RelatedContact> contacts)
    {
        if (input.ContactId is { } id)
        {
            return contacts[id];
        }

        var contact = new RelatedContact { Id = Guid.NewGuid() };
        contact.Apply(input.Contact!);
        db.Add(contact);
        return contact;
    }

    private async Task<MemberWriteResult> SaveAsync(
        Func<Task<MemberWriteResult>> apply, CancellationToken cancellationToken)
    {
        const int maxAttempts = 3;
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            try
            {
                return await SaveOnceAsync(apply, cancellationToken);
            }
            catch (Exception exception) when (exception.GetBaseException() is PostgresException
                { SqlState: PostgresErrorCodes.SerializationFailure })
            {
                db.ChangeTracker.Clear();
            }
        }

        return new(MemberWriteStatus.Conflict);
    }

    private async Task<MemberWriteResult> SaveOnceAsync(
        Func<Task<MemberWriteResult>> apply, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var result = await apply();
            if (result.Status == MemberWriteStatus.Saved)
            {
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }

            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(MemberWriteStatus.Conflict);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException postgres && IsConflict(postgres))
        {
            return new(MemberWriteStatus.Conflict);
        }
        catch (PostgresException exception) when (IsConflict(exception))
        {
            return new(MemberWriteStatus.Conflict);
        }
    }

    private static bool IsConflict(PostgresException exception) =>
        exception.SqlState == PostgresErrorCodes.UniqueViolation;
}
