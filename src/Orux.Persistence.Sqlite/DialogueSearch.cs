using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private sealed record Exchange(
        long Sequence,
        string EventId,
        string RunId,
        string Message,
        string Reply,
        bool Matched
    );

    // Index the existing immutable turns. The trigger also covers an older binary on rollback.
    private void InitializeDialogueSearch() => writer.Write(
        () =>
        {
            if (writer.Scalar(
                "SELECT 1 FROM sqlite_master WHERE name='dialogue_search'"
            ) != null)
                return false;
            writer.Exec(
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
                """
            );
            return true;
        }
    );

    private const string EligibleDialogue = """
        d.thread=$0 AND d.route IS $1 AND b.state='handled'
        AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
        AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND m.revision>1)
        """;

    private static Exchange ReadExchange(SqliteDataReader row) => new(
        row.GetInt64(0),
        row.GetString(1),
        row.GetString(2),
        row.GetString(3),
        row.GetString(4),
        row.GetBoolean(5)
    );

    private Candidate[] DialogueMatches(
        BrainReceipt item,
        string query,
        int limit,
        GraphMode mode
    )
    {
        if (limit == 0 || !IsOperatorEvent(item.EventId))
            return [];
        string? route = HasExplicitRoute(item.EventId) ? RouteFocus(item).Item1 : null;
        string thread = item.ConversationId;
        bool exact = mode != GraphMode.Legacy
            && query.StartsWith("event:", StringComparison.Ordinal);
        List<Exchange> matches = DialogueSeeds(thread, route, query, limit, exact);
        if (matches.Count == 0)
            return [];
        if (mode == GraphMode.Expand)
            matches = ExpandExchanges(thread, route, matches, limit).ToList();
        if (UseNeighbour(mode, exact, matches.Count, limit))
            matches.AddRange(
                FollowingTurn(thread, route, matches[0].Sequence)
                    .ExceptBy(matches.Select(m => m.Sequence), m => m.Sequence)
            );
        return matches.Select(
            (m, i) => new Candidate(
                "dialogue",
                i + 1,
                new(m.RunId, 1) { EventId = m.EventId },
                m
            )
        ).ToArray();
    }

    private static bool UseNeighbour(GraphMode mode, bool exact, int count, int limit) =>
        count < limit && !exact && mode != GraphMode.Direct && AllowContext(mode, count);

    private static bool AllowContext(GraphMode mode, int count) =>
        mode == GraphMode.Legacy || count == 1;

    private List<Exchange> DialogueSeeds(
        string thread,
        string? route,
        string query,
        int limit,
        bool exact
    )
    {
        if (exact)
            return writer.Rows(
                $"""
                SELECT d.seq,d.event,b.run,b.message,b.reply,1
                FROM dialogue_turns d JOIN brain_inbox b USING(event)
                WHERE {EligibleDialogue} AND d.event=$2
                """,
                ReadExchange,
                thread,
                route,
                query[6..]
            );
        string[] terms = Regex.Matches(query, @"[\p{L}\p{N}]+")
            .Select(m => m.Value.ToLowerInvariant())
            .Where(t => t.Length >= 2 && !EffortStopWords.Contains(t))
            .Distinct().Take(24).Select(t => $"\"{t}\"").ToArray();
        if (terms.Length == 0)
            return [];
        return writer.Rows(
            $"""
            SELECT d.seq,d.event,b.run,b.message,b.reply,1
            FROM dialogue_search JOIN dialogue_turns d ON d.seq=dialogue_search.rowid
            JOIN brain_inbox b ON b.event=d.event
            WHERE {EligibleDialogue} AND dialogue_search MATCH $2
            ORDER BY bm25(dialogue_search,2.0,1.0),d.seq DESC LIMIT $3
            """,
            ReadExchange,
            thread,
            route,
            string.Join(" OR ", terms),
            limit
        );
    }

    private List<Exchange> FollowingTurn(string thread, string? route, long after) => writer.Rows(
        $"""
        SELECT d.seq,d.event,b.run,b.message,b.reply,0
        FROM dialogue_turns d JOIN brain_inbox b USING(event)
        WHERE {EligibleDialogue} AND d.seq>$2 ORDER BY d.seq LIMIT 1
        """,
        ReadExchange,
        thread,
        route,
        after
    );

    private string WithDialogue(string stimulus, Candidate[] selected, bool graph)
    {
        Exchange[] turns = selected.Select(c => c.Content).OfType<Exchange>()
            .OrderBy(t => t.Sequence).ToArray();
        List<Relationship> links = graph ? ExchangeEdges(turns) : [];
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
                JsonSerializerOptions.Web
            );
        return view.ToJsonString();
    }
}
