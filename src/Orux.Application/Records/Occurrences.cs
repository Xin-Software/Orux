using System.Text.Json;

namespace Orux.Application.Records;

internal sealed partial class ExecutionRecords
{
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
