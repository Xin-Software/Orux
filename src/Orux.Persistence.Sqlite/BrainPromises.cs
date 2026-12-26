using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private const string ReviewPrefix = " review ";

    private const string ReconsiderPrefix = " reconsider ";

    private static bool Reconsidering(string id) =>
        id.StartsWith(ReconsiderPrefix, StringComparison.Ordinal);

    private static string ReviewId(string id) =>
        id[(Reconsidering(id) ? ReconsiderPrefix.Length : ReviewPrefix.Length)..];

    private static bool IsReview(string id) =>
        id.StartsWith(ReviewPrefix, StringComparison.Ordinal) || Reconsidering(id);

    private void InitializePromises() => writer.Execute(
        """
        CREATE TABLE IF NOT EXISTS brain_promises(
            id TEXT PRIMARY KEY,thread TEXT NOT NULL,source TEXT NOT NULL,
            proposal TEXT NOT NULL,created TEXT NOT NULL,
            state TEXT NOT NULL DEFAULT 'open',delivery TEXT,closed TEXT,
            observation TEXT,observed TEXT,evaluation TEXT,evaluated TEXT
        );
        CREATE INDEX IF NOT EXISTS promise_source ON brain_promises(source);
        CREATE INDEX IF NOT EXISTS promise_pending ON brain_promises(observation)
            WHERE state!='released' AND observation IS NULL;
        """ + ForecastView);

    internal object RecordPromise(
        string id,
        BrainPromise promise,
        string? sourceEventId = null) => writer.Write(
            () =>
        {
            BrainReceipt source =
                writer.Brain.BrainInbox.RecordPromise(Fields.Key(sourceEventId ?? id))
                    .Select(Receipt).SingleOrDefault()
                    ?? throw new ApiError(404, "unknown_source");
            InsertPromise(source, id, promise);
            writer.AfterCommit(Wake);
            return Promises(id).Single();
        });

    internal object[] RecordObligations(string runId, JsonElement obligations) => writer.Write(
        () =>
        {
            BrainReceipt source = Activation(runId).Item;
            if (!IsOperatorEvent(source.EventId))
                throw new ApiError(403, "forbidden");
            Obligation[] records = Obligation.Read(obligations);
            foreach (Obligation record in records)
                InsertPromise(source, record.Id, record.Proposal);
            return records.Select(record => Promises(record.Id).Single()).ToArray();
        });

    private bool InsertPromise(BrainReceipt source, string id, BrainPromise promise)
    {
        string proposal = JsonSerializer.Serialize(promise, JsonSerializerOptions.Web);
        Catalog.Secrets.Reject(id);
        Catalog.Secrets.Reject(promise.Objective);
        Catalog.Secrets.Reject(promise.Criteria);
        Catalog.Secrets.Reject(promise.DesiredOutcome ?? "");
        Catalog.Secrets.Reject(promise.Intention ?? "");
        Catalog.Secrets.Reject(promise.Prediction ?? "");
        Catalog.Secrets.Reject(promise.EventId ?? promise.RunId ?? "");
        int inserted = writer.Promise.BrainPromises.InsertPromise(
                           id,
                           source.ConversationId,
                           source.RunId,
                           proposal,
                           Now());
        if (inserted != 0 && promise.Procedure is { } procedure)
            CheckForecastProcedure(source.RunId!, procedure);
        if (inserted == 0 && writer.Promise.BrainPromises.ReadInsertPromise(
                                id,
                                proposal,
                                source.EventId) == null)
            throw new ApiError(409, "idempotency_conflict");
        CaptureSubject(ReviewPrefix + id, source.RunId!);
        return inserted != 0;
    }

    private void SavePlan(BrainReceipt pending, BrainDisposition disposition)
    {
        if (!IsOperatorEvent(pending.EventId))
            throw new ApiError(403, "forbidden");
        if (disposition.Promise != null)
            InsertPromise(pending, pending.EventId, disposition.Promise);
        foreach (Obligation record in disposition.Obligations ?? [])
            InsertPromise(pending, record.Id, record.Proposal);
    }

    private void SettlePromise(BrainReceipt pending, BrainDisposition disposition)
    {
        if (disposition.Promise != null || disposition.ResolvePromise != null
            || disposition.Obligations is { Length: > 0 })
        {
            SavePlan(pending, disposition);
            if (disposition.ResolvePromise is { } id)
                ConfirmDelivery(id, pending, "open");
        }
        if (IsReview(pending.EventId) && disposition.State == "handled")
        {
            string id = ReviewId(pending.EventId);
            if (!Reconsidering(pending.EventId))
                ConfirmDelivery(id, pending, "queued");
            if (disposition.Evaluation is { } outcome)
                EvaluatePrediction(id, outcome);
        }
        else if (disposition.Evaluation != null)
            throw new ApiError(403, "forbidden");
    }

    private void ConfirmDelivery(string id, BrainReceipt receipt, string state)
    {
        if (writer.Promise.BrainPromises.UpdateConfirmDelivery(
                receipt.EventId,
                Now(),
                id,
                receipt.ConversationId,
                state) != 1)
            throw new ApiError(409, "promise_conflict");
    }

    internal object? ReviewDetails(string id) =>
        IsReview(id) ? Promises(ReviewId(id)).Single() : null;

    internal object[] Promises(string? id, long offset = 0, int limit = 100)
    {
        lock (writer.Sync)
            return writer.Promise.BrainPromises.Promises(
                       ReviewPrefix,
                       id,
                       offset,
                       ReconsiderPrefix,
                       limit).Select(row => (object)new
                       {
                           id = row.Id,
                           conversationId = row.Thread,
                           sourceRunId = row.Source,
                           promise = JsonSerializer.Deserialize<JsonElement>(row.Proposal),
                           created = row.Created,
                           state = row.State,
                           delivery = row.Delivery,
                           closed = row.Closed,
                           observation = JsonSerializer.Deserialize<JsonElement>(row.Observation
                               ?? "null"),
                           observed = row.Observed,
                           evaluation = row.Evaluation,
                           evaluated = row.Evaluated,
                           reviewState = row.ReviewState,
                           reviewRunId = row.ReviewRun,
                           sourceEventId = row.Event,
                           reconsiderationState = row.ReconsiderState,
                           reconsiderationRunId = row.ReconsiderRun,
                           action = row.TaskState is null ? null : new
                           {
                               callId = row.Call,
                               key = row.TaskKey,
                               runId = row.Child,
                               state = row.TaskState!,
                               commandComparison = row.CommandComparison,
                           },
                       }).ToArray();
    }

    internal object EvaluatePromise(string id, string outcome) => writer.Write(
        () =>
        {
            EvaluatePrediction(id, outcome);
            FinishManualExperiment(id);
            return Promises(id).Single();
        });

    private void EvaluatePrediction(string id, string outcome)
    {
        if (outcome is not ("confirmed" or "contradicted"))
            throw new ApiError(422, "invalid_evaluation");
        if (writer.Promise.BrainPromises.UpdateEvaluatePrediction(outcome, Now(), id) == 0)
            throw new ApiError(409, "prediction_unresolved_or_closed");
    }

    internal object ReleasePromise(string id) => writer.Write(
        () =>
        {
            if (writer.Promise.BrainPromises.UpdateReleasePromise(
                    Now(),
                    id,
                    ReviewPrefix + id,
                    ReconsiderPrefix + id) == 0)
                throw new ApiError(409, "promise_conflict");
            writer.Brain.BrainInbox.UpdateReleasePromise(ReviewPrefix + id, ReconsiderPrefix + id);
            return Promises(id).Single();
        });
}
