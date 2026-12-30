using Orux.Core;
using static Orux.Application.RunManagement.RunDispatch;

namespace Orux.Application.RunManagement;

internal sealed class RunExpiry(
    ICommitActions commits,
    IExecutionStore executionData,
    ActiveRunRegistry Active,
    ExecutionLimits Limits,
    ExecutionLifecycle ExecutionLifecycle)
{
    internal void ExpireExecutions()
    {
        foreach ((string Id, string State) run in executionData.ExpireExecutionsRuns(
                                DateTimeOffset.UtcNow.AddSeconds(
                                    -Limits.RunAgeSeconds).ToString("O"))
                                    .Select(r => (Id: r.Id, State: r.State)).ToList()
            )
        {
            executionData.RecordTimeout(run.Id);
            ExecutionLifecycle.CloseInteraction(run.Id, "expired");
            ExecutionLifecycle.Change(run.Id, Domain.Runs.Run.ExpirationState(run.State));
            commits.AfterCommit(() => Active.Signal(run.Id));
        }
        List<string> expired = executionData.ExpireExecutionsBlockQuestions(Now());
        foreach (string id in expired)
        {
            ExecutionLifecycle.CloseInteraction(id, "expired");
            commits.AfterCommit(() => Active.Signal(id));
            ExecutionLifecycle.Change(id, "cancelling");
        }
    }
}
