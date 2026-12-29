namespace Orux.Application.WorkflowQueries;

/// <summary>Requests outstanding obligations data.</summary>
public sealed record OutstandingObligationsQuery(
    string? Thread,
    int Limit)
    : IQuery<object>;

internal sealed class OutstandingObligationsHandler(OutstandingObligationsReader reader)
    : ISyncQueryHandler<OutstandingObligationsQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(
        OutstandingObligationsQuery message,
        CancellationToken cancellation) =>
        Result<object>.Success(reader.Read(message));
}

internal sealed class OutstandingObligationsReader(
    IPromiseReader promiseReader)
{
    internal object Read(OutstandingObligationsQuery message)
    {
        return promiseReader.OutstandingObligations(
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
            }).ToList();
    }
}
