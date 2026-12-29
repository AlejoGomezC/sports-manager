namespace Sports.Core.Members;

/// <summary>Editable data for a club athlete.</summary>
public sealed record AthleteInput(
    string? FirstNames, string? LastNames, string? DocumentType, string? DocumentNumber,
    DateOnly? DateOfBirth, DateOnly? EnrollmentDate, string? Status, string? Sex, string? Email,
    string? Phone, string? Address, string? DominantHand, string? Notes,
    IReadOnlyList<ContactLinkInput?>? Contacts);

/// <summary>Editable details for a person shared across athletes.</summary>
public sealed record RelatedContactInput(
    string? FirstNames, string? LastNames, string? DocumentType, string? DocumentNumber,
    string? Phone, string? Email);

/// <summary>Roles held by a new or existing contact for one athlete.</summary>
public sealed record ContactLinkInput(
    Guid? ContactId, RelatedContactInput? Contact, string? Relationship, bool IsGuardian,
    bool IsPrimaryContact, bool IsResponsibleForPayment, bool IsEmergencyContact);

/// <summary>Minimal athlete data for profile navigation.</summary>
public sealed record AthleteSummary(Guid Id, string FirstNames, string LastNames, string Status);

/// <summary>Contact identity and details shared across linked athletes.</summary>
public sealed record RelatedContactRecord(
    Guid Id, string FirstNames, string? LastNames, string? DocumentType, string? DocumentNumber,
    string Phone, string? Email, string? LegacyDocumentType, bool HasGuardianRole);

/// <summary>Relationship-specific roles and any legacy emergency kinship.</summary>
public sealed record ContactLink(
    RelatedContactRecord Contact, string? Relationship, bool IsGuardian, bool IsPrimaryContact,
    bool IsResponsibleForPayment, bool IsEmergencyContact, string? LegacyEmergencyRelationship);

/// <summary>Administrative view of an individual athlete.</summary>
public sealed record AthleteProfile(
    Guid Id, string FirstNames, string LastNames, string? DocumentType, string DocumentNumber,
    DateOnly DateOfBirth, DateOnly EnrollmentDate, string Status, string? Sex, string? Email,
    string? Phone, string? Address, string? DominantHand, string? Notes,
    IReadOnlyList<ContactLink> Contacts, int Age, bool HasPhoto, string? LegacyDocumentType);

/// <summary>Protected athlete photo with its validated media type.</summary>
public sealed record ProfilePhoto(byte[] Bytes, string MediaType);
