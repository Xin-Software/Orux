using Orux.Core;
using static Orux.Persistence.Sqlite.BrainOperations;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed class BrainCycle(
    SqliteWriteContext writer,
    Settlement settlement,
    Action<BrainConfig> refresh,
    Action<string, string, string> pinFocus,
    Func<BrainConfig, BrainReceipt, Submission> prepare)
{
    internal Submission? Next()
    {
        lock (writer.Sync)
        {
            BrainReceipt? pending =
                writer.Brain.BrainInbox.NextBrainActivationEvent()
                    .Select(Receipt).SingleOrDefault();
            if (pending != null && !settlement.SettleBrain(pending))
                return null;
            if (writer.Brain.Config() is not { Enabled: true } config)
                return null;
            WakeDeferred();
            refresh(config);
            BrainReceipt? next =
                writer.Brain.BrainInbox.NextBrainActivation().Select(Receipt).SingleOrDefault();
            if (next == null)
                return null;
            if (EventGrant(next.EventId) == null && (!IsOperatorEvent(next.EventId)
                || writer.Conversation.FocusPins.HasEvent(next.EventId) == null))
                writer.Write(
                    () =>
                    {
                        pinFocus(next.EventId, next.ConversationId, next.Text);
                        return true;
                    });
            return prepare(config, next);
        }
    }

    private void WakeDeferred()
    {
        string now = Now();
        if (writer.Brain.BrainInbox.ReadWakeDeferred(now) == null)
            return;
        writer.Write(
            () => writer.Brain.BrainInbox.UpdateWakeDeferred(now));
    }
}
