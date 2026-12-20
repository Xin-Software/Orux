using System.Text.Json;
using System.Text.RegularExpressions;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed record DocumentMatches(
    IReadOnlyList<StoredDocument> Items,
    bool SemanticComplete
);

public sealed partial class RunStore
{
    internal StoredDocument ReadDocument(string owner, string id, long? revision = null)
    {
        lock (writer.Sync)
            return writer.Rows(
                """
                SELECT d.run,d.name,d.personal,v.revision,v.version,v.payload,v.links,v.created
                FROM documents d JOIN document_versions v ON d.id=v.id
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
                    r.GetBoolean(2)
                ),
                owner,
                id,
                revision
            ).SingleOrDefault() ?? throw new ApiError(404, "unknown_document");
    }

    internal IReadOnlyList<StoredDocument> RecallPersonal(string owner, string query, int limit)
    {
        lock (writer.Sync)
            return MatchDocuments(owner, query, true, out _)
                .Select(id => ReadDocument(owner, id))
                .DistinctBy(document => document.RunId)
                .Take(Math.Clamp(limit, 0, 10))
                .ToList();
    }

    internal DocumentMatches SearchDocuments(
        string owner,
        string query,
        string? model,
        float[]? vector,
        bool follow
    )
    {
        lock (writer.Sync)
        {
            List<string> ids = MatchDocuments(owner, query, false, out int exact);
            bool complete = vector != null && RankDocuments(owner, model!, vector, ids, exact);
            List<StoredDocument> items = ids.Distinct().Take(10)
                .Select(id => ReadDocument(owner, id)).ToList();
            if (follow)
                FollowLinks(owner, items);
            return new(items, complete);
        }
    }

    private void FollowLinks(string owner, List<StoredDocument> items)
    {
        var seen = items.Select(item => item.Id).ToHashSet();
        foreach (DocumentLink link in items.SelectMany(item => item.Links).Take(16).ToList())
        {
            if (items.Count >= 12)
                break;
            if (seen.Add(link.Id) && writer.Scalar(
                "SELECT 1 FROM documents WHERE owner=$0 AND id=$1",
                owner,
                link.Id
            ) != null)
                items.Add(ReadDocument(owner, link.Id));
        }
    }

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex DocumentWords();

    private List<string> MatchDocuments(
        string owner,
        string query,
        bool personal,
        out int exact
    )
    {
        List<string> ids = writer.Rows(
            """
            SELECT id FROM documents WHERE owner=$0 AND personal >= $1 AND
            (id=$2 OR run=$2 OR id IN (SELECT id FROM document_exact WHERE value=$2))
            ORDER BY id=$2 DESC,rowid DESC LIMIT 20
            """,
            r => r.GetString(0),
            owner,
            personal,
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
                    WHERE d.owner=$0 AND d.personal >= $1 AND document_search MATCH $2
                    ORDER BY rank,d.rowid DESC LIMIT 20
                    """,
                    r => r.GetString(0),
                    owner,
                    personal,
                    terms
                )
            );
        return ids;
    }
}
