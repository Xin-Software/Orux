using static Orux.Application.Ledger.GrantAuthority;
using Orux.Core;

namespace Orux.Application.GrantCommands;

/// <summary>Requests the create grant operation.</summary>
public sealed record CreateGrantCommand(string? Caller, Grant Requested)
    : ICommand<object>;

internal sealed class CreateGrantHandler(
    CommandGrants commandGrants,
    IBrainStore brainStore,
    IGrantStore grantStore,
    GrantAccessReader grantAccessReader,
    GrantAuthority ledger)
    : ISyncCommandHandler<CreateGrantCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(CreateGrantCommand message, CancellationToken cancellation)
    {
        Grant requested = message.Requested;
        if (requested.ExpiresAt <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            throw new ApiError(422, "invalid_expiry");
        Grant grant = message.Caller == null
            ? requested with { Depth = 1 }
            : InheritGrant(requested, grantAccessReader.ActiveGrant(message.Caller));
        if (grant.BrainVersion != null)
            ledger.CheckBrainRevision(grant, brainStore.RequireBrain());
        string? token = ledger.StoreGrant(grant);
        if (grant.ApproveCustomBrain)
            grantStore.ApproveCustomBrain(grant.Id);
        if (grant.Command != null)
            commandGrants.BindCommand(grant.Id, grant.Command);
        return Result<object>.Success(new { token, grant });
    }
}
