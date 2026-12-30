using Orux.Core;

namespace Orux.Application.SessionCommands;

/// <summary>Selects the default session.</summary>
public sealed record SetDefaultCommand(string Owner, string? Workflow)
    : ICommand<string?>;

internal sealed class SetDefaultHandler(
    Catalog Catalog,
    ISessionStateStore sessionStore)
    : ISyncCommandHandler<SetDefaultCommand, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(SetDefaultCommand message, CancellationToken cancellation)
    {
        string? workflow = message.Workflow;
        if (workflow != null)
            Catalog.Version(workflow);
        sessionStore.SetDefault(message.Owner, workflow);
        return Result<string?>.Success(workflow);
    }
}
