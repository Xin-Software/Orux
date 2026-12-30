namespace Orux.Application.Ledger;

internal sealed class TaskSessionReader(
    IExecutionStore executionData)
{
    internal bool ApprovedTaskSession(string run, string session) =>
        executionData.IsTaskSession(run, session);
}
