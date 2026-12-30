using Orux.Core;

namespace Orux.Application.Exploration;

internal sealed class DiscoveryDispatch(
    ICommandBus commands,
    ILedgerSynchronization synchronization,
    DiscoveryQueue discoveryQueue,
    RunSignals runSignals) : IDiscoveryDispatch
{
    Task IDiscoveryDispatch.WaitForDiscovery(CancellationToken token)
    {
        lock (synchronization.Sync)
            if (discoveryQueue.DiscoveryRevision() != null)
                runSignals.SignalDiscovery();
        return runSignals.WaitForDiscovery(token);
    }

    (Run Run, string Prompt)? IDiscoveryDispatch.NextDiscoveryRun(bool discovery) =>
        commands.Send<ClaimCommand, (Run, string)?>(
            new ClaimCommand(false, discovery)).Require();
}
