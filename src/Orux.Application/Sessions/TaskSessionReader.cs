namespace Orux.Application.Sessions;

internal sealed class TaskSessionReader(
    IInvocationReader invocationData)
{
    internal bool ApprovedTaskSession(string run, string session) =>
        invocationData.IsTaskSession(run, session);
}
