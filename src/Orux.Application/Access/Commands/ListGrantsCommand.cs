namespace Orux.Application.Access.Commands;

/// <summary>Requests the list grants operation.</summary>
public sealed record ListGrantsCommand(string? Caller) : ICommand<List<Grant>>;

internal sealed class ListGrantsHandler(IGrantStore grantStore, GrantAccessReader grantAccessReader,
    GrantAuthority grants)
    : ISyncCommandHandler<ListGrantsCommand, List<Grant>>
{
    /// <inheritdoc />
    public Result<List<Grant>> Handle(ListGrantsCommand message, CancellationToken cancellation)
    {
        if (message.Caller != null)
            grantAccessReader.ActiveGrant(message.Caller);
        grants.Audit(message.Caller, "token/list", null);
        return Result<List<Grant>>.Success(grantStore.ListVisible(message.Caller)
            .ToList());
    }
}
