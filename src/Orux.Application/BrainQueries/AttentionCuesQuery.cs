using static Orux.Application.Ledger.ConversationAttention;

namespace Orux.Application.BrainQueries;

/// <summary>Requests attention cues data.</summary>
public sealed record AttentionCuesQuery(string? Previous)
    : IQuery<object>;

internal sealed class AttentionCuesHandler(
    LimitsForAttentionReader limitsForAttentionReader,
    IConversationReader conversationReader,
    ILedgerReader ledgerReader,
    ConversationAttention ledger)
    : ISyncQueryHandler<AttentionCuesQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(AttentionCuesQuery message, CancellationToken cancellation)
    {
        string? previous = message.Previous;
        lock (ledgerReader.Sync)
        {
            var cues =
                conversationReader.AttentionCues(previous, RecentSubjects)
                    .Select(r => new
                    {
                        id = r.Id,
                        objective = r.Objective,
                        revision = r.Revision,
                        cue = r.Cue,
                        pending = r.Pending,
                        count = r.Count,
                        bytes = r.Bytes,
                    }).ToList();
            return Result<object>.Success(new
            {
                limits = limitsForAttentionReader.Read(new LimitsForAttentionQuery()),
                count = cues.FirstOrDefault()?.count ?? 0,
                bytes = cues.FirstOrDefault()?.bytes ?? 0,
                older = cues.FirstOrDefault()?.count > RecentSubjects
                    ? ledger.OlderSubjects(previous) : null,
                contexts = cues.Select(
                    c => new { c.id, c.objective, c.revision, c.pending, c.cue }),
            });
        }
    }
}
