using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class MemoryRecallIndex
{
    internal sealed record Candidate(
        string Category,
        int Rank,
        BrainEvidence Source,
        object Content);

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
