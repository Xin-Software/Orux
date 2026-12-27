namespace Orux.Application.GrantCommands;

/// <summary>Requests the list grants operation.</summary>
public sealed record ListGrantsCommand(string? Caller) : ICommand<List<Grant>>;

internal sealed class ListGrantsHandler(GrantTables grantTables, GrantAuthority grants)
    : ICommandHandler<ListGrantsCommand, List<Grant>>
{
    /// <inheritdoc />
    public Result<List<Grant>> Handle(ListGrantsCommand message, CancellationToken cancellation)
    {
        if (message.Caller != null)
            grants.ActiveGrant(message.Caller);
        grants.Audit(message.Caller, "token/list", null);
        return Result<List<Grant>>.Success(grantTables.BearerGrants.ManageGrantId(message.Caller)
            .Select(GrantStore.ReadGrant).ToList());
    }
}
