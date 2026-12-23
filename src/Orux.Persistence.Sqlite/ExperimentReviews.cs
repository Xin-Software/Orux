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
                && method.GetString() is "orientExperiment" or "orientDialogue" or "orientSubject"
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

    private BrainDisposition CheckVerdict(
        BrainDisposition decision,
        string reference,
        string output
    )
    {
        bool commitment = decision.Promise != null || decision.Obligations != null
            || decision.ResolvePromise != null;
        if (decision.Reply == output)
            throw new ApiError(422, "invalid_prediction_output");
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

    // A manual verdict supersedes queued work. Do not race an admitted review.
    private void FinishManualExperiment(string id)
    {
        string first = ReviewPrefix + id;
        string late = ReconsiderPrefix + id;
        if (writer.Scalar(
            """
            SELECT state FROM discovery_items WHERE reason='prediction'
                AND reference IN ($0,$1) AND state IN ('running','uncertain')
            """,
            first,
            late
        ) is string)
            throw new ApiError(409, "promise_conflict");
        writer.Exec(
            """
            UPDATE discovery_items SET state='discarded',detail='manual_evaluation'
            WHERE reason='prediction' AND reference IN ($0,$1)
                AND state IN ('pending','backlog','failed');
            UPDATE brain_promises SET state='reviewed',closed=$2
            WHERE id=$3 AND state='queued' AND EXISTS(
                SELECT 1 FROM discovery_items WHERE reference=$0 AND reason='prediction');
            """,
            first,
            late,
            Now(),
            id
        );
    }

    private void CloseExperiment(string? reference, string state, BrainDisposition? verdict)
    {
        if (reference == null || state != "done" || verdict == null)
            return;
        string id = ReviewId(reference);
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
                SELECT b.id,b.proposal FROM brain_promises b
                LEFT JOIN pending_obligations p ON p.id=b.id
                WHERE b.evaluation IS NULL AND b.observation IS NULL AND b.state!='released'
                  AND json_extract(b.proposal,'$.prediction') IS NOT NULL
                  AND (json_extract(b.proposal,'$.eventId')=$0
                    OR p.focus=$2 OR (p.thread=$1 AND p.focus IS NULL AND $2 IS NULL))
                ORDER BY json_extract(b.proposal,'$.eventId')=$0 DESC,b.rowid DESC LIMIT 8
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
