using Orux.Core;

namespace Orux.Application.SessionCommands;

internal sealed record SetDefaultCommand(string Owner, string? Workflow)
    : ICommand<string?>;

internal sealed class SetDefaultHandler(
    Catalog Catalog,
    SessionTables sessionTables)
    : ICommandHandler<SetDefaultCommand, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(SetDefaultCommand message, CancellationToken cancellation)
    {
        string? workflow = message.Workflow;
        if (workflow != null)
            Catalog.Version(workflow);
        sessionTables.Preferences.InsertSetDefault(message.Owner, workflow);
        return Result<string?>.Success(workflow);
    }
}
