using Orux.Application;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.MemoryRecallIndex;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;
using static Orux.Persistence.Sqlite.SqliteToolOperations;

namespace Orux.Persistence.Sqlite;

internal sealed class PromiseLedger(
    SqliteWriteContext writer,
    Catalog catalog,
    BrainProfiles profiles,
    ConversationAttention attention)
{
    internal Orux.Application.IQueryBus Queries => writer.Queries;

    internal bool InsertPromise(BrainReceipt source, string id, BrainPromise promise)
    {
        string proposal = JsonSerializer.Serialize(promise, JsonSerializerOptions.Web);
        catalog.Secrets.Reject(id);
        catalog.Secrets.Reject(promise.Objective);
        catalog.Secrets.Reject(promise.Criteria);
        catalog.Secrets.Reject(promise.DesiredOutcome ?? "");
        catalog.Secrets.Reject(promise.Intention ?? "");
        catalog.Secrets.Reject(promise.Prediction ?? "");
        catalog.Secrets.Reject(promise.EventId ?? promise.RunId ?? "");
        bool inserted = writer.Promise.Insert(source, id, proposal);
        if (inserted && promise.Procedure is { } procedure)
            CheckForecastProcedure(source.RunId!, procedure);
        attention.CaptureSubject(ReviewPrefix + id, source.RunId!);
        return inserted;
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
        IsReview(id) ? writer.Queries.Get<PromisesQuery, object[]>(
            new PromisesQuery(ReviewId(id), Offset: 0, Limit: 100)).Value.Single() : null;

    internal void EvaluatePrediction(string id, string outcome)
    {
        if (outcome is not ("confirmed" or "contradicted"))
            throw new ApiError(422, "invalid_evaluation");
        if (writer.Promise.BrainPromises.UpdateEvaluatePrediction(outcome, Now(), id) == 0)
            throw new ApiError(409, "prediction_unresolved_or_closed");
    }

    internal object Predict(ActivityCaller caller, PredictAction command)
    {
        string runId = caller.Run;
        JsonElement data = command.Proposal;
        if (data.TryGetProperty("target", out _))
            return writer.Commands.Send<ForecastCommand, object>(
                new ForecastCommand(runId, null, command)).Value;
        Dictionary<string, JsonElement> proposal =
            JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(data)
            ?? throw new ApiError(422, "invalid_prediction");
        proposal["kind"] = JsonSerializer.SerializeToElement("expectation");
        return writer.Commands.Send<RecordObligationsCommand, object[]>(
            new RecordObligationsCommand(
                runId,
                JsonSerializer.SerializeToElement(new[] { proposal }))).Value[0];
    }

    internal void RecordIntention(string id, BrainPromise promise, JsonElement data, bool inserted)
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
                profiles.CommandProfile(run) ?? "none") == null)
            throw new ApiError(409, "procedure_unavailable");
    }

    internal void SelectForecastCall(string run, string call) =>
        writer.Promise.ForecastLinks.UpdateSelectForecastCall(run, call);
}

internal sealed record RecordPromiseCommand(
    string Id,
    BrainPromise Promise,
    string? SourceEventId)
    : ICommand<object>;

internal sealed class RecordPromiseHandler(
    SqliteWriteContext writer,
    SqliteRunLifecycle runs,
    PromiseLedger ledger)
    : CommandHandler<RecordPromiseCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(RecordPromiseCommand message)
    {
        string id = message.Id;
        BrainReceipt source =
            writer.Brain.BrainInbox.RecordPromise(Fields.Key(message.SourceEventId ?? id))
                .Select(Receipt).SingleOrDefault()
                ?? throw new ApiError(404, "unknown_source");
        ledger.InsertPromise(source, id, message.Promise);
        writer.AfterCommit(runs.Wake);
        return writer.Queries.Get<PromisesQuery, object[]>(
            new PromisesQuery(id, Offset: 0, Limit: 100)).Value.Single();
    }
}

internal sealed record RecordObligationsCommand(
    string RunId,
    JsonElement Obligations)
    : ICommand<object[]>;

