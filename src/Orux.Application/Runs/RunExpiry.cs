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
        foreach ((string Id, string State) run in metadata.ExpireExecutionsRuns(
                                DateTimeOffset.UtcNow.AddSeconds(
                                    -Limits.RunAgeSeconds).ToString("O"))
                                    .Select(r => (Id: r.Id, State: r.State)).ToList()
            )
        {
            metadata.RecordTimeout(run.Id);
            ExecutionLifecycle.CloseInteraction(run.Id, "expired");
            ExecutionLifecycle.Change(run.Id, Domain.Runs.Run.ExpirationState(run.State));
            commits.AfterCommit(() => Active.Signal(run.Id));
        }
        List<string> expired = questions.ExpireExecutionsBlockQuestions(Now());
        foreach (string id in expired)
        {
            ExecutionLifecycle.CloseInteraction(id, "expired");
            commits.AfterCommit(() => Active.Signal(id));
            ExecutionLifecycle.Change(id, "cancelling");
        }
    }
}
