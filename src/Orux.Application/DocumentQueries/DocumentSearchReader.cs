using Orux.Core;

namespace Orux.Application.DocumentQueries;

internal sealed partial class DocumentSearchReader(
    IDocumentReader documents,
    IProjectionScope scope)
{
    internal DocumentMatches SearchDocuments(
        DocumentFilter filter,
        string query,
        string? model,
        float[]? vector,
        bool follow,
        CancellationToken cancellation)
    {
        VectorRanking ranking = vector == null ? new([], false) :
            RankDocuments(filter, model!, vector, cancellation);
        return scope.Read<DocumentMatches>(() =>
        {
            string owner = filter.Owner;
            List<string> ids = documents.MatchDocuments(filter, query, out int exact);
            // Edits can race with scoring. Never use an old score for a new revision.
            string[] current = ranking.Matches.Where(
                m => documents.CurrentDocument(filter, m.Id) == m.Revision)
                .Select(m => m.Id).ToArray();
            bool complete = ranking.Complete && current.Length == ranking.Matches.Length;
            MergeRanks(ids, exact, current);
            List<StoredDocument> items = ids.Distinct().Take(10)
                .Select(id => documents.RequireDocument(owner, id)).ToList();
            if (follow)
                FollowLinks(filter, items);
            return new(items, complete);
        });
    }

    private void FollowLinks(DocumentFilter filter, List<StoredDocument> items)
    {
        var seen = items.Select(item => item.Id).ToHashSet();
        foreach (DocumentLink link in items.SelectMany(item => item.Links).Take(16).ToList())
        {
            if (items.Count >= 12)
                break;
            if (seen.Add(link.Id) && documents.CurrentDocument(filter, link.Id) != null)
                items.Add(documents.RequireDocument(filter.Owner, link.Id));
        }
    }
}
