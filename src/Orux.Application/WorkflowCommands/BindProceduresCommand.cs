using static Orux.Application.WorkflowExecution.ProcedureAuthority;
using Orux.Core;

namespace Orux.Application.WorkflowCommands;

/// <summary>Requests the bind procedures operation.</summary>
public sealed record BindProceduresCommand(
    string Version,
    string? GrantId)
    : ICommand<object>;

internal sealed class BindProceduresHandler(
    IBrainStore brainStore,
    GrantAccessReader grantAccessReader,
    GrantAuthority Access)
    : ISyncCommandHandler<BindProceduresCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(BindProceduresCommand message, CancellationToken cancellation)
    {
        string version = message.Version;
        string? grantId = message.GrantId;
        BrainConfig config = brainStore.RequireBrain();
        if (version != config.Active.Version)
            throw new ApiError(409, "brain_changed");
        if (grantId != null && !grantAccessReader.ActiveGrant(grantId).Scopes.Any(
            scope => scope.Operation is ReviseOperation or CreateOperation))
            throw new ApiError(403, "forbidden");
        brainStore.Save(
            config with
            {
                Procedures = grantId == null ? null : new ProcedureBinding(version, grantId),
            });
        Access.Audit(null, "brain/authority", grantId);
        return Result<object>.Success(new { version, grantId });
    }
}
