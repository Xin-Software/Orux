namespace Orux.Application.ResourceQueries;

/// <summary>Checks whether the interaction has a response.</summary>
public sealed record ResolvedQuery(string Owner, string Run)
    : IQuery<List<object>>;

internal sealed class ResolvedHandler(
    IRunReader runs,
    IExecutionReader executionReader)
    : ISyncQueryHandler<ResolvedQuery, List<object>>
{
    /// <inheritdoc />
    public Result<List<object>> Handle(ResolvedQuery message, CancellationToken cancellation)
    {
        runs.RequireRun(message.Owner, message.Run);
        return Result<List<object>>.Success(executionReader.Resolved(message.Run)
            .Select(r => (object)new { type = r.Type, id = r.Id, revision = r.Revision })
                .ToList());
    }
}
