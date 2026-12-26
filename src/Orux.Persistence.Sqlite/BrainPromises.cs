namespace Orux.Persistence.Sqlite;

internal sealed partial class BrainOperations
{
    internal const string ReviewPrefix = " review ";

    internal const string ReconsiderPrefix = " reconsider ";

    internal static bool Reconsidering(string id) =>
        id.StartsWith(ReconsiderPrefix, StringComparison.Ordinal);

    internal static string ReviewId(string id) =>
        id[(Reconsidering(id) ? ReconsiderPrefix.Length : ReviewPrefix.Length)..];

    internal static bool IsReview(string id) =>
        id.StartsWith(ReviewPrefix, StringComparison.Ordinal) || Reconsidering(id);
}
