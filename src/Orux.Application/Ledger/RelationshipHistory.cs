using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.Core;
using static Orux.Application.Ledger.DiscoveryCycle;

namespace Orux.Application.Ledger;

public sealed partial class MemoryRecallIndex
{
    // Preserve the six-column receipt format so pinned workflows and rollback still work.

    internal sealed record LinkAssessment(
        long ExpectedRevision,
        int Confidence,
        string Basis,
        string Evidence);

    internal LinkAssessment Assessment(JsonObject request, List<LinkTurn> turns)
    {
        if (request["expectedRevision"] is not JsonValue version
            || !version.TryGetValue(out long expected) || expected < 0)
            throw new ApiError(422, "invalid_relationship_revision");
        if (request["confidence"] is not JsonValue score
            || !score.TryGetValue(out int confidence) || confidence is < 0 or > 100)
            throw new ApiError(422, "invalid_relationship_confidence");
        string basis = (string?)request["basis"] ?? "";
        if (string.IsNullOrWhiteSpace(basis) || basis.Length > 256)
            throw new ApiError(422, "invalid_relationship_basis");
        Catalog.Secrets.Reject(basis);
        return new(expected, confidence, basis, LinkSources(request, turns));
    }

    private static string LinkSources(JsonObject request, List<LinkTurn> turns)
    {
        if (request["evidence"] is not JsonArray { Count: > 0 and <= 8 } sources)
            throw new ApiError(422, "invalid_relationship_evidence");
        var ids = new SortedSet<string>(StringComparer.Ordinal);
        foreach (JsonNode? id in sources)
            if (id is not JsonValue value || !value.TryGetValue(out string? key)
                || !turns.Exists(t => t.Event == key) || !ids.Add(key!))
                throw new ApiError(422, "invalid_relationship_evidence");
        return JsonSerializer.Serialize(ids);
    }

    internal long LatestReview(long newer, long older) =>
        (long)writer.Relationship.ReadLatestReview(newer, older)!;

    internal void SaveAssessment(string item, long a, long b, LinkAssessment assessment) =>
        writer.Relationship.SaveAssessment(
            item,
            a,
            b,
            assessment.Confidence,
            assessment.Basis,
            assessment.Evidence);

    internal sealed record LinkReview(
        string Newer,
        string Older,
        long Revision,
        string Previous,
        string Kind,
        int? Confidence,
        string? Basis,
        string[]? Evidence);

    List<LinkReview> IMemoryRecallIndexProjection.RecentReviews(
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
        List<LinkReview> reviews = writer.Relationship.ReadReviews(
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

    internal long? ReplayLink(
        string item,
        long newer,
        long older,
        string previous,
        string kind,
        LinkAssessment? review)
    {
        var prior =
            writer.Relationship.ReplayLink(item, newer, older).Select(r => new
            {
                Previous = r.Previous,
                Kind = r.Kind,
                Revision = r.Revision,
                Assessment = r.Confidence is null ? null : new LinkAssessment(
                    r.Revision - 1,
                    r.Confidence.Value,
                    r.Basis,
                    r.Evidence),
            }).SingleOrDefault();
        if (prior == null)
            return null;
        if (prior.Previous != previous || prior.Kind != kind || prior.Assessment != review)
            throw new ApiError(409, "relationship_conflict");
        return prior.Revision;
    }

    List<LinkReview> IMemoryRecallIndexProjection.ReadReviews(
        LinkTurn newer,
        LinkTurn older,
        Func<string, bool> visible,
        long before,
        int limit) =>
        ReadReviews(newer, older, visible, before, limit);
}
