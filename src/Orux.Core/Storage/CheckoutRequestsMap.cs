namespace Orux.Core.Storage;

internal abstract class CheckoutRequestsMap
{
    internal sealed class StatusRow
    {
        internal string? Holder { get; init; }
        internal string Resource { get; init; } = null!;
        internal long Generation { get; init; }
        internal bool Modified { get; init; }
    }

    internal abstract List<string> Acquire(string root);
    internal abstract List<StatusRow> Status(string root);
    internal abstract int DeleteReleaseChild(string key, string root);
    internal abstract int InsertRequest(string root, string resource);
    internal abstract int UpdateAcquire(string root);
}
