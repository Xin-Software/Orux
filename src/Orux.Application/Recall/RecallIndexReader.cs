using static Orux.Application.Recall.RelationshipHistory;
using static Orux.Application.Exploration.LinkRevision;
using static Orux.Application.Recall.ExchangeTraversal;
using static Orux.Application.Recall.EvidenceSelection;
using static Orux.Application.Conversations.DialogueRecall;
using Orux.Core;
using System.Text.Json;

namespace Orux.Application.Recall;

internal sealed class RecallIndexReader(
    IConversationReader conversationData,
    IRelationshipReader relationshipData,
    MemoryRecallReader RecallQueries,
    DocumentRevisionReader revisions,
    BeliefRevisionReader beliefRevisionReader)
{
    internal List<Neighbour> Neighbours(string thread, string? route, long seq) =>
        conversationData.Neighbours(thread, route, seq)
            .Select(r => new Neighbour(ReadExchange(r), r.Kind, r.Origin)).ToList();

    internal List<LinkReview> RecentReviews(
        LinkTurn newer,
        LinkTurn older,
        List<LinkTurn> turns) =>
        ReadReviews(newer, older, id => turns.Exists(t => t.Event == id), long.MaxValue, 3);

    internal List<LinkReview> ReadReviews(
        LinkTurn newer,
        LinkTurn older,
        Func<string, bool> visible,
        long before,
        int limit)
    {
        List<LinkReview> reviews = relationshipData.ReadReviews(
                                newer.Seq,
                                older.Seq,
                                before,
                                limit).Select(r => new LinkReview(
                                    newer.Event,
                                    older.Event,
                                    r.Revision,
                                    r.Previous,
                                    r.Kind,
                                    r.Confidence,
                                    r.Basis,
r.Evidence is null ? null : JsonSerializer.Deserialize<string[]>(r.Evidence!))).ToList();
        return reviews.Select(
            review => review.Evidence?.All(visible) == true
                ? review : review with
                {
                    Basis = null,
                    Confidence = null,
                    Evidence =
                     null
                }).ToList();
    }

    internal Candidate[] RankedEvidence(string query, DocumentMatches matches, int limit)
    {
        if (limit == 0)
            return [];
        IEnumerable<Candidate> notes = RecallQueries.Recall(query, limit).Select(
            (m, i) => new Candidate("note", i + 1, new(m.RunId, m.Revision), m));
        IEnumerable<Candidate> documents = matches.Items
            .DistinctBy(d => (d.Id, d.Revision))
            .Where(d => revisions.CurrentDocument(new("local", true), d.Id) == d.Revision)
            .Take(limit)
            .Select(
                (d, i) => new Candidate("document", i + 1, new(d.RunId, d.Revision, d.Id), d));
        IEnumerable<Candidate> beliefs = beliefRevisionReader.RecallBeliefs(query, limit).Select(
            (b, i) => new Candidate("belief", i + 1, new(b.Run, 1, BeliefId: b.Id), b));
        return notes.Concat(documents).Concat(beliefs).ToArray();
    }
}
