using Orux.Application;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed class BrainCycle(
    SqliteWriteContext writer,
    Settlement settlement,
    BrainAdmission brain)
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
            brain.RefreshBrainQueue(config);
            BrainReceipt? next =
                writer.Brain.BrainInbox.NextBrainActivation().Select(Receipt).SingleOrDefault();
            if (next == null)
                return null;
            if (EventGrant(next.EventId) == null && (!IsOperatorEvent(next.EventId)
                || writer.Conversation.FocusPins.HasEvent(next.EventId) == null))
                _ = writer.Commands.Send<PinBrainFocusCommand, bool>(
            new PinBrainFocusCommand(next)).Value;
            return brain.PrepareActivation(config, next);
        }
    }

    private void WakeDeferred()
    {
        string now = Now();
        if (writer.Brain.BrainInbox.ReadWakeDeferred(now) == null)
            return;
        _ = writer.Commands.Send<WakeDeferredCommand, int>(
            new WakeDeferredCommand(now)).Value;
    }
}

internal sealed record PinBrainFocusCommand(BrainReceipt Next)
    : ICommand<bool>;

internal sealed class PinBrainFocusHandler(ConversationAttention attention)
    : CommandHandler<PinBrainFocusCommand, bool>
{
    /// <inheritdoc />
    protected override bool Execute(PinBrainFocusCommand message)
    {
        BrainReceipt next = message.Next;
        attention.PinFocus(next.EventId, next.ConversationId, next.Text);
        return true;
    }
}

internal sealed record WakeDeferredCommand(string Now)
    : ICommand<int>;

internal sealed class WakeDeferredHandler(SqliteWriteContext writer)
    : CommandHandler<WakeDeferredCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(WakeDeferredCommand message)
    {
        string now = message.Now;
        return writer.Brain.BrainInbox.UpdateWakeDeferred(now);
    }
}
