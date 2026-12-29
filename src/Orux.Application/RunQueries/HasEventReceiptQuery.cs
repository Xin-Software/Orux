namespace Orux.Application.RunQueries;

internal sealed record HasEventReceiptQuery(string Run)
    : IQuery<bool>;

internal sealed class HasEventReceiptHandler(
    IExecutionReader executionReader)
    : ISyncQueryHandler<HasEventReceiptQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasEventReceiptQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<bool>.Success(executionReader.GetEventByRun(run) != null);
    }
}
