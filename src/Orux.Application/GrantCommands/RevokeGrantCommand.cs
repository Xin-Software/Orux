namespace Orux.Application.GrantCommands;

/// <summary>Requests the revoke grant operation.</summary>
public sealed record RevokeGrantCommand(string? Caller, string? Target) : ICommand<Grant>;

internal sealed class RevokeGrantHandler(GrantTables grantTables, GrantAuthority grants)
    : ICommandHandler<RevokeGrantCommand, Grant>
{
    /// <inheritdoc />
    public Result<Grant> Handle(RevokeGrantCommand message, CancellationToken cancellation)
    {
        Grant visible = grants.VisibleGrant(message.Caller, message.Target);
        grantTables.BearerGrants.UpdateManageGrant(visible.Id);
        grants.Audit(message.Caller, "token/revoke", visible.Id);
        return Result<Grant>.Success(visible with { Revoked = true });
    }
}
