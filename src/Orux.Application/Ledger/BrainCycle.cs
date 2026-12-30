using Orux.Core;
using static Orux.Application.Ledger.BrainInbox;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.Ledger;

internal sealed class BrainCycle(
    IBrainReader brainData,
    ICommandBus commands,
    IConversationReader conversationData,
    ILedgerSynchronization synchronization,
    Settlement settlement,
    BrainAdmission brain)
{
    internal Submission? Next()
    {
        lock (synchronization.Sync)
        {
            BrainReceipt? pending =
                brainData.NextBrainActivationEvent()
                    .SingleOrDefault();
            if (pending != null && !settlement.SettleBrain(pending))
                return null;
            if (brainData.Config() is not { Enabled: true } config)
                return null;
            WakeDeferred();
            brain.RefreshBrainQueue(config);
            BrainReceipt? next =
                brainData.NextBrainActivation().SingleOrDefault();
            if (next == null)
                return null;
            if (EventGrant(next.EventId) == null && (!IsOperatorEvent(next.EventId)
                || !conversationData.HasEventFocusPins(next.EventId)))
                _ = commands.Send<PinBrainFocusCommand, bool>(
            new PinBrainFocusCommand(next)).Require();
            return brain.PrepareActivation(config, next);
        }
    }

    private void WakeDeferred()
    {
        string now = Now();
        if (!brainData.HasDueStimuli(now))
            return;
        _ = commands.Send<WakeDeferredCommand, int>(
            new WakeDeferredCommand(now)).Require();
    }
}
