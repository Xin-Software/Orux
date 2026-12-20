using System.Text.Json;
using System.Text.RegularExpressions;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed record DocumentMatches(
    IReadOnlyList<StoredDocument> Items,
    bool SemanticComplete
);

internal sealed record DocumentFilter(string Owner, bool Personal, string? Name = null);

public sealed partial class RunStore
{
    private const string DocumentScope =
        " d.owner=$0 AND d.personal >= $1 AND ($2 IS NULL OR d.name=$2) ";

    internal StoredDocument ReadDocument(string owner, string id, long? revision = null)
    {
        lock (writer.Sync)
            return writer.Rows(
                """
                SELECT d.run,d.name,d.personal,v.revision,v.version,v.payload,v.links,
                    v.created,l.evidence,c.citations
                FROM documents d JOIN document_versions v ON d.id=v.id
                LEFT JOIN learned_documents l ON l.id=v.id AND l.revision=v.revision
                LEFT JOIN reference_citations c ON c.id=v.id AND c.revision=v.revision
                WHERE d.owner=$0 AND d.id=$1 AND v.revision=COALESCE($2,d.revision)
                """,
                r => new StoredDocument(
                    id,
                    r.GetString(0),
                    r.GetInt64(3),
                    r.GetString(1),
                    r.GetInt32(4),
                    JsonSerializer.Deserialize<JsonElement>(r.GetString(5)),
                    JsonSerializer.Deserialize<DocumentLink[]>(r.GetString(6))!,
                    r.GetString(7),
                    r.GetBoolean(2),
                    r.IsDBNull(8) ? null : JsonSerializer.Deserialize<string[]>(r.GetString(8)),
                    r.IsDBNull(9) ? null : JsonSerializer.Deserialize<SourceReference[]>(
                        r.GetString(9)
                    )
                ),
                owner,
                id,
                revision
            ).SingleOrDefault() ?? throw new ApiError(404, "unknown_document");
    }

    internal IReadOnlyList<StoredDocument> RecallPersonal(string owner, string query, int limit)
    {
        lock (writer.Sync)
            return MatchDocuments(new(owner, true), query, out _)
                .Select(id => ReadDocument(owner, id))
                .DistinctBy(document => document.RunId)
                .Take(Math.Clamp(limit, 0, 10))
                .ToList();
    }

    internal DocumentMatches SearchDocuments(
        DocumentFilter filter,
        string query,
        string? model,
        float[]? vector,
        bool follow,
        CancellationToken cancellation
    )
    {
        VectorRanking ranking = vector == null ? new([], false) :
            RankDocuments(filter, model!, vector, cancellation);
        lock (writer.Sync)
        {
            string owner = filter.Owner;
            List<string> ids = MatchDocuments(filter, query, out int exact);
            // Edits can race with scoring. Never use an old score for a new revision.
            string[] current = ranking.Matches.Where(
                m => CurrentDocument(filter, m.Id) == m.Revision
            ).Select(m => m.Id).ToArray();
            bool complete = ranking.Complete && current.Length == ranking.Matches.Length;
            MergeRanks(ids, exact, current);
            List<StoredDocument> items = ids.Distinct().Take(10)
                .Select(id => ReadDocument(owner, id)).ToList();
            if (follow)
                FollowLinks(filter, items);
            return new(items, complete);
        }
    }

    private long? CurrentDocument(DocumentFilter filter, string id) => (long?)writer.Scalar(
        "SELECT d.revision FROM documents d WHERE " + DocumentScope + "AND d.id=$3",
        filter.Owner,
        filter.Personal,
        filter.Name,
        id
    );

    private void FollowLinks(DocumentFilter filter, List<StoredDocument> items)
    {
        var seen = items.Select(item => item.Id).ToHashSet();
        foreach (DocumentLink link in items.SelectMany(item => item.Links).Take(16).ToList())
        {
            if (items.Count >= 12)
                break;
            if (seen.Add(link.Id) && CurrentDocument(filter, link.Id) != null)
                items.Add(ReadDocument(filter.Owner, link.Id));
        }
    }

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex DocumentWords();

    private List<string> MatchDocuments(
        DocumentFilter filter,
        string query,
        out int exact
    )
    {
        List<string> ids = writer.Rows(
            "SELECT id FROM documents d WHERE " + DocumentScope +
            """
            AND (id=$3 OR run=$3 OR id IN (SELECT id FROM document_exact WHERE value=$3))
            ORDER BY id=$3 DESC,rowid DESC LIMIT 20
            """,
            r => r.GetString(0),
            filter.Owner,
            filter.Personal,
            filter.Name,
            query
        );
        exact = ids.Count;
        string terms = string.Join(
            " OR ",
            DocumentWords().Matches(query).Select(m => m.Value)
                .Distinct(StringComparer.OrdinalIgnoreCase).Take(32).Select(word => $"\"{word}\"")
        );
        if (terms.Length != 0)
            ids.AddRange(
                writer.Rows(
                    """
                    SELECT d.id FROM documents d JOIN document_search s ON s.rowid=d.rowid
                    WHERE document_search MATCH $3 AND
                    """ + DocumentScope + "ORDER BY rank,d.rowid DESC LIMIT 20",
                    r => r.GetString(0),
                    filter.Owner,
                    filter.Personal,
                    filter.Name,
                    terms
                )
            );
        return ids;
    }
}
