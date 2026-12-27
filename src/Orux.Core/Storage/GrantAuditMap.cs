namespace Orux.Core.Storage;

/// <summary>Defines storage operations for grant audit.</summary>
public abstract class GrantAuditMap
{
    /// <summary>Inserts grant audit data for audit.</summary>
    public abstract int InsertAudit(
        string created,
        string? caller,
        string operation,
        string? target);
}
