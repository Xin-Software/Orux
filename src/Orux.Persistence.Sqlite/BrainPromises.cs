using System.Text.Json;
using Orux.Core;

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

    internal object RecordPromise(
        string id,
        BrainPromise promise,
        string? sourceEventId = null) =>
        services.Commitments.RecordPromise(id, promise, sourceEventId);

    internal object[] RecordObligations(string runId, JsonElement obligations) =>
        services.Commitments.RecordObligations(runId, obligations);

    internal object? ReviewDetails(string id) =>
        services.Commitments.ReviewDetails(id);

    internal object[] Promises(string? id, long offset = 0, int limit = 100) =>
        services.Commitments.Promises(id, offset, limit);

    internal object EvaluatePromise(string id, string outcome) =>
        services.Commitments.EvaluatePromise(id, outcome);

    internal object ReleasePromise(string id) =>
        services.Commitments.ReleasePromise(id);
}
