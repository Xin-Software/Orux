using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // Pin the review policy to the coordinator that created the experiment.
    private bool BackgroundExperiment(string version, string? kind) =>
        kind == "expectation" && Catalog.DesignFor(version)?.Rows.Any(
            row => row.Kind == "Agent records"
                && row.Configuration?.TryGetValue("method", out JsonElement method) == true
                && method.GetString() == "orientExperiment"
        ) == true;

    private bool CanReviewExperiments(BrainRevision revision) =>
        Catalog.DesignFor(revision.Version)?.Rows.Any(r => r.Kind == "Route experiment") == true;

    internal string? ExperimentReference(BrainReceipt item)
    {
        if (!IsDiscovery(item.EventId))
            return null;
        lock (writer.Sync)
            return writer.Scalar(
                """
                SELECT reference FROM discovery_items
                WHERE run=$0 AND state='running' AND reason='prediction'
                """,
                item.RunId
            ) as string;
    }

    // The inbox row preserves the existing deadline, late evidence and promise API.
    // Only the Discovery item owns a run. A paused installation must never wake the foreground.
    private void QueueExperiment(string origin, string reference)
    {
        writer.Exec("UPDATE brain_inbox SET state='background' WHERE event=$0", reference);
        OfferDiscovery(new(origin, "prediction", reference));
    }

    private BrainDisposition CheckVerdict(BrainDisposition decision, string reference)
    {
        bool commitment = decision.Promise != null || decision.Obligations != null
            || decision.ResolvePromise != null;
        if (decision.State != "handled" || commitment
            || decision.Reason is not (null or "improvement")
            || decision.Evaluation is not (null or "confirmed" or "contradicted"))
            throw new ApiError(422, "invalid_prediction_output");
        if ((decision.Evaluation != null || decision.Reason != null) && writer.Scalar(
            "SELECT observation FROM brain_promises WHERE id=$0",
            ReviewId(reference)
        ) is not string)
            throw new ApiError(422, "unobserved_prediction");
        Catalog.Secrets.Reject(decision.Reply ?? "");
        return decision;
    }

    private void CloseExperiment(string? reference, string state, BrainDisposition? verdict)
    {
        if (reference == null || state is "deferred" or "capacity")
            return;
        string id = ReviewId(reference);
        if (state != "done" || verdict == null)
        {
            writer.Exec(
                "UPDATE brain_inbox SET state=$1 WHERE event=$0 AND state='background'",
                reference,
                state
            );
            return;
        }
        BrainReceipt review = writer.Rows(
            InboxColumns + "WHERE event=$0",
            Receipt,
            reference
        ).Single();
        if (review.State == "ignored")
            return;
        if (!Reconsidering(reference))
            ConfirmDelivery(id, review, "queued");
        if (verdict.Evaluation != null && writer.Scalar(
            "SELECT evaluation FROM brain_promises WHERE id=$0",
            id
        ) is not string)
            EvaluatePrediction(id, verdict.Evaluation);
        writer.Exec(
            "UPDATE brain_inbox SET state='handled',reply=$1,reason=$2 WHERE event=$0",
            reference,
            verdict.Reply,
            verdict.Reason
        );
        OfferReview(review, verdict);
    }

    internal object[] ActivePredictions(BrainReceipt item, string? subject)
    {
        if (!IsOperatorEvent(item.EventId))
            return [];
        lock (writer.Sync)
            return writer.Rows<object>(
                """
                SELECT p.id,p.proposal FROM pending_obligations p
                JOIN brain_promises b ON b.id=p.id
                WHERE b.evaluation IS NULL AND b.observation IS NULL
                  AND json_extract(p.proposal,'$.prediction') IS NOT NULL
                  AND (json_extract(p.proposal,'$.eventId')=$0
                    OR (p.focus=$2 AND $2 IS NOT NULL)
                    OR (p.thread=$1 AND p.focus IS NULL AND $2 IS NULL))
                ORDER BY json_extract(p.proposal,'$.eventId')=$0 DESC,p.seq DESC LIMIT 8
                """,
                row => new
                {
                    id = row.GetString(0),
                    forecast = JsonSerializer.Deserialize<JsonElement>(row.GetString(1)),
                },
                item.EventId,
                item.ConversationId,
                subject
            ).ToArray();
    }
}
