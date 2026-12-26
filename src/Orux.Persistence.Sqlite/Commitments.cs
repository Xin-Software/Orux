using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.RunStore;

namespace Orux.Persistence.Sqlite;

internal sealed class Commitments(
    SqliteWriteContext writer,
    Catalog catalog,
    Func<string, BrainReceipt> activation,
    Func<string, string?> commandProfile,
    Action<string, string> captureSubject,
    Action<string> finishManualExperiment,
    Action wake)
{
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
            writer.AfterCommit(wake);
            return Promises(id).Single();
        });

    internal object[] RecordObligations(string runId, JsonElement obligations) => writer.Write(
        () =>
        {
            BrainReceipt source = activation(runId);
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
        catalog.Secrets.Reject(id);
        catalog.Secrets.Reject(promise.Objective);
        catalog.Secrets.Reject(promise.Criteria);
        catalog.Secrets.Reject(promise.DesiredOutcome ?? "");
        catalog.Secrets.Reject(promise.Intention ?? "");
        catalog.Secrets.Reject(promise.Prediction ?? "");
        catalog.Secrets.Reject(promise.EventId ?? promise.RunId ?? "");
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
        captureSubject(ReviewPrefix + id, source.RunId!);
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

    internal void SettlePromise(BrainReceipt pending, BrainDisposition disposition)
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

    internal void ConfirmDelivery(string id, BrainReceipt receipt, string state)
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
            finishManualExperiment(id);
            return Promises(id).Single();
        });

    internal void EvaluatePrediction(string id, string outcome)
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

    internal object Predict(ActivityCaller caller, PredictAction command)
    {
        string runId = caller.Run;
        JsonElement data = command.Proposal;
        if (data.TryGetProperty("target", out _))
            return Forecast(runId, null, command);
        Dictionary<string, JsonElement> proposal =
            JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(data)
            ?? throw new ApiError(422, "invalid_prediction");
        proposal["kind"] = JsonSerializer.SerializeToElement("expectation");
        return RecordObligations(runId, JsonSerializer.SerializeToElement(new[] { proposal }))[0];
    }

    // The bridge replies only after this transaction commits. The shell can then
    // proceed to the predicted effect, or stop when registration fails.
    internal object Forecast(string run, string? call, PredictAction command) => writer.Write(
        () =>
        {
            JsonElement data = command.Proposal;
            BrainReceipt source = activation(run);
            if (!IsOperatorEvent(source.EventId))
                throw Denied();
            string id = Fields.Key(Fields.Text(data, "id", 128));
            string? key = Fields.Text(data, "key", 128);
            if (key != null)
            {
                catalog.Secrets.Reject(Fields.Key(key));
                if (writer.Execution.Invocations.ReadForecast(run, key) != null)
                    throw new ApiError(409, "already_admitted");
            }
            BrainPromise promise = BrainPromise.Forecast(data, call, key);
            bool inserted = InsertPromise(source, id, promise);
            RecordIntention(id, promise, data, inserted);
            writer.Promise.ForecastLinks.InsertForecast(id, call);
            if (promise.Intention != null || promise.DesiredOutcome != null)
                return (object)new
                {
                    id,
                    callId = call,
                    key,
                    intention = promise.Intention,
                    prediction = promise.Prediction,
                    desiredOutcome = promise.DesiredOutcome,
                };
            return new { id, callId = call, key, prediction = promise.Prediction };
        });

    private void RecordIntention(string id, BrainPromise promise, JsonElement data, bool inserted)
    {
        string? digest = null;
        if (data.TryGetProperty("intendedCommand", out _))
        {
            string? command = Fields.Text(data, "intendedCommand", 4096);
            if (promise.Action is not { Target: "shell", CallId: null }
                || string.IsNullOrWhiteSpace(command) || command.Contains('\0'))
                throw new ApiError(422, "invalid_intended_command");
            catalog.Secrets.Reject(command);
            digest = CommandDigest(command);
        }
        if (!inserted)
        {
            if (writer.Promise.ForecastIntentions.GetDigestById(id) as string != digest)
                throw new ApiError(409, "idempotency_conflict");
        }
        else if (digest != null)
            writer.Promise.ForecastIntentions.InsertRecordIntention(id, digest);
    }

    // A presentation is evidence for a prediction, never permission to edit a document.
    private void CheckForecastProcedure(string run, BrainPromise.ProcedureReference procedure)
    {
        if (writer.Document.Documents.ReadCheckForecastProcedure(
                ProcedureMemory,
                procedure.Id,
                procedure.Revision,
                run,
                commandProfile(run) ?? "none") == null)
            throw new ApiError(409, "procedure_unavailable");
    }

    internal object ObserveEffect(ShellCaller caller, ReportEffect report) => writer.Write(
        () =>
        {
            (string run, string call) = caller;
            (string id, long code) = report;
            if (code is < 0 or > 255
                || writer.Promise.ForecastLinks.UpdateObserveEffect(id, call, run, code) != 1)
                throw new ApiError(409, "invalid_effect_report");
            return new { id, callId = call, exitCode = code };
        });

    internal void SelectForecastCall(string run, string call) =>
        writer.Promise.ForecastLinks.UpdateSelectForecastCall(run, call);
}
