namespace Orux.Application.ToolQueries;

internal sealed record CanConnectQuery(string Run)
    : IQuery<bool>;

internal sealed class CanConnectHandler(
    IBrainReader brain)
    : ISyncQueryHandler<CanConnectQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(CanConnectQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<bool>.Success(brain.ReadCommandProfile(run) != null);
    }
}
