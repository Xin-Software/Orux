using System.Text.Json;
using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record ReadInvocationsQuery(
    string Parent,
    string? Visit,
    string? Bookmark,
    long? After,
    int? Limit)
    : IQuery<List<Invocation>>;

internal sealed class ReadInvocationsHandler(
    ReadInvocationsReader reader) : IQueryHandler<ReadInvocationsQuery, List<Invocation>>
{
    /// <inheritdoc />
    public Result<List<Invocation>> Handle(
        ReadInvocationsQuery query,
        CancellationToken cancellation) =>
        Result<List<Invocation>>.Success(reader.Read(query));
}

internal sealed class ReadInvocationsReader(ExecutionTables executionTables,
    LedgerStorage writer)
{
    internal List<Invocation> Read(ReadInvocationsQuery message)
    {
        lock (writer.Sync)
            return executionTables.Invocations
                .ReadInvocationsPage(
                    message.Parent,
                    message.Visit,
                    message.Bookmark,
                    message.After,
                    message.Limit)
                .Select(r => new Invocation(
                    r.Parent,
                    r.Root,
                    r.Child,
                    r.Visit,
                    r.CallKey,
                    r.Binding,
                    r.State,
                    r.Result)
                {
                    InvalidOutput = r.InvalidOutput,
                    Outcome = r.Outcome,
                    Operational = r.Operation is null
                    ? (OperationalValue<JsonElement>?)null
                    : JsonSerializer.Deserialize<OperationalValue<JsonElement>>(
                        r.Operation!,
                        WorkflowDesign.Json),
                }).ToList();
    }
}
