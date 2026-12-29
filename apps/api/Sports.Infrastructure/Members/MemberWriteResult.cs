namespace Sports.Infrastructure.Members;

/// <summary>Outcome of a members write.</summary>
public enum MemberWriteStatus
{
    /// <summary>The record was saved.</summary>
    Saved,
    /// <summary>The target record does not exist.</summary>
    NotFound,
    /// <summary>A selected guardian does not exist.</summary>
    GuardiansNotFound,
    /// <summary>A document conflicts or a concurrent update occurred.</summary>
    Conflict,
}

/// <summary>Result and stable identifier of a members write.</summary>
public readonly record struct MemberWriteResult(MemberWriteStatus Status, Guid Id = default);
