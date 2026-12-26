using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    internal const string ReviewPrefix = " review ";

    internal const string ReconsiderPrefix = " reconsider ";

    internal static bool Reconsidering(string id) =>
        id.StartsWith(ReconsiderPrefix, StringComparison.Ordinal);

    internal static string ReviewId(string id) =>
        id[(Reconsidering(id) ? ReconsiderPrefix.Length : ReviewPrefix.Length)..];

    internal static bool IsReview(string id) =>
        id.StartsWith(ReviewPrefix, StringComparison.Ordinal) || Reconsidering(id);

    private void InitializePromises() => writer.Execute(
        """
        CREATE TABLE IF NOT EXISTS brain_promises(
            id TEXT PRIMARY KEY,thread TEXT NOT NULL,source TEXT NOT NULL,
            proposal TEXT NOT NULL,created TEXT NOT NULL,
            state TEXT NOT NULL DEFAULT 'open',delivery TEXT,closed TEXT,
            observation TEXT,observed TEXT,evaluation TEXT,evaluated TEXT
        );
        CREATE INDEX IF NOT EXISTS promise_source ON brain_promises(source);
        CREATE INDEX IF NOT EXISTS promise_pending ON brain_promises(observation)
            WHERE state!='released' AND observation IS NULL;
        """ + ForecastView);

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
