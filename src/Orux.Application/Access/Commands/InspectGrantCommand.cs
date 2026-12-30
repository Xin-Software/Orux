namespace Orux.Application.Access.Commands;

/// <summary>Requests the inspect grant operation.</summary>
public sealed record InspectGrantCommand(string? Caller, string? Target) : ICommand<Grant>;

internal sealed class InspectGrantHandler(GrantAuthority grants)
    : ISyncCommandHandler<InspectGrantCommand, Grant>
{
    /// <inheritdoc />
    public Result<Grant> Handle(InspectGrantCommand message, CancellationToken cancellation)
    {
        Grant visible = grants.VisibleGrant(message.Caller, message.Target);
        grants.Audit(message.Caller, "token/inspect", visible.Id);
        return Result<Grant>.Success(visible);
    }
}
