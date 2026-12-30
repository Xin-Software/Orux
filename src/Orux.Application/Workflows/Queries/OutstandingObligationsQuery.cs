namespace Orux.Application.Workflows.Queries;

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
        return promiseReader.OutstandingObligations(message.Thread, message.Limit);
    }
}
