using static Orux.Application.Conversations.FocusHistory;
using static Orux.Application.Learning.ReflectionEvidence;
using Orux.Core;

namespace Orux.Application.LearningQueries;

/// <summary>Requests reflection evidence data.</summary>
public sealed record ReflectionEvidenceQuery(
    HistoryPage Page,
    BrainReceipt? Current)
    : IQuery<object>;

internal sealed class ReflectionEvidenceHandler(
    ReflectionEvidence ledger)
    : ISyncQueryHandler<ReflectionEvidenceQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ReflectionEvidenceQuery message, CancellationToken cancellation)
    {
        BrainReceipt? current = message.Current;
        IEnumerable<(string EventId, string RunId)> sources = message.Page.Turns
            .Reverse().Select(t => (t.EventId, t.RunId));
        if (current != null)
            sources = sources.Prepend((current.EventId, current.RunId!));
        int budget = EvidenceBudget - 64;
        var items = new List<object>();
        foreach ((string eventId, string run) in sources)
        {
            object evidence = ledger.RunEvidence(eventId, run, budget);
            budget -= Capacity.SerializedSize(evidence) + 1;
            if (budget < 0 || items.Count >= 8)
                return Result<object>.Success(new { items, more = true });
            items.Add(evidence);
        }
        return Result<object>.Success(new { items, more = false });
    }
}
