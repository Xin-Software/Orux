using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.BrainInbox;
using static Orux.Application.Ledger.DiscoveryCycle;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.Ledger;

internal sealed class ExperimentReviews(
    IBrainStore brainData,
    IDiscoveryStore discoveryData,
    IPromiseReader promiseData,
    ILedgerSynchronization synchronization,
    Catalog Catalog,
    PromiseLedger PromiseLedger,
    DiscoveryQueue discoveryQueue) : IExperimentReviewsProjection
{
    // Pin the review policy to the coordinator that created the experiment.
    internal bool BackgroundExperiment(string version, string? kind) =>
        kind == "expectation" && Catalog.DesignFor(version)?.Rows.Any(
            row => row.Kind == "Agent records"
                && row.Configuration?.TryGetValue("method", out JsonElement method) == true
                && method.GetString() == "orientSubject") == true;

    internal bool CanReviewExperiments(BrainRevision revision) =>
        Catalog.DesignFor(revision.Version)?.Rows.Any(r => r.Kind == "Route experiment") == true;

    /// <inheritdoc />
    public string? ExperimentReference(BrainReceipt item)
    {
        if (!IsDiscovery(item.EventId))
            return null;
        lock (synchronization.Sync)
            return discoveryData.ReadExperimentReference(item.RunId);
    }

    // The inbox row preserves the existing deadline, late evidence and promise API.
    // Only the Discovery item owns a run. A paused installation must never wake the foreground.
    internal void QueueExperiment(string origin, string reference)
    {
        brainData.QueueExperiment(reference);
        discoveryQueue.OfferDiscovery(new(origin, "prediction", reference));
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
            && promiseData.GetObservationById(ReviewId(reference)) is not string)
            throw new ApiError(422, "unobserved_prediction");
        Catalog.Secrets.Reject(decision.Reply ?? "");
        return decision;
    }

    // A manual verdict supersedes queued work. Do not race an admitted review.
    internal void FinishManualExperiment(string id)
    {
        string first = ReviewPrefix + id;
        string late = ReconsiderPrefix + id;
        if (discoveryData.ReadFinishManualExperiment(first, late) is string)
            throw new ApiError(409, "promise_conflict");
        discoveryData.FinishExperiment(first, late, Now(), id);
    }

    internal void CloseExperiment(string? reference, string state, BrainDisposition? verdict)
    {
        if (reference == null || state != "done" || verdict == null)
            return;
        string id = ReviewId(reference);
        BrainReceipt review =
            brainData.ReceiveBrainMessage(reference).Single();
        if (review.State == "ignored")
            return;
        if (!Reconsidering(reference))
            PromiseLedger.ConfirmDelivery(id, review, "queued");
        if (verdict.Evaluation != null
            && promiseData.GetEvaluationById(id) is not string)
            PromiseLedger.EvaluatePrediction(id, verdict.Evaluation);
        brainData.CloseExperiment(reference, verdict.Reply, verdict.Reason);
        discoveryQueue.OfferReview(review, verdict);
    }

    /// <inheritdoc />
    public object[] ActivePredictions(BrainReceipt item, string? subject)
    {
        if (!IsOperatorEvent(item.EventId))
            return [];
        lock (synchronization.Sync)
            return promiseData.ActivePredictions(
                       item.EventId,
                       item.ConversationId,
                       subject).Select(row => (object)new
                       {
                           id = row.Id,
                           forecast = JsonSerializer.Deserialize<JsonElement>(row.Proposal),
                       }).ToList().ToArray();
    }
}
