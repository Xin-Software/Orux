using static Orux.Application.ToolExecution.ToolOperations;
using System.Text.Json;
using Orux.Core;
using static Orux.Application.Brain.BrainInbox;
using static Orux.Application.Recall.CueIndex;

namespace Orux.Application.Commitments;

internal sealed class CommitmentPlanning(
    IPromiseStore promiseData,
    IDocumentReader documentData,
    Catalog catalog,
    BrainProfiles profiles,
    SubjectCapture subjectCapture)
{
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
        bool inserted = promiseData.Insert(source, id, proposal);
        if (inserted && promise.Procedure is { } procedure)
            CheckForecastProcedure(source.RunId!, procedure);
        subjectCapture.CaptureSubject(ReviewPrefix + id, source.RunId!);
        return inserted;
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
            if (promiseData.GetDigestById(id) != digest)
                throw new ApiError(409, "idempotency_conflict");
        }
        else if (digest != null)
            promiseData.RecordIntention(id, digest);
    }

    // A presentation is evidence for a prediction, never permission to edit a document.
    private void CheckForecastProcedure(string run, BrainPromise.ProcedureReference procedure)
    {
        if (!documentData.HasProcedureEvidence(
                ProcedureMemory,
                procedure.Id,
                procedure.Revision,
                run,
                profiles.CommandProfile(run) ?? "none"))
            throw new ApiError(409, "procedure_unavailable");
    }

    internal void SelectForecastCall(string run, string call) =>
        promiseData.SelectForecastCall(run, call);
}
