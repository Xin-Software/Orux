using static Orux.Application.Runs.RunFacts;

namespace Orux.Application.Runs;

internal sealed class RunExpiry(
    ICommitActions commits,
    IRunMetadataStore metadata,
    IInteractionReader questions,
    ActiveRunRegistry Active,
    ExecutionLimits Limits,
    ExecutionLifecycle ExecutionLifecycle)
{
    internal void ExpireExecutions()
    {
        string cutoff = DateTimeOffset.UtcNow.AddSeconds(-Limits.RunAgeSeconds).ToString("O");
        foreach (string id in metadata.ExpiredRuns(cutoff))
            ExecutionLifecycle.Expire(id);

        List<string> expired = questions.RunsWithExpiredQuestions(Now());
        foreach (string id in expired)
        {
            ExecutionLifecycle.CloseInteraction(id, "expired");
            commits.AfterCommit(() => Active.Signal(id));
            ExecutionLifecycle.Change(id, "cancelling");
        }
    }
}