internal sealed class RecordObligationsHandler(
    ActivationContext brain,
    PromiseLedger ledger)
    : CommandHandler<RecordObligationsCommand, object[]>
{
    /// <inheritdoc />
    protected override object[] Execute(RecordObligationsCommand message)
    {
        BrainReceipt source =
            brain.Queries.Get<
                ActivationQuery,
                (BrainReceipt Item, BrainSettings Settings, bool External)>(
                    new ActivationQuery(message.RunId)).Value.Item;
        if (!IsOperatorEvent(source.EventId))
            throw new ApiError(403, "forbidden");
        Obligation[] records = Obligation.Read(message.Obligations);
        foreach (Obligation record in records)
            ledger.InsertPromise(source, record.Id, record.Proposal);
        return records.Select(record => ledger.Queries.Get<PromisesQuery, object[]>(
            new PromisesQuery(record.Id, Offset: 0, Limit: 100)).Value.Single()).ToArray();
    }
}

internal sealed record PromisesQuery(string? Id, long Offset, int Limit)
    : IQuery<object[]>;

internal sealed class PromisesHandler(SqliteWriteContext writer)
    : QueryHandler<PromisesQuery, object[]>
{
    /// <inheritdoc />
    protected override object[] Execute(PromisesQuery message)
    {
        lock (writer.Sync)
            return writer.Promise.BrainPromises.Promises(
                       ReviewPrefix,
                       message.Id,
                       message.Offset,
                       ReconsiderPrefix,
                       message.Limit).Select(row => (object)new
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
}

internal sealed record EvaluatePromiseCommand(string Id, string Outcome)
    : ICommand<object>;

internal sealed class EvaluatePromiseHandler(
    ExperimentReviews learning,
    PromiseLedger ledger)
    : CommandHandler<EvaluatePromiseCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(EvaluatePromiseCommand message)
    {
        string id = message.Id;
        ledger.EvaluatePrediction(id, message.Outcome);
        learning.FinishManualExperiment(id);
        return ledger.Queries.Get<PromisesQuery, object[]>(
            new PromisesQuery(id, Offset: 0, Limit: 100)).Value.Single();
    }
}

internal sealed record ReleasePromiseCommand(string Id)
    : ICommand<object>;

internal sealed class ReleasePromiseHandler(
    SqliteWriteContext writer)
    : CommandHandler<ReleasePromiseCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(ReleasePromiseCommand message)
    {
        string id = message.Id;
        if (writer.Promise.BrainPromises.UpdateReleasePromise(
                Now(),
                id,
                ReviewPrefix + id,
                ReconsiderPrefix + id) == 0)
            throw new ApiError(409, "promise_conflict");
        writer.Brain.BrainInbox.UpdateReleasePromise(ReviewPrefix + id, ReconsiderPrefix + id);
        return writer.Queries.Get<PromisesQuery, object[]>(
            new PromisesQuery(id, Offset: 0, Limit: 100)).Value.Single();
    }
}

internal sealed record ForecastCommand(
    string Run,
    string? Call,
    PredictAction Command)
    : ICommand<object>;

internal sealed class ForecastHandler(
    Catalog catalog,
    SqliteWriteContext writer,
    PromiseLedger ledger)
    : CommandHandler<ForecastCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(ForecastCommand message)
    {
        string? call = message.Call;
        JsonElement data = message.Command.Proposal;
        BrainReceipt source =
            writer.Queries.Get<
                ActivationQuery,
                (BrainReceipt Item, BrainSettings Settings, bool External)>(
                    new ActivationQuery(message.Run)).Value.Item;
        if (!IsOperatorEvent(source.EventId))
            throw Denied();
        string id = Fields.Key(Fields.Text(data, "id", 128));
        string? key = Fields.Text(data, "key", 128);
        if (key != null)
        {
            catalog.Secrets.Reject(Fields.Key(key));
            if (writer.Execution.Invocations.ReadForecast(message.Run, key) != null)
                throw new ApiError(409, "already_admitted");
        }
        BrainPromise promise = BrainPromise.Forecast(data, call, key);
        bool inserted = ledger.InsertPromise(source, id, promise);
        ledger.RecordIntention(id, promise, data, inserted);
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
    }
}

internal sealed record ObserveEffectCommand(
    ShellCaller Caller,
    ReportEffect Report)
    : ICommand<object>;

internal sealed class ObserveEffectHandler(SqliteWriteContext writer)
    : CommandHandler<ObserveEffectCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(ObserveEffectCommand message)
    {
        (string run, string call) = message.Caller;
        (string id, long code) = message.Report;
        if (code is < 0 or > 255
            || writer.Promise.ForecastLinks.UpdateObserveEffect(id, call, run, code) != 1)
            throw new ApiError(409, "invalid_effect_report");
        return new { id, callId = call, exitCode = code };
    }
}
