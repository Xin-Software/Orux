namespace Orux.Application.Sessions;

internal sealed class TaskSessionReader(
    IExecutionStore executionData)
{
    internal bool ApprovedTaskSession(string run, string session) =>
        executionData.IsTaskSession(run, session);
}
