using static Orux.Application.Ledger.ConversationAttention;
using System.Text.Json;
using Orux.Core;

namespace Orux.Application.ConversationQueries;

/// <summary>Requests context history data.</summary>
public sealed record ContextHistoryQuery(
    string Id,
    long After,
    bool Archive,
    bool PendingOnly,
    BrainReceipt? Current)
    : IQuery<HistoryPage>;

internal sealed class ContextHistoryHandler(
    IConversationReader conversationReader,
    ILedgerReader ledgerReader,
    ConversationAttention ledger)
    : ISyncQueryHandler<ContextHistoryQuery, HistoryPage>
{
    /// <inheritdoc />
    public Result<HistoryPage> Handle(ContextHistoryQuery message, CancellationToken cancellation)
    {
        string id = message.Id;
        lock (ledgerReader.Sync)
        {
            HistoryPage page =
                conversationReader.ContextSummaries(id, message.Archive)
                    .Select(r => new HistoryPage(
                        id,
                        r.Objective,
                        r.Revision,
                        r.Level,
                        r.Cue,
                        [],
                        false)).SingleOrDefault() ?? ledger.NewSubject(id, message.Current);
            List<Observation> rows = conversationReader.ContextHistoryFocusEpisodes(
                                id,
                                message.After,
                                message.Archive,
                                message.PendingOnly).Select(r => new Observation(
                                    r.Seq,
                                    r.Event,
                                    r.Message,
                                    r.Reply,
                                    r.Processed,
                                    r.Archived,
                                    r.Run)).ToList();
            int budget = Math.Min(Capacity.Current.ValueBytes, Capacity.Current.RequestBytes) / 2;
            Observation[] turns = rows.Take(32).TakeWhile(
                row => (budget -= JsonSerializer.SerializeToUtf8Bytes(row).Length) >= 0).ToArray();
            if (rows.Count > 0 && turns.Length == 0)
                throw new ApiError(413, "context_turn_too_large");
            return Result<HistoryPage>.Success(
                page with { Turns = turns, More = rows.Count > turns.Length });
        }
    }
}
