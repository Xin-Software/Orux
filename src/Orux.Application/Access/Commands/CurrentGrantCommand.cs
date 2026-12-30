namespace Orux.Application.Access.Commands;

/// <summary>Requests the current grant operation.</summary>
public sealed record CurrentGrantCommand(string? Caller) : ICommand<object>;

internal sealed class CurrentGrantHandler(GrantAccessReader grantAccessReader,
    GrantAuthority grants)
    : ISyncCommandHandler<CurrentGrantCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(CurrentGrantCommand message, CancellationToken cancellation)
    {
        string? caller = message.Caller;
        Grant? current = caller == null ? null : grantAccessReader.ActiveGrant(caller);
        grants.Audit(caller, "token/current", caller);
        return Result<object>.Success(current ?? (object)new { id = "operator", canIssue = true });
    }
}
