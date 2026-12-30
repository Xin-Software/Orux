using static Orux.Application.Recall.ExchangeTraversal;
using static Orux.Application.Recall.EvidenceSelection;
using static Orux.Application.Learning.EffortComparison;
using System.Text.Json.Nodes;
using System.Text.Json;
using System.Text.RegularExpressions;
using static Orux.Application.Brain.BrainInbox;
using static Orux.Application.Documents.DocumentLibrary;

namespace Orux.Application.Conversations;

internal sealed class DialogueRecall(
    ExchangeTraversal Memory,
    ConversationReader conversationReader,
    IConversationReader conversationData)
{
    internal sealed record DialogueMatch(long Seq, string EventId, string Message, int Strength);

    internal sealed record Exchange(
        long Sequence,
        string EventId,
        string RunId,
        string Message,
        string Reply,
        bool Matched);

    // Index retained turns and keep the index in sync with new dialogue.

    internal static Exchange ReadExchange(ExchangeProjection row) => new(
        row.Seq,
        row.Event,
        row.Run,
        row.Message,
        row.Reply,
        row.Match);

    internal Candidate[] DialogueMatches(
        BrainReceipt item,
        string query,
        int limit,
        GraphMode mode)
    {
        if (limit == 0 || !IsOperatorEvent(item.EventId))
            return [];
        string? route = conversationReader.Route(item.EventId);
        string thread = item.ConversationId;
        bool exact = query.StartsWith("event:", StringComparison.Ordinal);
        List<Exchange> matches = DialogueSeeds(thread, route, query, limit, exact);
        if (matches.Count == 0)
            return [];
        if (mode == GraphMode.Expand)
            matches = Memory.ExpandExchanges(thread, route, matches, limit);
        if (mode == GraphMode.Expand && !exact && matches.Count == 1 && limit > 1)
            matches.AddRange(
                FollowingTurn(thread, route, matches[0].Sequence)
                    .ExceptBy(matches.Select(m => m.Sequence), m => m.Sequence));
        return matches.Select(
            (m, i) => new Candidate(
                "dialogue",
                i + 1,
                new(m.RunId, 1) { EventId = m.EventId },
                m)).ToArray();
    }

    private List<Exchange> DialogueSeeds(
        string thread,
        string? route,
        string query,
        int limit,
        bool exact)
    {
        if (exact)
            return conversationData.DialogueSeedsSeq(thread, route, query[6..])
                .Select(ReadExchange).ToList();
        string[] terms = Regex.Matches(query, @"[\p{L}\p{N}]+")
            .Select(m => m.Value.ToLowerInvariant())
            .Where(t => t.Length >= 2 && !EffortStopWords.Contains(t))
            .Distinct().Take(24).Select(t => $"\"{t}\"").ToArray();
        if (terms.Length == 0)
            return [];
        return conversationData.DialogueSeeds(
                   thread,
                   route,
                   string.Join(" OR ", terms),
                   limit).Select(ReadExchange).ToList();
    }

    private List<Exchange> FollowingTurn(string thread, string? route, long after) =>
        conversationData.FollowingTurn(thread, route, after)
            .Select(ReadExchange).ToList();

    internal string WithDialogue(string stimulus, Candidate[] selected, bool graph)
    {
        Exchange[] turns = selected.Select(c => c.Content).OfType<Exchange>()
            .OrderBy(t => t.Sequence).ToArray();
        List<Relationship> links = graph ? Memory.ExchangeEdges(turns) : [];
        if (graph)
            AddDocumentEdges(links, selected, turns);
        if (turns.Length == 0 && links.Count == 0)
            return stimulus;
        JsonObject view = JsonNode.Parse(stimulus)!.AsObject();
        if (turns.Length > 0)
            view["dialogue"] = JsonSerializer.SerializeToNode(turns, JsonSerializerOptions.Web);
        if (links.Count > 0)
            view["relationships"] = JsonSerializer.SerializeToNode(
                links.Distinct().Take(24),
                JsonSerializerOptions.Web);
        return view.ToJsonString();
    }
}
