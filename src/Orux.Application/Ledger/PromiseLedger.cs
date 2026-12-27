using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.BrainInbox;
using static Orux.Application.Ledger.MemoryRecallIndex;
using static Orux.Application.Ledger.LedgerRunLifecycle;
using static Orux.Application.Ledger.LedgerToolOperations;

namespace Orux.Application.Ledger;

/// <summary>Provides promise ledger operations.</summary>
public sealed class PromiseLedger
{
    private readonly LedgerSession writer;
    private readonly Catalog catalog;
    private readonly BrainProfiles profiles;
    private readonly ConversationAttention attention;

    internal PromiseLedger(
        LedgerSession writer,
        Catalog catalog,
        BrainProfiles profiles,
        ConversationAttention attention)
    {
        this.writer = writer;
        this.catalog = catalog;
        this.profiles = profiles;
        this.attention = attention;
    }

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

    /// <summary>Returns the review details.</summary>
    public object? ReviewDetails(string id) =>
        IsReview(id) ? writer.Queries.Get<PromisesQuery, object[]>(
            new PromisesQuery(ReviewId(id), Offset: 0, Limit: 100)).Value.Single() : null;

    internal void EvaluatePrediction(string id, string outcome)
    {
        if (outcome is not ("confirmed" or "contradicted"))
            throw new ApiError(422, "invalid_evaluation");
        if (writer.Promise.BrainPromises.UpdateEvaluatePrediction(outcome, Now(), id) == 0)
            throw new ApiError(409, "prediction_unresolved_or_closed");
    }

    /// <summary>Records a prediction.</summary>
    public object Predict(ActivityCaller caller, PredictAction command)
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
