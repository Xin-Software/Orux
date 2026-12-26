namespace Orux.Core.Storage;

internal abstract class GrantAuditMap
{
    internal abstract int InsertAudit(
        string created,
        string? caller,
        string operation,
        string? target);
}
