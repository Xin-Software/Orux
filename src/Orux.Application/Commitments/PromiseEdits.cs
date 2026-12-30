using Orux.Core;

namespace Orux.Application.Commitments;

internal static class PromiseEdits
{
    internal static bool Insert(
        this IPromiseStore store,
        BrainReceipt source,
        string id,
        string proposal)
    {
        var promise = new Commitment(id, source.EventId, proposal);
        if (store.Add(promise, source.ConversationId, source.RunId))
            return true;
        if (store.Load(id) is not { } prior || !prior.Matches(promise))
            throw new ApiError(409, "idempotency_conflict");
        return false;
    }

    internal static int BindForecast(
        this IPromiseStore store,
        string run,
        string? key,
        string? child,
        string? call = null) =>
        store.AttachForecast(run, key, child, call);
}
