using static Orux.Application.WorkflowExecution.ProcedureAuthority;
using Orux.Core;

namespace Orux.Application.WorkflowCommands;

/// <summary>Requests the prepare procedure operation.</summary>
public sealed record PrepareProcedureCommand(
    string Run,
    string Id,
    string Grant,
    string Proposal,
    string Decision)
    : ICommand<bool>;

internal sealed class PrepareProcedureHandler(
    IWorkflowStore workflowStore,
    ProcedureAuthority ledger)
    : ISyncCommandHandler<PrepareProcedureCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(PrepareProcedureCommand message, CancellationToken cancellation)
    {
        ledger.ValidateProcedure(message.Run, message.Decision);
        if (!workflowStore.PrepareProcedure(
                message.Run,
                message.Id,
                message.Grant,
                Fingerprint(message.Proposal),
                message.Decision))
            throw new ApiError(409, "decision_conflict");
        return Result<bool>.Success(true);
    }
}
