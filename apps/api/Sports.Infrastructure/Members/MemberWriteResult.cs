namespace Sports.Infrastructure.Members;

/// <summary>Outcome of a members write.</summary>
public enum MemberWriteStatus
{
    /// <summary>The record was saved.</summary>
    Saved,
    /// <summary>The target record does not exist.</summary>
    NotFound,
    /// <summary>A selected related contact does not exist.</summary>
    ContactsNotFound,
    /// <summary>A guardian relationship needs a complete identification document.</summary>
    GuardianDocumentRequired,
    /// <summary>Shared contact details are invalid for its current roles.</summary>
    InvalidContact,
    /// <summary>A document conflicts or a concurrent update occurred.</summary>
    Conflict,
}

/// <summary>Result and stable identifier of a members write.</summary>
public readonly record struct MemberWriteResult(MemberWriteStatus Status, Guid Id = default, Dictionary<string, string[]>? Errors = null);
