using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class ResourceAccounting(
    LedgerSession writer,
    BudgetPolicy Budget,
    EffortHistory Effort,
    LedgerExecutionRecords Records,
    LedgerAccounting accounting)
{
    // The two indexes bind continuations to an event or item, independent of session reuse.
    internal object CumulativeProgress(BrainReceipt item, bool discovery) =>
        writer.Usage.Attempts.CumulativeProgress(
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
        writer.Dispatch.LocalCalls.RecentCommands(run).Select(r => new
        {
            callId = r.Id,
            status = r.Status,
            exitCode = r.ExitCode is null ? (int?)null : r.ExitCode.Value,
            started = r.Started,
            settled = r.Settled,
        }).ToList();

    internal object? CurrentObjective(BrainReceipt item, bool discovery) =>
        discovery
            ? writer.Discovery.DiscoveryItems.ReadCurrentObjective(item.RunId)
            : writer.Conversation.FocusPins.GetObjectiveByEvent(item.EventId);
}
