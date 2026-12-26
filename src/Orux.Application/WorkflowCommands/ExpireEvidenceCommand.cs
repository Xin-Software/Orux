using Orux.Core;

namespace Orux.Application.WorkflowCommands;

internal sealed record ExpireEvidenceCommand(string Owner, string Run)
    : ICommand<int>;

internal sealed class ExpireEvidenceHandler(
    DispatchTables dispatchTables,
    ExecutionTables executionTables,
    UsageTables usageTables,
    LedgerStorage writer,
    LedgerBlockState ledger)
    : ICommandHandler<ExpireEvidenceCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ExpireEvidenceCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        Run execution = ledger.Runs.Get(message.Owner, run);
        if (execution.State is not ("completed" or "failed" or "cancelled")
            || ledger.Runs.Ambiguous(run))
            throw new ApiError(409, "execution_evidence_protected");
        executionTables.OccurrenceEvidence.UpdateExpireEvidence(run);
        dispatchTables.LocalCalls.UpdateExpireEvidence(run);
        usageTables.ModelEvidence.UpdateExpireEvidence(run);
        writer.Changed(run);
        return Result<int>.Success(0);
    }
}
