using static Orux.Persistence.Sqlite.SqliteExecutionRecords;
using Orux.Application;
using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteExecutionRecords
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
            writer.Execution.ActivityOccurrences.SetBinding(
                run,
                visit,
                payload.GetRawText());
        if (type == "block.routed" && payload.TryGetProperty("exit", out JsonElement outcome))
            writer.Execution.ActivityOccurrences.AddOutcome(
                run,
                visit,
                outcome.GetString());
        if (type is "operation.cancellation_settled" or "cancellation.requested")
            writer.Execution.ActivityOccurrences.SetProvenanceField(
                run,
                visit,
                type == "cancellation.requested"
                    ? "$.cancellationRequest"
                    : "$.cancellationSettlement",
                payload.GetRawText());
        if (type == "operation.continuation")
            writer.Execution.ActivityOccurrences.SetContinuation(
                run,
                visit,
                payload.GetRawText());
        if (type == "operation.recovering")
            writer.Execution.ActivityOccurrences.SetBehavior(
                run,
                visit,
                payload.GetRawText());
        if (type == "operation.unsuccessful_inputs")
            writer.Execution.ActivityOccurrences.UpdateRecordOccurrenceSemantics(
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
        OperationalOrigin origin) => _ = writer.Commands.Send<RecordOperationalResultCommand, int>(
            new RecordOperationalResultCommand(run, visit, resultCase, produced, origin)).Value;

    internal static ActivityOccurrence ReadOccurrence(
        ActivityOccurrencesMap.OccurrenceRow r) => new(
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
        writer.Queries.Get<OccurrencesQuery, RecordPage<ActivityOccurrence>>(
            new OccurrencesQuery(owner, run, after, limit)).Value;

    internal RecordPage<ActivityOccurrence> ReadOccurrences(
        string owner,
        string run,
        string? after = null,
        int limit = 50)
    {
        if (limit is < 1 or > 100 || after?.Length > 128)
            throw new ApiError(
                422,
                "invalid_record_page");
        lock (writer.Sync)
        {
            Runs.Get(owner, run);
            long cursor = after == null ? 0L : Convert.ToInt64(
                writer.Execution.ActivityOccurrences.ReadOccurrences(run, after)
                ?? throw new ApiError(422, "invalid_record_cursor"));
            List<ActivityOccurrence> rows = writer.Execution.ActivityOccurrences.Occurrences(
                                run,
                                cursor,
                                limit + 1).Select(ReadOccurrence).ToList();
            return new(rows.Take(limit).ToArray(), rows.Count > limit ? rows[limit - 1].Id : null);
        }
    }

    /// <summary>Gets a single activity occurrence visible to the run owner.</summary>
    public ActivityOccurrence Occurrence(string owner, string run, string id) =>
        writer.Queries.Get<OccurrenceQuery, ActivityOccurrence>(
            new OccurrenceQuery(owner, run, id)).Value;
}

internal sealed record RecordOperationalResultCommand(
    string Run,
    string Visit,
    UnsuccessfulCase ResultCase,
    bool Produced,
    OperationalOrigin Origin)
    : ICommand<int>;

internal sealed class RecordOperationalResultHandler(
    Catalog Catalog,
    SqliteWriteContext writer)
    : CommandHandler<RecordOperationalResultCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(RecordOperationalResultCommand message)
    {
        string kind = message.ResultCase switch
        {
            UnsuccessfulCase.Failure => "failure",
            UnsuccessfulCase.Cancelled => "cancelled",
            _ => throw new ArgumentOutOfRangeException(nameof(message.ResultCase))
        };
        string payload = JsonSerializer.Serialize(
            Catalog.Secrets.Redact(
                JsonSerializer.SerializeToElement(
                    new OriginObservation(message.Origin),
                    JsonSerializerOptions.Web)),
            JsonSerializerOptions.Web);
        int changed = writer.Execution.ActivityOccurrences.UpdateRecordOperationalResult(
                      message.Run,
                      message.Visit,
                      kind,
                      message.Produced ? "produced" : "propagated",
                      payload);
        if (changed > 0)
            writer.Changed(message.Run);
        return changed;
    }
}

internal sealed record OccurrenceQuery(
    string Owner,
    string Run,
    string Id)
    : IQuery<ActivityOccurrence>;

internal sealed class OccurrenceHandler(
    SqliteWriteContext writer,
    SqliteExecutionRecords ledger)
    : QueryHandler<OccurrenceQuery, ActivityOccurrence>
{
    /// <inheritdoc />
    protected override ActivityOccurrence Execute(OccurrenceQuery message)
    {
        lock (writer.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return writer.Execution.ActivityOccurrences.Occurrence(message.Run, message.Id)
                .Select(ReadOccurrence).SingleOrDefault()
                    ?? throw new ApiError(404, "unknown_occurrence");
        }
    }
}

internal sealed record OccurrencesQuery(
    string Owner,
    string Run,
    string? After = null,
    int Limit = 50) : IQuery<RecordPage<ActivityOccurrence>>;

internal sealed class OccurrencesHandler(
    SqliteExecutionRecords ledger) : QueryHandler<OccurrencesQuery, RecordPage<ActivityOccurrence>>
{
    /// <inheritdoc />
    protected override RecordPage<ActivityOccurrence> Execute(OccurrencesQuery request) =>
        ledger.ReadOccurrences(request.Owner, request.Run, request.After, request.Limit);
}
