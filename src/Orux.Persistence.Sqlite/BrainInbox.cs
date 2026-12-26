using static Orux.Persistence.Sqlite.BrainInbox;
using Orux.Application;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainConfiguration;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed partial class BrainInbox(
    SqliteWriteContext writer,
    Catalog Catalog)
{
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

    internal static bool IsOperatorEvent(string eventId) => !eventId.Contains(' ');

    internal BrainReceipt ReceiveBrainMessage(BrainMessage message, string? grant = null)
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
    internal const string NextQueuedEvent = """
        SELECT event FROM (
            SELECT seq,event,unixepoch(created)<=unixepoch()-300 AS aged,
                CASE WHEN event LIKE ' review %' OR event LIKE ' reconsider %' THEN 0
                    WHEN instr(event,' ')=0 THEN 1
                    WHEN event LIKE '@%' THEN 3 ELSE 2 END AS priority
            FROM brain_inbox WHERE state='queued' AND operating_held=0
        )
        ORDER BY aged DESC,CASE WHEN aged THEN seq END,
            max(priority,1),(seq-1)/4,priority,seq LIMIT 1
        """;
}

internal sealed record ReceiveBrainMessageCommand(
    BrainMessage Message,
    string? Grant)
    : ICommand<BrainReceipt>;

internal sealed class ReceiveBrainMessageHandler(
    SqliteWriteContext writer,
    GrantAuthority Access,
    BudgetPolicy Budget,
    ConversationAttention Attention,
    SqliteRunLifecycle Runs,
    BrainInbox ledger)
    : CommandHandler<ReceiveBrainMessageCommand, BrainReceipt>
{
    /// <inheritdoc />
    protected override BrainReceipt Execute(ReceiveBrainMessageCommand requestData)
    {
        BrainMessage message = requestData.Message;
        string? grant = requestData.Grant;
        BrainReceipt? prior =
            writer.Brain.BrainInbox.ReceiveBrainMessage(message.EventId)
                .Select(Receipt).SingleOrDefault();
        if (prior != null)
            return ledger.CheckRetry(message, prior);
        BrainConfig config = writer.Brain.RequireBrain();
        if (!config.Enabled)
            throw new ApiError(409, "brain_disabled");
        if (grant != null)
        {
            if (message.Remember)
                throw new ApiError(403, "forbidden");
            Access.CheckBrainGrant(grant, message.ConversationId, config, reserve: false);
            Budget.CheckSource(message, grant);
            Access.CheckBrainGrant(grant, message.ConversationId, config, reserve: true);
        }
        writer.Brain.BrainInbox.InsertReceiveBrainMessage(
            message.EventId,
            message.ConversationId,
            message.Text,
            message.Remember,
            Now());
        if (grant == null)
            Attention.PinFocus(message.EventId, message.ConversationId, message.Text);
        writer.AfterCommit(Runs.Wake);
        return writer.Brain.BrainInbox.ReceiveBrainMessage(message.EventId)
            .Select(Receipt).Single();
    }
}

internal sealed record BrainHistoryQuery(string Thread, string? EventId)
    : IQuery<BrainReceipt[]>;

internal sealed class BrainHistoryHandler(SqliteWriteContext writer)
    : QueryHandler<BrainHistoryQuery, BrainReceipt[]>
{
    /// <inheritdoc />
    protected override BrainReceipt[] Execute(BrainHistoryQuery message)
    {
        lock (writer.Sync)
            return writer.Brain.BrainInbox.BrainHistory(message.Thread, message.EventId)
                .Select(Receipt).ToList().AsEnumerable().Reverse().ToArray();
    }
}
