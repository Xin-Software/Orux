using static Orux.Application.Ledger.EffortHistory;

namespace Orux.Application.Ledger;

/// <summary>Selects direct matches or traversal through related memories.</summary>
public enum GraphMode
{
    /// <summary>Returns direct matches only.</summary>
    Direct,
    /// <summary>Includes memories reached through relationships.</summary>
    Expand,
}

public sealed partial class MemoryRecallIndex
{
    // Source rows are the nodes. Keep only derived adjacency, never another transcript.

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
