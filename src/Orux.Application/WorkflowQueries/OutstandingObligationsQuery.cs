namespace Orux.Application.WorkflowQueries;

/// <summary>Requests outstanding obligations data.</summary>
public sealed record OutstandingObligationsQuery(
    string? Thread,
    int Limit)
    : IQuery<object>;

internal sealed class OutstandingObligationsHandler(
    PromiseTables promiseTables,
    LedgerStorage writer)
    : IQueryHandler<OutstandingObligationsQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(
        OutstandingObligationsQuery message,
        CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<object>.Success(promiseTables.BrainPromises.OutstandingObligations(
                message.Thread,
                message.Limit)
                .Select(row => new
                {
                    id = row.Id,
                    objective = row.Objective,
                    reviewAt = row.ReviewAt,
                    kind = row.Kind,
                    conversationId = row.Thread,
                    sourceEventId = row.Event,
                    contextId = row.Focus,
                }).ToList());
    }
}
