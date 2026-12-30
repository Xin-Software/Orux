using Orux.Core;
namespace Orux.Application.ConversationQueries;

/// <summary>Reads history.</summary>
public sealed record HistoryQuery(string Owner, string Workflow, int Limit) : IQuery<object>;

internal sealed class HistoryHandler(HistoryReader reader)
    : ISyncQueryHandler<HistoryQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(
        HistoryQuery request,
        CancellationToken cancellation) =>
        Result<object>.Success(reader.Read(request));
}

internal sealed class HistoryReader(
    IExecutionReader executionReader, Catalog Catalog)
{
    internal object Read(HistoryQuery request) =>
        ReadHistory(request.Owner, request.Workflow, request.Limit);

    private object ReadHistory(string owner, string workflow, int limit)
    {
        Catalog.Version(workflow);
        if (limit is < 1 or > 32)
            throw new ApiError(422, "history_limit");
        return executionReader.History(owner, workflow, limit)
            .Select(r => new { runId = r.Id, state = r.State }).ToList();
    }
}
