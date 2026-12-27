namespace Orux.Core.Storage;

/// <summary>Defines storage operations for checkout requests.</summary>
public abstract class CheckoutRequestsMap
{
    /// <summary>Projects status data from checkout requests.</summary>
    public sealed class StatusRow
    {
        /// <summary>Gets the holder.</summary>
        public string? Holder { get; init; }
        /// <summary>Gets the resource.</summary>
        public string Resource { get; init; } = null!;
        /// <summary>Gets the generation.</summary>
        public long Generation { get; init; }
        /// <summary>Indicates whether modified applies.</summary>
        public bool Modified { get; init; }
    }

    /// <summary>Returns acquire for checkout requests.</summary>
    public abstract List<string> Acquire(string root);
    /// <summary>Returns status for checkout requests.</summary>
    public abstract List<StatusRow> Status(string root);
    /// <summary>Deletes checkout requests data for release child.</summary>
    public abstract int DeleteReleaseChild(string key, string root);
    /// <summary>Inserts checkout requests data for request.</summary>
    public abstract int InsertRequest(string root, string resource);
    /// <summary>Updates checkout requests data for acquire.</summary>
    public abstract int UpdateAcquire(string root);
}
