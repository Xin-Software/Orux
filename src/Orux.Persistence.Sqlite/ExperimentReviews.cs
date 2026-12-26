using Orux.Application;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.DiscoveryCycle;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed class ExperimentReviews(
    SqliteWriteContext writer,
    Catalog Catalog,
    DiscoveryCycle Discovery,
    Func<PromiseLedger> getCommitments)
{
    private PromiseLedger PromiseLedger => getCommitments();

    // Pin the review policy to the coordinator that created the experiment.
    internal bool BackgroundExperiment(string version, string? kind) =>
        kind == "expectation" && Catalog.DesignFor(version)?.Rows.Any(
            row => row.Kind == "Agent records"
                && row.Configuration?.TryGetValue("method", out JsonElement method) == true
                && method.GetString() == "orientSubject") == true;

    internal bool CanReviewExperiments(BrainRevision revision) =>
        Catalog.DesignFor(revision.Version)?.Rows.Any(r => r.Kind == "Route experiment") == true;

    internal string? ExperimentReference(BrainReceipt item)
    {
        if (!IsDiscovery(item.EventId))
            return null;
        lock (writer.Sync)
            return writer.Discovery.DiscoveryItems.ReadExperimentReference(item.RunId) as string;
    }

    // The inbox row preserves the existing deadline, late evidence and promise API.
    // Only the Discovery item owns a run. A paused installation must never wake the foreground.
    internal void QueueExperiment(string origin, string reference)
    {
        writer.Brain.BrainInbox.UpdateQueueExperiment(reference);
        Discovery.OfferDiscovery(new(origin, "prediction", reference));
    }

    internal BrainDisposition CheckVerdict(
        BrainDisposition decision,
        string reference,
        string output)
    {
        bool commitment = decision.Promise != null || decision.Obligations != null
            || decision.ResolvePromise != null;
        if (decision.Reply == output)
            throw new ApiError(422, "invalid_prediction_output");
        if (decision.State != "handled" || commitment
            || decision.Reason is not (null or "improvement")
            || decision.Evaluation is not (null or "confirmed" or "contradicted"))
            throw new ApiError(422, "invalid_prediction_output");
        if ((decision.Evaluation != null || decision.Reason != null)
            && writer.Promise.BrainPromises.GetObservationById(ReviewId(reference)) is not string)
            throw new ApiError(422, "unobserved_prediction");
        Catalog.Secrets.Reject(decision.Reply ?? "");
        return decision;
    }

    // A manual verdict supersedes queued work. Do not race an admitted review.
    internal void FinishManualExperiment(string id)
    {
        string first = ReviewPrefix + id;
        string late = ReconsiderPrefix + id;
        if (writer.Discovery.DiscoveryItems.ReadFinishManualExperiment(first, late) is string)
            throw new ApiError(409, "promise_conflict");
        writer.Discovery.DiscoveryItems.UpdateFinishManualExperiment(first, late, Now(), id);
    }

    internal void CloseExperiment(string? reference, string state, BrainDisposition? verdict)
    {
        if (reference == null || state != "done" || verdict == null)
            return;
        string id = ReviewId(reference);
        BrainReceipt review =
            writer.Brain.BrainInbox.ReceiveBrainMessage(reference).Select(Receipt).Single();
        if (review.State == "ignored")
            return;
        if (!Reconsidering(reference))
            PromiseLedger.ConfirmDelivery(id, review, "queued");
        if (verdict.Evaluation != null
            && writer.Promise.BrainPromises.GetEvaluationById(id) is not string)
            PromiseLedger.EvaluatePrediction(id, verdict.Evaluation);
        writer.Brain.BrainInbox.UpdateCloseExperiment(reference, verdict.Reply, verdict.Reason);
        Discovery.OfferReview(review, verdict);
    }

    internal object[] ActivePredictions(BrainReceipt item, string? subject)
    {
        if (!IsOperatorEvent(item.EventId))
            return [];
        lock (writer.Sync)
            return writer.Promise.BrainPromises.ActivePredictions(
                       item.EventId,
                       item.ConversationId,
                       subject).Select(row => (object)new
                       {
                           id = row.Id,
                           forecast = JsonSerializer.Deserialize<JsonElement>(row.Proposal),
                       }).ToList().ToArray();
    }
}

internal sealed record ActivePredictionsQuery(
    BrainReceipt Item,
    string? Subject) : IQuery<object[]>;

internal sealed class ActivePredictionsHandler(
    ExperimentReviews ledger) : QueryHandler<ActivePredictionsQuery, object[]>
{
    /// <inheritdoc />
    protected override object[] Execute(ActivePredictionsQuery request) =>
        ledger.ActivePredictions(request.Item, request.Subject);
}

internal sealed record ExperimentReferenceQuery(BrainReceipt Item) : IQuery<string?>;

internal sealed class ExperimentReferenceHandler(
    ExperimentReviews ledger) : QueryHandler<ExperimentReferenceQuery, string?>
{
    /// <inheritdoc />
    protected override string? Execute(ExperimentReferenceQuery request) =>
        ledger.ExperimentReference(request.Item);
}
