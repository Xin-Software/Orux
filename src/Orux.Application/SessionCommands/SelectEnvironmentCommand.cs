using Orux.Core;

namespace Orux.Application.SessionCommands;

internal sealed record SelectEnvironmentCommand(string Run) : ICommand<EnvironmentAccess>;

internal sealed class SelectEnvironmentHandler(EnvironmentSelection environmentSelection)
    : ISyncCommandHandler<SelectEnvironmentCommand, EnvironmentAccess>
{
    /// <inheritdoc />
    public Result<EnvironmentAccess> Handle(
        SelectEnvironmentCommand message,
        CancellationToken cancellation) =>
        Result<EnvironmentAccess>.Success(
            environmentSelection.ResolveEnvironment(message.Run, record: true));
}
