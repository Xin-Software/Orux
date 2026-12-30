using System.Text.RegularExpressions;

namespace Orux.Application.Documents;

internal sealed record DocumentFilter(string Owner, bool Personal, string? Name = null);

public sealed partial class DocumentLibrary
{
    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    internal static partial Regex DocumentWords();

    internal List<string> MatchDocuments(DocumentFilter filter, string query, out int exact) =>
        documentData.MatchDocuments(filter, query, out exact);
}
