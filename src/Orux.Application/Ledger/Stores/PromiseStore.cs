using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed class PromiseStore(LedgerSession db)
{
    internal BrainPromisesMap BrainPromises => db.Storage.Promise.BrainPromises;
    internal ForecastLinksMap ForecastLinks => db.Storage.Promise.ForecastLinks;
    internal ForecastIntentionsMap ForecastIntentions => db.Storage.Promise.ForecastIntentions;

    internal bool Insert(BrainReceipt source, string id, string proposal)
    {
        int inserted = BrainPromises.InsertPromise(
                           id,
                           source.ConversationId,
                           source.RunId,
                           proposal,
                           DateTimeOffset.UtcNow.ToString("O"));
        if (inserted == 0 && BrainPromises.ReadInsertPromise(
                                id,
                                proposal,
                                source.EventId) == null)
            throw new ApiError(409, "idempotency_conflict");
        return inserted != 0;
    }

    internal int BindForecast(string run, string? key, string? child, string? call = null) =>
        ForecastLinks.UpdateBindForecast(run, key, child, call);
}
