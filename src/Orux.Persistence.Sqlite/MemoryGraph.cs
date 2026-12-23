using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal enum GraphMode { Legacy, Direct, Expand }

public sealed partial class RunStore
{
    // Source rows are the nodes. Keep only derived adjacency, never another transcript.
    private void InitializeMemoryGraph() => writer.Write(
        () =>
        {
            writer.Exec(
                """
                CREATE TABLE IF NOT EXISTS exchange_links(
                    newer INTEGER REFERENCES dialogue_turns(seq) ON DELETE CASCADE,
                    older INTEGER REFERENCES dialogue_turns(seq) ON DELETE CASCADE,
                    kind TEXT NOT NULL,origin TEXT NOT NULL,active INTEGER NOT NULL,
                    CHECK(newer>older),PRIMARY KEY(newer,older,kind));
                CREATE INDEX IF NOT EXISTS incoming_exchange ON exchange_links(older,kind,newer);
                CREATE TABLE IF NOT EXISTS relationship_changes(
                    item TEXT,newer INTEGER REFERENCES dialogue_turns(seq) ON DELETE CASCADE,
                    older INTEGER REFERENCES dialogue_turns(seq) ON DELETE CASCADE,
                    previous TEXT,kind TEXT,run TEXT,PRIMARY KEY(item,newer,older));
                CREATE TABLE IF NOT EXISTS graph_cursor(id INTEGER PRIMARY KEY,seq INTEGER);
                INSERT OR IGNORE INTO graph_cursor VALUES(1,0);
                CREATE INDEX IF NOT EXISTS followup_origin ON followup_subjects(source);
                CREATE INDEX IF NOT EXISTS episode_event ON focus_episodes(event);
                """
            );
            InitializeRelationshipHistory();
            InitializeDocumentGraph();
            while (IndexDialogueLinks())
            {
                // Complete the initial projection in bounded batches.
            }
            return true;
        }
    );

    // Resume from the committed sequence, including turns written by an earlier binary.
    private bool IndexDialogueLinks()
    {
        long after = (long)writer.Scalar("SELECT seq FROM graph_cursor WHERE id=1")!;
        var turns = writer.Rows(
            """
            SELECT d.seq,d.thread,d.route,b.message FROM dialogue_turns d
            JOIN brain_inbox b USING(event) WHERE d.seq>$0 ORDER BY d.seq LIMIT 128
            """,
            r => new
            {
                Seq = r.GetInt64(0),
                Thread = r.GetString(1),
                Route = Text(r, 2),
                Message = r.GetString(3),
            },
            after
        );
        foreach (var turn in turns)
        {
            SuggestCorrection(turn.Seq, turn.Thread, turn.Route, turn.Message);
            after = turn.Seq;
        }
        writer.Exec("UPDATE graph_cursor SET seq=$0 WHERE id=1", after);
        return turns.Count == 128;
    }

    private static readonly HashSet<string> CorrectionWords =
        ["correction", "replace", "instead", "update", "please", "with", "from", "that", "this"];

    private static HashSet<string> Anchors(string text) => Words(text)
        .Where(w => w.Length >= 3 && !CorrectionWords.Contains(w) && !EffortStopWords.Contains(w))
        .Take(64).ToHashSet(StringComparer.Ordinal);

    // A cue is an inference about an exchange, not a change to a fact or a permission.
    private void SuggestCorrection(long seq, string thread, string? route, string message)
    {
        if (Words(message).FirstOrDefault() is not ("correction" or "replace" or "supersedes"))
            return;
        HashSet<string> terms = Anchors(message);
        if (terms.Count < 2)
            return;
        var prior = writer.Rows(
            $"""
            SELECT d.seq,b.message FROM dialogue_turns d JOIN brain_inbox b USING(event)
            WHERE {EligibleDialogue} AND d.seq<$2 ORDER BY d.seq DESC LIMIT 32
            """,
            r => new { Seq = r.GetInt64(0), Text = r.GetString(1) },
            thread,
            route,
            seq
        ).Select(p => new { p.Seq, Score = Anchors(p.Text).Count(terms.Contains) })
            .Where(p => p.Score >= 2).MaxBy(p => p.Score);
        if (prior != null)
            writer.Exec(
                "INSERT OR IGNORE INTO exchange_links VALUES($0,$1,'supersedes','inferred',1)",
                seq,
                prior.Seq
            );
    }

    private static bool RelationshipKind(string kind) =>
        kind is "supersedes" or "supports" or "contradicts" or "related";

    internal object Associate(string newer, string older, string kind, bool active) =>
        writer.Write<object>(
            () =>
            {
                if (!RelationshipKind(kind))
                    throw new ApiError(422, "invalid_relationship");
                int count = writer.Exec(
                    """
                    INSERT OR REPLACE INTO exchange_links
                    SELECT n.seq,o.seq,$2,'operator',$3 FROM dialogue_turns n,dialogue_turns o
                    WHERE n.event=$0 AND o.event=$1 AND n.thread=o.thread
                        AND n.route IS o.route AND n.seq>o.seq
                    """,
                    newer,
                    older,
                    kind,
                    active
                );
                if (count != 1)
                    throw new ApiError(422, "invalid_relationship");
                Audit(null, "brain/associate", newer);
                return new { newer, older, kind, active };
            }
        );
}
