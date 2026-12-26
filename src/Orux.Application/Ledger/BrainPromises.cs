namespace Orux.Application.Ledger;

internal sealed partial class BrainInbox
{
    internal const string ReviewPrefix = SubjectKeys.ReviewPrefix;

    internal const string ReconsiderPrefix = " reconsider ";

    internal static bool Reconsidering(string id) =>
        id.StartsWith(ReconsiderPrefix, StringComparison.Ordinal);

    internal static string ReviewId(string id) =>
        id[(Reconsidering(id) ? ReconsiderPrefix.Length : ReviewPrefix.Length)..];

    internal static bool IsReview(string id) =>
        id.StartsWith(ReviewPrefix, StringComparison.Ordinal) || Reconsidering(id);
}
