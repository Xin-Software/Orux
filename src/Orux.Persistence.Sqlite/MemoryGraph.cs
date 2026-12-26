using static Orux.Persistence.Sqlite.MemoryRecallIndex;
using Orux.Application;
using Orux.Core;
using static Orux.Persistence.Sqlite.EffortHistory;

namespace Orux.Persistence.Sqlite;

internal enum GraphMode { Direct, Expand }

internal sealed partial class MemoryRecallIndex
{
    // Source rows are the nodes. Keep only derived adjacency, never another transcript.
    internal void InitializeMemoryGraph() => writer.Write(
        () =>
        {
            writer.Execute(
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
                """);
            InitializeRelationshipHistory();
            Documents.InitializeDocumentGraph();
            while (IndexDialogueLinks())
            {
                // Complete the initial projection in bounded batches.
            }
            return true;
        });

    // Resume from the committed sequence, including turns written by an earlier binary.
    internal bool IndexDialogueLinks()
    {
        long after = (long)writer.Relationship.GraphCursor.ReadIndexDialogueLinks()!;
        var turns = writer.Conversation.DialogueTurns.IndexDialogueLinks(after).Select(r => new
        {
            Seq = r.Seq,
            Thread = r.Thread,
            Route = r.Route,
            Message = r.Message,
        }).ToList();
        foreach (var turn in turns)
        {
            SuggestCorrection(turn.Seq, turn.Thread, turn.Route, turn.Message);
            after = turn.Seq;
        }
        writer.Relationship.GraphCursor.UpdateIndexDialogueLinks(after);
        return turns.Count == 128;
    }

    private static readonly HashSet<string> CorrectionWords =
        ["correction", "replace", "instead", "update", "please", "with", "from", "that", "this"];

    internal static HashSet<string> Anchors(string text) => Words(text)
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
        var prior =
            writer.Conversation.DialogueTurns.SuggestCorrection(thread, route, seq)
                .Select(r => new { Seq = r.Seq, Text = r.Message })
                    .ToList()
                        .Select(p => new { p.Seq, Score = Anchors(p.Text).Count(terms.Contains) })
            .Where(p => p.Score >= 2).MaxBy(p => p.Score);
        if (prior != null)
            writer.Relationship.ExchangeLinks.InsertSuggestCorrection(seq, prior.Seq);
    }

    internal static bool RelationshipKind(string kind) =>
        kind is "supersedes" or "supports" or "contradicts" or "related";
}

internal sealed record AssociateCommand(
    string Newer,
    string Older,
    string Kind,
    bool Active)
    : ICommand<object>;

internal sealed class AssociateHandler(
    SqliteWriteContext writer,
    GrantAuthority Access)
    : CommandHandler<AssociateCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(AssociateCommand message)
    {
        string newer = message.Newer;
        string older = message.Older;
        string kind = message.Kind;
        bool active = message.Active;
        if (!RelationshipKind(kind))
            throw new ApiError(422, "invalid_relationship");
        int count = writer.Relationship.ExchangeLinks.InsertAssociate(
                        newer,
                        older,
                        kind,
                        active);
        if (count != 1)
            throw new ApiError(422, "invalid_relationship");
        Access.Audit(null, "brain/associate", newer);
        return new { newer, older, kind, active };
    }
}
