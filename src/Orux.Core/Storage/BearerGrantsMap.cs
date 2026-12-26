namespace Orux.Core.Storage;

internal abstract class BearerGrantsMap
{
    internal sealed class GrantRow
    {
        internal string? Parent { get; init; }
        internal string? Version { get; init; }
        internal string? Workflow { get; init; }
        internal string Id { get; init; } = null!;
        internal long Expires { get; init; }
        internal bool Issue { get; init; }
        internal string Scopes { get; init; } = null!;
        internal int Remaining { get; init; }
        internal bool Revoked { get; init; }
        internal int Depth { get; init; }
        internal bool ApproveCustomBrain { get; init; }
        internal string Environment { get; init; } = null!;
    }

    internal abstract List<GrantRow> ActiveGrant(string id);
    internal abstract List<GrantRow> CommandParent(
        string version,
        string environment,
        string revision,
        long expires);
    internal abstract List<GrantRow> ManageGrant(string? caller, string? target);
    internal abstract List<GrantRow> ManageGrantId(string? caller);
    internal abstract object? ReadAuthenticateGrant(byte[] digest, long expires);
    internal abstract long? ReadGrantCurrent(string id, long expires);
    internal abstract int InsertStoreGrant(
        string grantId,
        string? parent,
        byte[]? digest,
        long expires,
        bool issue,
        string scopes,
        string? version,
        int remaining,
        int depth);
    internal abstract int UpdateChargeGrant(string grantId);
    internal abstract int UpdateManageGrant(string? target);
}
