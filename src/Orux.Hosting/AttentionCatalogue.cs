using System.Text.RegularExpressions;
using Orux.Core;
using Orux.Persistence.Sqlite;
using static Orux.Persistence.Sqlite.ConversationAttention;

namespace Orux.Hosting;

internal sealed partial class LocalRecords
{
    private string Catalogue(BrainReceipt item, BrainSettings settings)
    {
        if (!BrainInbox.IsOperatorEvent(item.EventId) || settings.HistoryLimit == 0)
            return "";
        if (queries.Get<HasExplicitRouteQuery, bool>(new HasExplicitRouteQuery(item.EventId)).Value)
            return "";
        string? previous = queries.Get<PreviousSubjectQuery, string?>(
            new PreviousSubjectQuery(item.ConversationId)).Value;
        List<ConversationAttention.Focus> contexts =
            queries.Get<WorkingContextsQuery, List<Focus>>(
                new WorkingContextsQuery(Previous: previous)).Value;
        if (contexts.Count == 0)
            return "";
        string[] terms = Regex.Matches(item.Text, @"[\p{L}\p{N}]{3,64}")
            .Select(m => m.Value).Distinct(StringComparer.OrdinalIgnoreCase).Take(32).ToArray();
        var candidates = contexts.Select(
            c => new
            {
                c.Id,
                c.Objective,
                matches = terms.Where(
                    t => c.Objective.Contains(t, StringComparison.OrdinalIgnoreCase)
                        || c.Cue.Contains(t, StringComparison.OrdinalIgnoreCase)).ToArray(),
                cue = Preview(c.Cue),
                c.Level,
                c.Visits,
                c.LastUse,
                c.Intervening,
                c.Pending,
                c.DetailBytes,
                c.Responsibilities,
                c.Accesses,
            }).OrderByDescending(c => c.matches.Length).ThenByDescending(c => c.Id == previous);
        return RecordJson.Encode(
            new
            {
                stage = "attention",
                item.EventId,
                source = "operator",
                message = item.Text,
                item.ConversationId,
                previous,
                limits = queries.Get<LimitsForAttentionQuery, AttentionLimit>(
                    new LimitsForAttentionQuery()).Value,
                obligations = queries.Get<OutstandingObligationsQuery, object>(
                    new OutstandingObligationsQuery(Thread: null, Limit: 32)).Value,
                contexts = candidates.Take(32),
                count = queries.Get<SubjectCountQuery, long>(new SubjectCountQuery()).Value,
            });
    }

    private static string Preview(string cue) =>
        cue.Length <= 128 ? cue : string.Concat(cue.EnumerateRunes().Take(127)) + "…";
}
