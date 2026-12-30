using Orux.Core;

namespace Orux.Application.WorkflowCommands;

/// <summary>Expires stored evidence.</summary>
public sealed record ExpireEvidenceCommand(string Owner, string Run)
    : ICommand<int>;

internal sealed class ExpireEvidenceHandler(
    AmbiguityReader ambiguity,
    IRunReader runs,
    IDispatchStore dispatchStore,
    IExecutionStore executionStore,
    IUsageStore usageStore,
    IExecutionChanges changes)
    : ISyncCommandHandler<ExpireEvidenceCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ExpireEvidenceCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        Run execution = runs.RequireRun(message.Owner, run);
        if (execution.State is not ("completed" or "failed" or "cancelled")
            || ambiguity.Ambiguous(run))
            throw new ApiError(409, "execution_evidence_protected");
        executionStore.ExpireEvidence(run);
        dispatchStore.ExpireEvidence(run);
        usageStore.ExpireEvidence(run);
        changes.Changed(run);
        return Result<int>.Success(0);
    }
}
