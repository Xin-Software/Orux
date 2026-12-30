namespace Orux.Application.WorkflowExecution;

internal sealed partial class WorkflowCalls
{
    internal sealed record Initiator(string EventId, string RunId);

    /// <inheritdoc />
    public Initiator? FindInitiator(string run) =>
        workflowReader.FindInitiator(run);
}
