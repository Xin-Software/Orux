using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerExecutionRecords
{
    internal void RecordOccurrenceSemantics(string run, string visit, string type, object data)
    {
        JsonElement payload = JsonSerializer.SerializeToElement(
            Catalog.Secrets.Redact(
                JsonSerializer.SerializeToElement(
                    data,
                    JsonSerializerOptions.Web)),
            JsonSerializerOptions.Web);
        if (type == "inference.bound")
            executionData.SetBinding(
                run,
                visit,
                payload.GetRawText());
        if (type == "block.routed" && payload.TryGetProperty("exit", out JsonElement outcome))
            executionData.AddOutcome(
                run,
                visit,
                outcome.GetString());
        if (type is "operation.cancellation_settled" or "cancellation.requested")
            executionData.SetProvenanceField(
                run,
                visit,
                type == "cancellation.requested"
                    ? "$.cancellationRequest"
                    : "$.cancellationSettlement",
                payload.GetRawText());
        if (type == "operation.continuation")
            executionData.SetContinuation(
                run,
                visit,
                payload.GetRawText());
        if (type == "operation.recovering")
            executionData.SetBehavior(
                run,
                visit,
                payload.GetRawText());
        if (type == "operation.unsuccessful_inputs")
            executionData.RecordSemantics(
                run,
                visit,
                payload.GetRawText());
    }

    /// <summary>Records the unsuccessful outcome and origin for an activity occurrence.</summary>
    public void RecordOperationalResult(
        string run,
        string visit,
        UnsuccessfulCase resultCase,
        bool produced,
        OperationalOrigin origin) => _ = commands.Send<RecordOperationalResultCommand, int>(
            new RecordOperationalResultCommand(run, visit, resultCase, produced, origin)).Require();

    internal static ActivityOccurrence ReadOccurrence(
        OccurrenceProjection r) => new(
            r.Visit,
            r.Run,
            r.Block,
            r.Title,
            r.Number,
            r.Status,
            r.ResultCase,
            r.Behavior,
            JsonSerializer.Deserialize<string[]>(r.Outcomes)!,
            r.Started,
            r.Updated,
            r.Completed,
            r.Duration,
            r.Activations,
            r.Provenance is null ? null : JsonSerializer.Deserialize<OccurrenceProvenance>(
                r.Provenance!,
                JsonSerializerOptions.Web),
            JsonSerializer.Deserialize<BackgroundPhases>(
                r.Phases,
                JsonSerializerOptions.Web)!,
            r.Binding is null ? null : JsonSerializer.Deserialize<EffectiveModelBinding>(
                r.Binding!,
                JsonSerializerOptions.Web));

    /// <summary>Returns a page of occurrence records visible to the run owner.</summary>
    public RecordPage<ActivityOccurrence> Occurrences(
        string owner,
        string run,
        string? after = null,
        int limit = 50) =>
        queries.Get<OccurrencesQuery, RecordPage<ActivityOccurrence>>(
            new OccurrencesQuery(owner, run, after, limit)).Require();

    /// <summary>Gets a single activity occurrence visible to the run owner.</summary>
    public ActivityOccurrence Occurrence(string owner, string run, string id) =>
        queries.Get<OccurrenceQuery, ActivityOccurrence>(
            new OccurrenceQuery(owner, run, id)).Require();
}
