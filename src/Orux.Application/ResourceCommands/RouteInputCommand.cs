using Orux.Core;

namespace Orux.Application.ResourceCommands;

internal sealed record RouteInputCommand(
    string Run,
    string Source,
    string Target,
    string Value,
    string[]? Grants,
    bool PersistValue)
    : ICommand<int>;

internal sealed class RouteInputHandler(
    IExecutionStore executionStore,
    Catalog Catalog,
    ResourceGrants resourceGrants)
    : ISyncCommandHandler<RouteInputCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RouteInputCommand message, CancellationToken cancellation)
    {
        resourceGrants.RouteGrants(message.Run, message.Source, message.Target, message.Grants);
        if (!message.PersistValue)
            return Result<int>.Success(0);
        return Result<int>.Success(executionStore.PutBlockValue(
                   message.Run,
                   "input." + message.Target,
                   Catalog.Secrets.Redact(message.Value)));
    }
}
