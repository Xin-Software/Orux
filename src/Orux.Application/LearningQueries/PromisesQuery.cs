using System.Text.Json;
using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.LearningQueries;

/// <summary>Requests promises data.</summary>
public sealed record PromisesQuery(string? Id, long Offset, int Limit)
    : IQuery<object[]>;

internal sealed class PromisesHandler(
    PromisesReader reader) : ISyncQueryHandler<PromisesQuery, object[]>
{
    /// <inheritdoc />
    public Result<object[]> Handle(PromisesQuery query, CancellationToken cancellation) =>
        Result<object[]>.Success(reader.Read(query));
}

internal sealed class PromisesReader(IPromiseReader promiseReader,
    ILedgerReader ledgerReader)
{
    internal object[] Read(PromisesQuery message)
    {
        lock (ledgerReader.Sync)
            return promiseReader.Promises(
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
