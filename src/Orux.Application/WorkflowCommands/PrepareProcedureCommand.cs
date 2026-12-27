using static Orux.Application.Ledger.ProcedureAuthority;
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
    WorkflowTables workflowTables,
    ProcedureAuthority ledger)
    : ICommandHandler<PrepareProcedureCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(PrepareProcedureCommand message, CancellationToken cancellation)
    {
        ledger.ValidateProcedure(message.Run, message.Decision);
        if (workflowTables.ProcedureDecisions.InsertPrepareProcedure(
                message.Run,
                message.Id,
                message.Grant,
                Fingerprint(message.Proposal),
                message.Decision) != 1)
            throw new ApiError(409, "decision_conflict");
        return Result<bool>.Success(true);
    }
}
