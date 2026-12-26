using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class MemoryQueries
{
    internal sealed record Candidate(
        string Category,
        int Rank,
        BrainEvidence Source,
        object Content);

    internal object Candidates(string query, DocumentMatches matches, int limit)
    {
        lock (writer.Sync)
            return new
            {
                matches.SemanticComplete,
                Items = FitEvidence(RankedEvidence(query, matches, limit), limit * 3),
            };
    }

    internal Candidate[] RankedEvidence(string query, DocumentMatches matches, int limit)
    {
        if (limit == 0)
            return [];
        IEnumerable<Candidate> notes = RecallQueries.Recall(query, limit).Select(
            (m, i) => new Candidate("note", i + 1, new(m.RunId, m.Revision), m));
        IEnumerable<Candidate> documents = matches.Items
            .DistinctBy(d => (d.Id, d.Revision))
            .Where(d => Documents.CurrentDocument(new("local", true), d.Id) == d.Revision)
            .Take(limit)
            .Select(
                (d, i) => new Candidate("document", i + 1, new(d.RunId, d.Revision, d.Id), d));
        IEnumerable<Candidate> beliefs = Learning.RecallBeliefs(query, limit).Select(
            (b, i) => new Candidate("belief", i + 1, new(b.Run, 1, BeliefId: b.Id), b));
        return notes.Concat(documents).Concat(beliefs).ToArray();
    }

    internal static Candidate[] SelectEvidence(Candidate[] candidates, int limit, string order)
    {
        if (order.Length == 0)
            return FitEvidence(candidates, limit);
        string[] categories = order.Split(',', StringSplitOptions.TrimEntries);
        if (categories.Any(c => c is not ("document" or "note" or "belief" or "dialogue"))
            || categories.Distinct().Count() != categories.Length)
            throw new ApiError(422, "invalid_evidence_order");
        IEnumerable<Candidate> selection = candidates
            .Where(c => categories.Contains(c.Category))
            .OrderBy(c => c.Rank).ThenBy(c => Array.IndexOf(categories, c.Category));
        return FitEvidence(selection, limit);
    }

    internal static T[] FitEvidence<T>(
        IEnumerable<T> candidates,
        int limit,
        int maximumBytes = int.MaxValue)
    {
        int remaining = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes) / 8;
        remaining = Math.Min(remaining, maximumBytes);
        List<T> result = [];
        foreach (T candidate in candidates)
        {
            if (result.Count == limit)
                break;
            int bytes = JsonSerializer.SerializeToUtf8Bytes(candidate).Length + 1;
            if (bytes > remaining)
                continue;
            remaining -= bytes;
            result.Add(candidate);
        }
        return result.ToArray();
    }
}
