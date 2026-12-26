using System.Text.Json.Nodes;
using System.Text.Json;
using System.Text.RegularExpressions;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.DocumentLibrary;
using static Orux.Persistence.Sqlite.EffortHistory;
using static Orux.Persistence.Sqlite.MemoryRecallIndex;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ConversationAttention
{
    internal sealed record Exchange(
        long Sequence,
        string EventId,
        string RunId,
        string Message,
        string Reply,
        bool Matched);

    // Index retained turns and keep the index in sync with new dialogue.
    internal void InitializeDialogueSearch() => writer.Write(
        () =>
        {
            if (writer.Scalar(
                "SELECT 1 FROM sqlite_master WHERE name='dialogue_search'") != null)
                return false;
            writer.Execute(
                """
                CREATE VIEW dialogue_source AS
                    SELECT d.seq,b.message,b.reply FROM dialogue_turns d
                    JOIN brain_inbox b USING(event);
                CREATE VIRTUAL TABLE dialogue_search USING fts5(
                    message,reply,content='dialogue_source',content_rowid='seq');
                INSERT INTO dialogue_search(dialogue_search) VALUES('rebuild');
                CREATE TRIGGER index_dialogue AFTER INSERT ON dialogue_turns BEGIN
                    INSERT INTO dialogue_search(rowid,message,reply)
                    SELECT NEW.seq,message,reply FROM brain_inbox WHERE event=NEW.event;
                END;
                """);
            return true;
        });

    internal static Exchange ReadExchange(DialogueTurnsMap.ExchangeRow row) => new(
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
        string? route = Conversation.Route(item.EventId);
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
            return writer.Conversation.DialogueTurns.DialogueSeedsSeq(thread, route, query[6..])
                .Select(ReadExchange).ToList();
        string[] terms = Regex.Matches(query, @"[\p{L}\p{N}]+")
            .Select(m => m.Value.ToLowerInvariant())
            .Where(t => t.Length >= 2 && !EffortStopWords.Contains(t))
            .Distinct().Take(24).Select(t => $"\"{t}\"").ToArray();
        if (terms.Length == 0)
            return [];
        return writer.Conversation.DialogueSearch.DialogueSeeds(
                   thread,
                   route,
                   string.Join(" OR ", terms),
                   limit).Select(ReadExchange).ToList();
    }

    private List<Exchange> FollowingTurn(string thread, string? route, long after) =>
        writer.Conversation.DialogueTurns.FollowingTurn(thread, route, after)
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
