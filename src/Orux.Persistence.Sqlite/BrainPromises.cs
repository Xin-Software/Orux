using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private const string ReviewPrefix = " review ";

    private static bool IsReview(string id) =>
        id.StartsWith(ReviewPrefix, StringComparison.Ordinal);

    private void InitializePromises() => writer.Exec(
        """
        CREATE TABLE IF NOT EXISTS brain_promises(
            id TEXT PRIMARY KEY,thread TEXT NOT NULL,source TEXT NOT NULL,
            proposal TEXT NOT NULL,created TEXT NOT NULL,
            state TEXT NOT NULL DEFAULT 'open',delivery TEXT,closed TEXT,
            observation TEXT,observed TEXT,evaluation TEXT,evaluated TEXT
        );
        CREATE INDEX IF NOT EXISTS promise_pending ON brain_promises(observation)
            WHERE state!='released' AND observation IS NULL;
        """
    );

    internal object RecordPromise(string id, BrainPromise promise) => writer.Write(
        () =>
        {
            BrainReceipt source = writer.Rows(
                InboxColumns + "WHERE event=$0 AND state='handled'",
                Receipt,
                id
            ).SingleOrDefault() ?? throw new ApiError(404, "unknown_source");
            InsertPromise(source, promise);
            writer.AfterCommit(Wake);
            return Promises(id).Single();
        }
    );

    private void InsertPromise(BrainReceipt source, BrainPromise promise)
    {
        string proposal = JsonSerializer.Serialize(promise, JsonSerializerOptions.Web);
        Catalog.Secrets.Reject(promise.Objective);
        Catalog.Secrets.Reject(promise.Criteria);
        Catalog.Secrets.Reject(promise.Prediction ?? "");
        Catalog.Secrets.Reject(promise.EventId ?? promise.RunId ?? "");
        if (writer.Exec(
            """
            INSERT INTO brain_promises(id,thread,source,proposal,created)
            VALUES($0,$1,$2,$3,$4) ON CONFLICT(id) DO NOTHING
            """,
            source.EventId,
            source.ConversationId,
            source.RunId,
            proposal,
            Now()
        ) == 0 && writer.Scalar(
            "SELECT 1 FROM brain_promises WHERE id=$0 AND proposal=$1",
            source.EventId,
            proposal
        ) == null)
            throw new ApiError(409, "idempotency_conflict");
    }

    private void SettlePromise(BrainReceipt pending, BrainDisposition disposition)
    {
        if (disposition.Promise != null || disposition.ResolvePromise != null)
        {
            if (pending.EventId.Contains(' '))
                throw new ApiError(403, "forbidden");
            if (disposition.Promise != null)
                InsertPromise(pending, disposition.Promise);
            if (disposition.ResolvePromise is { } id)
                ConfirmDelivery(id, pending, "open");
        }
        if (IsReview(pending.EventId) && disposition.State == "handled")
            ConfirmDelivery(pending.EventId[ReviewPrefix.Length..], pending, "queued");
    }

    private void ConfirmDelivery(string id, BrainReceipt receipt, string state)
    {
        if (writer.Exec(
            """
            UPDATE brain_promises SET state='delivered',delivery=$0,closed=$1
            WHERE id=$2 AND thread=$3 AND state=$4
            """,
            receipt.EventId,
            Now(),
            id,
            receipt.ConversationId,
            state
        ) != 1)
            throw new ApiError(409, "promise_conflict");
    }

    private object? ReviewDetails(string id) =>
        IsReview(id) ? Promises(id[ReviewPrefix.Length..]).Single() : null;

    internal object[] Promises(string? id, long offset = 0)
    {
        lock (writer.Sync)
            return writer.Rows<object>(
                """
                SELECT p.id,p.thread,p.source,p.proposal,p.created,p.state,p.delivery,p.closed,
                    p.observation,p.observed,p.evaluation,p.evaluated,i.state,i.run
                FROM brain_promises p LEFT JOIN brain_inbox i ON i.event=$0||p.id
                WHERE $1 IS NULL OR p.id=$1 ORDER BY p.rowid LIMIT 100 OFFSET $2
                """,
                row => new
                {
                    id = row.GetString(0),
                    conversationId = row.GetString(1),
                    sourceRunId = row.GetString(2),
                    promise = JsonSerializer.Deserialize<JsonElement>(row.GetString(3)),
                    created = row.GetString(4),
                    state = row.GetString(5),
                    delivery = Text(row, 6),
                    closed = Text(row, 7),
                    observation = JsonSerializer.Deserialize<JsonElement>(Text(row, 8) ?? "null"),
                    observed = Text(row, 9),
                    evaluation = Text(row, 10),
                    evaluated = Text(row, 11),
                    reviewState = Text(row, 12),
                    reviewRunId = Text(row, 13),
                },
                ReviewPrefix,
                id,
                offset
            ).ToArray();
    }

    internal object EvaluatePromise(string id, string outcome) => writer.Write(
        () =>
        {
            if (outcome is not ("confirmed" or "contradicted"))
                throw new ApiError(422, "invalid_evaluation");
            if (writer.Exec(
                """
                UPDATE brain_promises SET evaluation=$0,evaluated=$1
                WHERE id=$2 AND observation IS NOT NULL AND evaluation IS NULL
                AND json_extract(proposal,'$.prediction') IS NOT NULL
                """,
                outcome,
                Now(),
                id
            ) == 0)
                throw new ApiError(409, "prediction_unresolved_or_closed");
            return Promises(id).Single();
        }
    );

    internal object ReleasePromise(string id) => writer.Write(
        () =>
        {
            if (writer.Exec(
                """
                UPDATE brain_promises SET state='released',closed=$0
                WHERE id=$1 AND (state='open' OR (state='queued' AND EXISTS(
                    SELECT 1 FROM brain_inbox WHERE event=$2 AND state NOT IN
                    ('running','uncertain'))))
                """,
                Now(),
                id,
                ReviewPrefix + id
            ) == 0)
                throw new ApiError(409, "promise_conflict");
            writer.Exec(
                """
                UPDATE brain_inbox SET state='ignored',reason='released'
                WHERE event=$0 AND state IN ('queued','deferred')
                """,
                ReviewPrefix + id
            );
            return Promises(id).Single();
        }
    );
}
