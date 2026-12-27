using Orux.Core;

namespace Orux.Application.SessionCommands;

internal sealed record SelectEnvironmentCommand(string Run) : ICommand<EnvironmentAccess>;

internal sealed class SelectEnvironmentHandler(LedgerToolOperations tools)
    : ISyncCommandHandler<SelectEnvironmentCommand, EnvironmentAccess>
{
    /// <inheritdoc />
    public Result<EnvironmentAccess> Handle(
        SelectEnvironmentCommand message,
        CancellationToken cancellation) =>
        Result<EnvironmentAccess>.Success(tools.ResolveEnvironment(message.Run, record: true));
}
