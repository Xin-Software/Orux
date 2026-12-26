using System.Text.RegularExpressions;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed class MemoryRecall(
    DocumentQueries Documents)
{
    internal OperatorMemory[] Recall(string text, int limit)
    {
        if (limit == 0)
            return [];
        string[] terms = Regex.Matches(text, @"[\p{L}\p{N}]+")
            .Select(match => match.Value.ToLowerInvariant())
            .Where(term => term.Length is >= 3 and <= 64)
            .Distinct().Take(12).ToArray();
        IEnumerable<OperatorMemory> exact = terms.Where(term => term.Length == 32)
            .SelectMany(term => Documents.SearchMemories("local", "", term, 0).Items);
        IEnumerable<OperatorMemory> matches = terms
            .SelectMany(term => Documents.SearchMemories("local", term, null, 0).Items)
            .GroupBy(item => item.RunId)
            .OrderByDescending(group => group.Count())
            .Select(group => group.First());
        return exact.Concat(matches).DistinctBy(item => item.RunId).Take(limit).ToArray();
    }
}
