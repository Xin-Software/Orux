namespace Orux.Application.GrantCommands;

/// <summary>Requests the current grant operation.</summary>
public sealed record CurrentGrantCommand(string? Caller) : ICommand<object>;

internal sealed class CurrentGrantHandler(GrantAuthority grants)
    : ISyncCommandHandler<CurrentGrantCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(CurrentGrantCommand message, CancellationToken cancellation)
    {
        string? caller = message.Caller;
        Grant? current = caller == null ? null : grants.ActiveGrant(caller);
        grants.Audit(caller, "token/current", caller);
        return Result<object>.Success(current ?? (object)new { id = "operator", canIssue = true });
    }
}
