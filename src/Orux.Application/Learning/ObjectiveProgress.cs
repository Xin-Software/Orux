namespace Orux.Application.Learning;

internal sealed class ObjectiveProgressReader(
    IUsageReader usage,
    IDispatchReader dispatch,
    IDiscoveryReader discoveryReader,
    IConversationReader conversation)
{
    // The two indexes bind continuations to an event or item, independent of session reuse.
    internal object CumulativeProgress(BrainReceipt item, bool discovery) =>
        usage.CumulativeProgress(
                                discovery,
                                discovery ? item.Text : item.EventId).Select(r => new
                                {
                                    activations = r.Activations,
                                    requests = r.Requests,
                                    inputTokens = r.InputTokens,
                                    outputTokens = r.OutputTokens,
                                    unsettled = r.Unsettled,
                                    commands = r.Commands,
                                    nonzeroExits = r.NonzeroExits,
                                }).Single();

    internal object RecentCommands(string run) =>
        dispatch.RecentCommands(run).Select(r => new
        {
            callId = r.Id,
            status = r.Status,
            exitCode = r.ExitCode is null ? (int?)null : r.ExitCode.Value,
            started = r.Started,
            settled = r.Settled,
        }).ToList();

    internal object? CurrentObjective(BrainReceipt item, bool discovery) =>
        discovery
            ? discoveryReader.ReadCurrentObjective(item.RunId)
            : conversation.GetObjectiveByEvent(item.EventId);
}
