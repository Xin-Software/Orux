namespace Orux.Application.Runs.Queries;

internal sealed record HasEventReceiptQuery(string Run)
    : IQuery<bool>;

internal sealed class HasEventReceiptHandler(
    IExternalOperationReader externalData)
    : ISyncQueryHandler<HasEventReceiptQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasEventReceiptQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<bool>.Success(externalData.GetEventByRun(run) != null);
    }
}
