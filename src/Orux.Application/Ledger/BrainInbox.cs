using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

/// <summary>Provides brain inbox operations.</summary>
public sealed partial class BrainInbox
{
    private readonly LedgerSession writer;
    private readonly Catalog Catalog;

    internal BrainInbox(
        LedgerSession writer,
        Catalog Catalog)
    {
        this.writer = writer;
        this.Catalog = Catalog;
    }

    internal static BrainReceipt Receipt(BrainInboxMap.ReceiptRow row) =>
        new(
            row.Event,
            row.Thread,
            row.Message,
            row.State,
            row.Run,
            row.Reply,
            row.Reason,
            JsonSerializer.Deserialize<BrainEvidence[]>(row.Sources)!);

    internal static string? EventGrant(string eventId) =>
        eventId.StartsWith('@') && eventId.IndexOf(' ') is > 0 and var end
            ? eventId[1..end] : null;

    /// <summary>Checks whether the brain inbox is operator event.</summary>
    public static bool IsOperatorEvent(string eventId) => !eventId.Contains(' ');

    /// <summary>Records an incoming brain message.</summary>
    public BrainReceipt ReceiveBrainMessage(BrainMessage message, string? grant = null)
    {
        Catalog.Secrets.Reject(message.Text);
        return writer.Commands.Send<ReceiveBrainMessageCommand, BrainReceipt>(
            new ReceiveBrainMessageCommand(message, grant)).Value;
    }

    internal BrainReceipt CheckRetry(BrainMessage message, BrainReceipt prior)
    {
        if (prior.Text != message.Text || prior.ConversationId != message.ConversationId
            || Remember(prior.EventId) != message.Remember)
            throw new ApiError(409, "idempotency_conflict");
        return prior;
    }

    internal bool Remember(string id) => Convert.ToBoolean(
        writer.Brain.BrainInbox.GetRememberByEvent(id));

    // Reviews can pass at most three direct requests in the same arrival group.
}
