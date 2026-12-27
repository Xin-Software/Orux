using static Orux.Application.Ledger.GrantAuthority;
using Orux.Core;

namespace Orux.Application.GrantCommands;

/// <summary>Requests the create grant operation.</summary>
public sealed record CreateGrantCommand(string? Caller, Grant Requested)
    : ICommand<object>;

internal sealed class CreateGrantHandler(
    BrainStore brainStore,
    GrantTables grantTables,
    GrantAuthority ledger)
    : ICommandHandler<CreateGrantCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(CreateGrantCommand message, CancellationToken cancellation)
    {
        Grant requested = message.Requested;
        if (requested.ExpiresAt <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            throw new ApiError(422, "invalid_expiry");
        Grant grant = message.Caller == null
            ? requested with { Depth = 1 }
            : InheritGrant(requested, ledger.ActiveGrant(message.Caller));
        if (grant.BrainVersion != null)
            ledger.CheckBrainRevision(grant, brainStore.RequireBrain());
        string? token = ledger.StoreGrant(grant);
        if (grant.ApproveCustomBrain)
            grantTables.CustomBrainGrants.InsertCreateGrant(grant.Id);
        if (grant.Command != null)
            ledger.Tools.BindCommand(grant.Id, grant.Command);
        return Result<object>.Success(new { token, grant });
    }
}
