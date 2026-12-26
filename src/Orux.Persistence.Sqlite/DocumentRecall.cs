using System.Text.Json;
using System.Text.RegularExpressions;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed record DocumentMatches(
    IReadOnlyList<StoredDocument> Items,
    bool SemanticComplete);

internal sealed record DocumentFilter(string Owner, bool Personal, string? Name = null);

public sealed partial class RunStore
{
    internal StoredDocument ReadDocument(string owner, string id, long? revision = null)
    {
        lock (writer.Sync)
            return writer.Document.Documents.ReadDocument(owner, id, revision)
                .Select(r => new StoredDocument(
                    id,
                    r.Run,
                    r.Revision,
                    r.Name,
                    r.Version,
                    JsonSerializer.Deserialize<JsonElement>(r.Payload),
                    JsonSerializer.Deserialize<DocumentLink[]>(r.Links)!,
                    r.Created,
                    r.Personal,
                    r.Evidence is null ? null : JsonSerializer.Deserialize<string[]>(r.Evidence!),
                    r.Citations is null ? null : JsonSerializer.Deserialize<SourceReference[]>(
        r.Citations!))).SingleOrDefault() ?? throw new ApiError(404, "unknown_document");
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
        CancellationToken cancellation)
    {
        VectorRanking ranking = vector == null ? new([], false) :
            RankDocuments(filter, model!, vector, cancellation);
        lock (writer.Sync)
        {
            string owner = filter.Owner;
            List<string> ids = MatchDocuments(filter, query, out int exact);
            // Edits can race with scoring. Never use an old score for a new revision.
            string[] current = ranking.Matches.Where(
                m => CurrentDocument(filter, m.Id) == m.Revision).Select(m => m.Id).ToArray();
            bool complete = ranking.Complete && current.Length == ranking.Matches.Length;
            MergeRanks(ids, exact, current);
            List<StoredDocument> items = ids.Distinct().Take(10)
                .Select(id => ReadDocument(owner, id)).ToList();
            if (follow)
                FollowLinks(filter, items);
            return new(items, complete);
        }
    }

    private long? CurrentDocument(DocumentFilter filter, string id) =>
        (long?)writer.Document.Documents.ReadCurrentDocument(
                                filter.Owner,
                                filter.Personal,
                                filter.Name,
                                id);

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
        out int exact)
    {
        List<string> ids = writer.Document.Documents.MatchDocumentsId(
                               filter.Owner,
                               filter.Personal,
                               filter.Name,
                               query);
        exact = ids.Count;
        string terms = string.Join(
            " OR ",
            DocumentWords().Matches(query).Select(m => m.Value)
                .Distinct(StringComparer.OrdinalIgnoreCase).Take(32).Select(word => $"\"{word}\""));
        if (terms.Length != 0)
            ids.AddRange(
                writer.Document.Documents.MatchDocuments(
                    filter.Owner,
                    filter.Personal,
                    filter.Name,
                    terms));
        return ids;
    }
}
