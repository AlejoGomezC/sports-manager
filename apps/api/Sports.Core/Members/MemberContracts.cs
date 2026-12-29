namespace Sports.Core.Members;

/// <summary>Editable data for a club athlete.</summary>
public sealed record AthleteInput(
    string? FirstNames,
    string? LastNames,
    string? DocumentType,
    string? DocumentNumber,
    DateOnly? DateOfBirth,
    DateOnly? EnrollmentDate,
    string? Status,
    string? Sex,
    string? Email,
    string? Phone,
    string? Address,
    string? DominantHand,
    string? Notes,
    EmergencyContact? EmergencyContact,
    IReadOnlyList<GuardianLinkInput?>? Guardians);

/// <summary>Editable data for a guardian shared by one or more athletes.</summary>
public sealed record GuardianInput(
    string? FirstNames,
    string? LastNames,
    string? DocumentType,
    string? DocumentNumber,
    string? Phone,
    string? Email);

/// <summary>Connection to an existing or newly registered guardian.</summary>
public sealed record GuardianLinkInput(
    Guid? GuardianId,
    GuardianInput? Guardian,
    string? Relationship,
    bool IsPrimaryContact,
    bool IsResponsibleForPayment);

/// <summary>Basic emergency contact, separate from guardians and medical records.</summary>
public sealed record EmergencyContact(string? Name, string? Phone, string? Relationship);

/// <summary>Minimal athlete identification for navigating to profiles.</summary>
public sealed record AthleteSummary(Guid Id, string FirstNames, string LastNames, string Status);

/// <summary>Guardian identity and contact details.</summary>
public sealed record GuardianRecord(
    Guid Id, string FirstNames, string LastNames, string DocumentType, string DocumentNumber, string Phone, string? Email);

/// <summary>Guardian attributes specific to this athlete.</summary>
public sealed record GuardianLink(
    GuardianRecord Guardian, string Relationship, bool IsPrimaryContact, bool IsResponsibleForPayment);

/// <summary>Administrative view of an individual athlete.</summary>
public sealed record AthleteProfile(
    Guid Id,
    string FirstNames,
    string LastNames,
    string DocumentType,
    string DocumentNumber,
    DateOnly DateOfBirth,
    DateOnly EnrollmentDate,
    string Status,
    string? Sex,
    string? Email,
    string? Phone,
    string? Address,
    string? DominantHand,
    string? Notes,
    EmergencyContact? EmergencyContact,
    IReadOnlyList<GuardianLink> Guardians,
    int Age,
    bool HasPhoto);

/// <summary>Protected athlete photo with its validated media type.</summary>
public sealed record ProfilePhoto(byte[] Bytes, string MediaType);
