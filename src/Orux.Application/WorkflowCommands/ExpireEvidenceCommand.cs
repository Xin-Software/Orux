using Orux.Core;

namespace Orux.Application.WorkflowCommands;

internal sealed record ExpireEvidenceCommand(string Owner, string Run)
    : ICommand<int>;

internal sealed class ExpireEvidenceHandler(
    IDispatchStore dispatchStore,
    IExecutionStore executionStore,
    IUsageStore usageStore,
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
        executionStore.UpdateExpireEvidence(run);
        dispatchStore.UpdateExpireEvidence(run);
        usageStore.UpdateExpireEvidence(run);
        writer.Changed(run);
        return Result<int>.Success(0);
    }
}
