namespace Orux.Application.Ledger;

internal sealed partial class WorkflowCalls
{
    internal sealed record Initiator(string EventId, string RunId);

    /// <inheritdoc />
    public Initiator? FindInitiator(string run) =>
        workflowSubscriptions.FindInitiator(run);
}
