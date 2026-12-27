namespace Orux.Core.Storage;

/// <summary>Defines storage operations for bearer grants.</summary>
public abstract class BearerGrantsMap
{
    /// <summary>Projects grant data from bearer grants.</summary>
    public sealed class GrantRow
    {
        /// <summary>Gets the parent.</summary>
        public string? Parent { get; init; }
        /// <summary>Gets the version.</summary>
        public string? Version { get; init; }
        /// <summary>Gets the workflow.</summary>
        public string? Workflow { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the expires.</summary>
        public long Expires { get; init; }
        /// <summary>Indicates whether issue applies.</summary>
        public bool Issue { get; init; }
        /// <summary>Gets the scopes.</summary>
        public string Scopes { get; init; } = null!;
        /// <summary>Gets the remaining.</summary>
        public int Remaining { get; init; }
        /// <summary>Indicates whether revoked applies.</summary>
        public bool Revoked { get; init; }
        /// <summary>Gets the depth.</summary>
        public int Depth { get; init; }
        /// <summary>Indicates whether approve custom brain applies.</summary>
        public bool ApproveCustomBrain { get; init; }
        /// <summary>Gets the environment.</summary>
        public string Environment { get; init; } = null!;
    }

    /// <summary>Returns active grant for bearer grants.</summary>
    public abstract List<GrantRow> ActiveGrant(string id);
    /// <summary>Returns command parent for bearer grants.</summary>
    public abstract List<GrantRow> CommandParent(
        string version,
        string environment,
        string revision,
        long expires);
    /// <summary>Returns manage grant for bearer grants.</summary>
    public abstract List<GrantRow> ManageGrant(string? caller, string? target);
    /// <summary>Returns manage grant identifier for bearer grants.</summary>
    public abstract List<GrantRow> ManageGrantId(string? caller);
    /// <summary>Reads bearer grants data for authenticate grant.</summary>
    public abstract object? ReadAuthenticateGrant(byte[] digest, long expires);
    /// <summary>Reads bearer grants data for grant current.</summary>
    public abstract long? ReadGrantCurrent(string id, long expires);
    /// <summary>Inserts bearer grants data for store grant.</summary>
    public abstract int InsertStoreGrant(
        string grantId,
        string? parent,
        byte[]? digest,
        long expires,
        bool issue,
        string scopes,
        string? version,
        int remaining,
        int depth);
    /// <summary>Updates bearer grants data for charge grant.</summary>
    public abstract int UpdateChargeGrant(string grantId);
    /// <summary>Updates bearer grants data for manage grant.</summary>
    public abstract int UpdateManageGrant(string? target);
}
