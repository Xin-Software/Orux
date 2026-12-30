using static Orux.Application.Exploration.LinkRevision;
using Orux.Core;
using System.Text.Json.Nodes;
using System.Text.Json;

namespace Orux.Application.Recall;

internal sealed class RelationshipHistory(
    Catalog Catalog,
    IRelationshipStore relationshipData)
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
        (long)relationshipData.ReadLatestReview(newer, older)!;

    internal void SaveAssessment(string item, long a, long b, LinkAssessment assessment) =>
        relationshipData.SaveAssessment(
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

    internal long? ReplayLink(
        string item,
        long newer,
        long older,
        string previous,
        string kind,
        LinkAssessment? review)
    {
        var prior =
            relationshipData.ReplayLink(item, newer, older).Select(r => new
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
}
