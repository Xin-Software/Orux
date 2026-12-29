namespace Orux.Application.RunQueries;

internal sealed record IsCancellingQuery(string Run)
    : IQuery<bool>;

internal sealed class IsCancellingHandler(
    IExecutionReader executionReader)
    : ISyncQueryHandler<IsCancellingQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(IsCancellingQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<bool>.Success(executionReader.GetStateById(run) ==
            "cancelling");
    }
}
