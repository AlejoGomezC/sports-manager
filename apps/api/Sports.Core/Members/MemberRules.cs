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
        ValidateIdentity(input.FirstNames, input.LastNames, input.DocumentType, input.DocumentNumber, errors);
        ValidateDates(input, today, errors);
        ValidateContacts(input, errors);
        ValidateRelationships(input, today, errors);
        if (input.Status is not ("active" or "inactive"))
        {
            errors["status"] = ["Choose Active or Inactive."];
        }

        return errors;
    }

    /// <summary>Validates guardian identity and required contact information.</summary>
    public static Dictionary<string, string[]> ValidateGuardian(GuardianInput input)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        ValidateIdentity(input.FirstNames, input.LastNames, input.DocumentType, input.DocumentNumber, errors);
        ValidateText(input.Phone, "phone", 40, errors, required: true);
        ValidateEmail(input.Email, errors);
        return errors;
    }

    /// <summary>Trims optional text and normalizes blank values to null.</summary>
    public static string? OptionalText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void ValidateIdentity(
        string? firstNames,
        string? lastNames,
        string? documentType,
        string? documentNumber,
        Dictionary<string, string[]> errors)
    {
        ValidateText(firstNames, "firstNames", 100, errors, required: true);
        ValidateText(lastNames, "lastNames", 100, errors, required: true);
        ValidateText(documentType, "documentType", 30, errors, required: true);
        ValidateText(documentNumber, "documentNumber", 40, errors, required: true);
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

        if (input.EmergencyContact is { } emergency)
        {
            ValidateText(emergency.Name, "emergencyContact.name", 200, errors, required: true);
            ValidateText(emergency.Phone, "emergencyContact.phone", 40, errors, required: true);
            ValidateText(emergency.Relationship, "emergencyContact.relationship", 60, errors);
        }
    }

    private static void ValidateRelationships(AthleteInput input, DateOnly today, Dictionary<string, string[]> errors)
    {
        var links = input.Guardians ?? [];
        if (links.Count == 0 && input.DateOfBirth is { } birthday && birthday <= today && AgeOn(birthday, today) < 18)
        {
            errors["guardians"] = ["Add at least one guardian for an athlete under 18."];
            return;
        }

        if (links.Count(link => link?.IsPrimaryContact == true) > 1)
        {
            errors["guardians"] = ["Designate no more than one primary contact."];
            return;
        }

        var identities = new HashSet<Guid>();
        if (links.Any(link => !ValidLink(link, identities)))
        {
            errors["guardians"] = ["Each link needs a relationship and one distinct guardian with valid contact details."];
        }
    }

    private static bool ValidLink(GuardianLinkInput? link, HashSet<Guid> identities)
    {
        if (link?.Relationship is not { } relationship || relationship.Trim().Length is 0 or > 60 ||
            relationship.Contains('\0') || (link.GuardianId is null) == (link.Guardian is null))
        {
            return false;
        }

        return link.GuardianId is { } id
            ? id != Guid.Empty && identities.Add(id)
            : ValidateGuardian(link.Guardian!).Count == 0;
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
