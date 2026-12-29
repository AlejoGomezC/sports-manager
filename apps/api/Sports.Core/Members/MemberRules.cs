using System.Net.Mail;

namespace Sports.Core.Members;

/// <summary>Validation and calendar rules for the single club.</summary>
public static class MemberRules
{
    private static readonly TimeZoneInfo ClubTimeZone = TimeZoneInfo.FindSystemTimeZoneById("America/Bogota");

    /// <summary>Returns the date at the club rather than the API host's local date.</summary>
    public static DateOnly ClubDate(DateTimeOffset utcNow) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utcNow, ClubTimeZone).DateTime);

    /// <summary>Derives age from the current club date and the athlete's birthday.</summary>
    public static int AgeOn(DateOnly dateOfBirth, DateOnly today)
    {
        var age = today.Year - dateOfBirth.Year;
        return dateOfBirth.AddYears(age) > today ? age - 1 : age;
    }

    /// <summary>Validates required athlete details and applicable guardian rules.</summary>
    public static Dictionary<string, string[]> ValidateAthlete(AthleteInput input, DateOnly today)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        ValidateText(input.FirstNames, "firstNames", 100, errors, required: true);
        ValidateText(input.LastNames, "lastNames", 100, errors, required: true);
        ValidateDocument(input.DocumentType, input.DocumentNumber, errors, required: true);
        ValidateDates(input, today, errors);
        ValidateContacts(input, errors);
        ValidateRelationships(input, today, errors);
        if (input.Status is not ("active" or "inactive"))
        {
            errors["status"] = ["Choose Active or Inactive."];
        }

        return errors;
    }

    /// <summary>Validates contact details and identification for guardians.</summary>
    public static Dictionary<string, string[]> ValidateContact(RelatedContactInput input, bool isGuardian)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        ValidateNames(input.FirstNames, input.LastNames, errors, lastNamesRequired: isGuardian);
        ValidateDocument(input.DocumentType, input.DocumentNumber, errors, required: isGuardian);
        ValidateText(input.Phone, "phone", 40, errors, required: true);
        ValidateEmail(input.Email, errors);
        return errors;
    }

    /// <summary>Checks whether a document type belongs to the club's controlled list.</summary>
    public static bool IsDocumentType(string? value) =>
        value?.Trim().ToUpperInvariant() is "RC" or "TI" or "CC" or "TE" or "CE" or "PP";

    /// <summary>Trims optional text and normalizes blank values to null.</summary>
    public static string? OptionalText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void ValidateNames(string? firstNames, string? lastNames,
        Dictionary<string, string[]> errors, bool lastNamesRequired)
    {
        ValidateText(firstNames, "firstNames", 200, errors, required: true);
        ValidateText(lastNames, "lastNames", 100, errors, required: lastNamesRequired);
    }

    private static void ValidateDocument(string? type, string? number, Dictionary<string, string[]> errors, bool required)
    {
        if (!required && OptionalText(type) is null && OptionalText(number) is null)
        {
            return;
        }

        if (!IsDocumentType(type))
        {
            errors["documentType"] = ["Select one of the supported document types."];
        }

        ValidateText(number, "documentNumber", 40, errors, required: true);
    }

    private static void ValidateDates(AthleteInput input, DateOnly today, Dictionary<string, string[]> errors)
    {
        if (input.DateOfBirth is null || input.DateOfBirth > today || input.DateOfBirth == DateOnly.MinValue)
        {
            errors["dateOfBirth"] = ["Enter a date of birth that is not in the future."];
        }

        if (input.EnrollmentDate is null || input.EnrollmentDate > today ||
            input.EnrollmentDate < input.DateOfBirth || input.EnrollmentDate == DateOnly.MinValue)
        {
            errors["enrollmentDate"] = ["Enter an enrollment date from birth through today."];
        }
    }

    private static void ValidateContacts(AthleteInput input, Dictionary<string, string[]> errors)
    {
        ValidateText(input.Phone, "phone", 40, errors);
        ValidateText(input.Address, "address", 250, errors);
        ValidateText(input.Sex, "sex", 30, errors);
        ValidateText(input.DominantHand, "dominantHand", 30, errors);
        ValidateText(input.Notes, "notes", 2000, errors);
        ValidateEmail(input.Email, errors);

    }

    private static void ValidateRelationships(AthleteInput input, DateOnly today, Dictionary<string, string[]> errors)
    {
        var links = input.Contacts ?? [];
        if (!links.Any(link => link?.IsGuardian == true) &&
            input.DateOfBirth is { } birthday && birthday <= today && AgeOn(birthday, today) < 18)
        {
            errors["contacts"] = ["Add at least one guardian for an athlete under 18."];
            return;
        }

        if (links.Count(link => link?.IsPrimaryContact == true) > 1)
        {
            errors["contacts"] = ["Designate no more than one primary contact."];
            return;
        }

        var identities = new HashSet<Guid>();
        if (links.Any(link => !ValidLink(link, identities)))
        {
            errors["contacts"] = ["Each related contact needs at least one responsibility and valid contact details. Guardians need a relationship and an identification document."];
        }
    }

    private static bool ValidLink(ContactLinkInput? link, HashSet<Guid> identities)
    {
        if (link is null || !(link.IsGuardian || link.IsPrimaryContact || link.IsResponsibleForPayment || link.IsEmergencyContact) ||
            (link.ContactId is null) == (link.Contact is null))
        {
            return false;
        }

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        ValidateText(link.Relationship, "relationship", 60, errors, required: link.IsGuardian);
        return errors.Count == 0 && (link.ContactId is { } id
            ? id != Guid.Empty && identities.Add(id)
            : ValidateContact(link.Contact!, link.IsGuardian).Count == 0);
    }

    private static void ValidateEmail(string? value, Dictionary<string, string[]> errors)
    {
        if (OptionalText(value) is { } email &&
            (email.Length > 254 || !MailAddress.TryCreate(email, out var address) || address.Address != email))
        {
            errors["email"] = ["Enter a valid email address."];
        }
    }

    private static void ValidateText(
        string? value, string field, int limit, Dictionary<string, string[]> errors, bool required = false)
    {
        var text = OptionalText(value);
        if (required && text is null)
        {
            errors[field] = ["This field is required."];
        }
        else if (text is not null && (text.Length > limit || text.Contains('\0')))
        {
            errors[field] = [$"Enter valid text using at most {limit} characters."];
        }
    }
}
