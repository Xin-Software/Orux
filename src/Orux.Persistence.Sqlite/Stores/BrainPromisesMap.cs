namespace Orux.Persistence.Sqlite;

internal sealed class BrainPromisesMap(SqliteWriteContext db)
{
    internal sealed class CallForecastsRow
    {
        internal string? TaskKey { get; init; }
        internal string? Evaluation { get; init; }
        internal long? Reported { get; init; }
        internal string? Intention { get; init; }
        internal string? CommandComparison { get; init; }
        internal string? DesiredOutcome { get; init; }
        internal string? Procedure { get; init; }
        internal string Id { get; init; } = null!;
        internal string Created { get; init; } = null!;
        internal string Prediction { get; init; } = null!;
        internal long Confidence { get; init; }
        internal string Criteria { get; init; } = null!;
    }

    internal sealed class PromisesRow
    {
        internal string? Delivery { get; init; }
        internal string? Closed { get; init; }
        internal string? Observation { get; init; }
        internal string? Observed { get; init; }
        internal string? Evaluation { get; init; }
        internal string? Evaluated { get; init; }
        internal string? ReviewState { get; init; }
        internal string? ReviewRun { get; init; }
        internal string? Event { get; init; }
        internal string? ReconsiderState { get; init; }
        internal string? ReconsiderRun { get; init; }
        internal string? Call { get; init; }
        internal string? TaskKey { get; init; }
        internal string? Child { get; init; }
        internal string? CommandComparison { get; init; }
        internal string? TaskState { get; init; }
        internal string Id { get; init; } = null!;
        internal string Thread { get; init; } = null!;
        internal string Source { get; init; } = null!;
        internal string Proposal { get; init; } = null!;
        internal string Created { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal sealed class RelatedPredictionsRow
    {
        internal string? Evaluation { get; init; }
        internal string? Observation { get; init; }
        internal string? DesiredOutcome { get; init; }
        internal string Id { get; init; } = null!;
        internal string Prediction { get; init; } = null!;
        internal long Confidence { get; init; }
    }

    internal sealed class OutstandingObligationsRow
    {
        internal string? ReviewAt { get; init; }
        internal string? Focus { get; init; }
        internal string Id { get; init; } = null!;
        internal string Objective { get; init; } = null!;
        internal string Kind { get; init; } = null!;
        internal string Thread { get; init; } = null!;
        internal string Event { get; init; } = null!;
    }

    internal sealed class QueueReviewsRow
    {
        internal string? Observation { get; init; }
        internal string? Kind { get; init; }
        internal string Id { get; init; } = null!;
        internal string Thread { get; init; } = null!;
        internal string Objective { get; init; } = null!;
        internal bool Reconsider { get; init; }
        internal string Version { get; init; } = null!;
        internal string Event { get; init; } = null!;
    }

    internal sealed class ActivePredictionsRow
    {
        internal string Id { get; init; } = null!;
        internal string Proposal { get; init; } = null!;
    }

    internal List<ActivePredictionsRow> ActivePredictions(
        string eventId,
        string conversationId,
        string? subject) =>
        db.Query<ActivePredictionsRow>(
            """
            SELECT b.id,b.proposal FROM brain_promises b
            LEFT JOIN pending_obligations p ON p.id=b.id
            WHERE b.evaluation IS NULL AND b.observation IS NULL AND b.state!='released'
              AND json_extract(b.proposal,'$.prediction') IS NOT NULL
              AND (json_extract(b.proposal,'$.eventId')=@eventId
                OR p.focus=@subject OR (p.thread=@conversationId AND p.focus IS NULL AND
                @subject IS NULL))
            ORDER BY json_extract(b.proposal,'$.eventId')=@eventId DESC,b.rowid DESC LIMIT 8
            """,
            new { eventId, conversationId, subject });

    internal List<CallForecastsRow> CallForecasts(string run, string call) =>
        db.Query<CallForecastsRow>(
            """
            SELECT p.id,created, json_extract(proposal,'$.prediction') AS Prediction,
                json_extract(proposal,'$.confidence') AS Confidence, json_extract(proposal,
                '$.criteria') AS Criteria, json_extract(proposal,'$.action.key') AS TaskKey,
                evaluation,f.reported, json_extract(proposal,'$.intention') AS Intention,
                f.command_comparison AS CommandComparison, json_extract(proposal,
                '$.procedure') AS Procedure, json_extract(proposal,'$.desiredOutcome') AS
                DesiredOutcome FROM brain_promises p JOIN action_observations f ON f.id=p.id
            WHERE p.source=@run AND f.call=@call ORDER BY p.rowid LIMIT 4
            """,
            new { run, call });

    internal object? GetEvaluationById(string id) =>
        db.Scalar("SELECT evaluation FROM brain_promises WHERE id=@id", new { id });

    internal object? GetObservationById(string id) =>
        db.Scalar("SELECT observation FROM brain_promises WHERE id=@id", new { id });

    internal List<OutstandingObligationsRow> OutstandingObligations(
        string? thread,
        int limit) =>
        db.Query<OutstandingObligationsRow>(
            """
            SELECT id, json_extract(proposal,'$.objective') AS Objective,
                json_extract(proposal,'$.reviewAt') AS ReviewAt,
                coalesce(json_extract(proposal,'$.kind'),'intention') AS Kind,thread,event,
                focus
            FROM pending_obligations WHERE @thread IS NULL OR thread=@thread
            ORDER BY json_extract(proposal,'$.reviewAt') NULLS LAST,seq LIMIT @limit
            """,
            new { thread, limit });

    internal List<PromisesRow> Promises(
        string reviewPrefix,
        string? id,
        long offset,
        string reconsiderPrefix,
        int limit) =>
        db.Query<PromisesRow>(
            """
            SELECT p.id,p.thread,p.source,p.proposal,p.created,p.state,p.delivery,p.closed,
                p.observation,p.observed,p.evaluation,p.evaluated, i.state AS ReviewState,
                coalesce(i.run,d.run) AS ReviewRun,o.event, l.state AS ReconsiderState,
                coalesce(l.run,t.run) AS ReconsiderRun,
                f.call, f.task_key AS TaskKey,f.child, f.state AS TaskState,
                f.command_comparison AS CommandComparison FROM brain_promises p LEFT JOIN
                brain_inbox i ON i.event=@reviewPrefix||p.id
            LEFT JOIN brain_origins o ON o.run=p.source
            LEFT JOIN brain_inbox l ON l.event=@reconsiderPrefix||p.id
            LEFT JOIN discovery_items d ON d.reason='prediction' AND d.reference=i.event
            LEFT JOIN discovery_items t ON t.reason='prediction' AND t.reference=l.event
            LEFT JOIN action_observations f ON f.id=p.id
            WHERE @id IS NULL OR p.id=@id ORDER BY p.rowid LIMIT @limit OFFSET @offset
            """,
            new { reviewPrefix, id, offset, reconsiderPrefix, limit });

    internal List<QueueReviewsRow> QueueReviews(string now, string reviewPrefix) =>
        db.Query<QueueReviewsRow>(
            """
            SELECT p.id,p.thread, json_extract(p.proposal,'$.objective') AS Objective, CASE
                WHEN e.event IS NOT NULL THEN json_object(
                    'eventId',e.event,'runId',e.run,'state',e.state,'message',e.message)
                WHEN r.id IS NOT NULL THEN json_object('runId',r.id,'state',r.state)
                WHEN f.id IS NOT NULL THEN json_object('callId',f.call,'runId',f.child,
            'state',f.state,'exitCode',CASE WHEN f.task_key IS NULL THEN f.exit_code END,
            'reported',json(CASE WHEN f.reported IS NOT NULL THEN 'true' ELSE 'false' END),
                    'error',f.error,'commandComparison',f.command_comparison) END AS Observation,
                p.state IN ('delivered','reviewed') AND p.evaluation IS NULL
                    AND json_extract(p.proposal,'$.prediction') IS NOT NULL AS Reconsider,
                src.version, json_extract(p.proposal,'$.kind') AS Kind,o.event
            FROM brain_promises p JOIN runs src ON src.id=p.source
            JOIN brain_origins o ON o.run=p.source
            LEFT JOIN brain_inbox e ON e.event=json_extract(p.proposal,'$.eventId')
                AND e.state='handled'
            LEFT JOIN runs r ON r.id=json_extract(p.proposal,'$.runId')
                AND r.owner='local' AND r.state IN ('completed','failed','cancelled')
            LEFT JOIN action_observations f ON f.id=p.id AND
                (f.state IN ('completed','failed','cancelled','not_admitted'))
            WHERE p.state!='released' AND p.observation IS NULL
            AND (p.state!='queued' OR EXISTS(
                SELECT 1 FROM brain_inbox WHERE event=@reviewPrefix||p.id AND attempts=0
            ))
            AND ((p.state='open' AND json_extract(p.proposal,'$.reviewAt')<=@now)
                OR e.event IS NOT NULL OR r.id IS NOT NULL OR f.id IS NOT NULL)
            ORDER BY p.rowid LIMIT 32
            """,
            new { now, reviewPrefix });

    internal long? ReadInsertPromise(string id, string proposal, string eventId) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_promises p JOIN brain_origins o ON o.run=p.source
            WHERE p.id=@id AND p.proposal=@proposal AND o.event=@eventId
            """,
            new { id, proposal, eventId });

    internal object? ReadOfferReview(string id) =>
        db.Scalar(
            """
            SELECT o.event FROM brain_promises p JOIN brain_origins o ON p.source=o.run
            JOIN focus_episodes e ON e.event=o.event WHERE p.id=@id
            """,
            new { id });

    internal object? ReadResourcePressure() =>
        db.Scalar(
            """
            SELECT min(json_extract(proposal,'$.reviewAt')) FROM pending_obligations
            """);

    internal long ReadResourcePressureCount() =>
        db.Scalar<long>("SELECT count(*) FROM pending_obligations");

    internal object? ReadStimulusKind(string id) =>
        db.Scalar(
            """
            SELECT json_extract(proposal,'$.prediction') FROM brain_promises WHERE id=@id
            """,
            new { id });

    internal List<RelatedPredictionsRow> RelatedPredictions(string eventId) =>
        db.Query<RelatedPredictionsRow>(
            """
            SELECT id, json_extract(proposal,'$.prediction') AS Prediction,
                json_extract(proposal,'$.confidence') AS Confidence,
                evaluation, substr(observation,1,256) AS Observation, json_extract(proposal,
                '$.desiredOutcome') AS DesiredOutcome FROM brain_promises p JOIN brain_origins
                o ON o.run=p.source
            WHERE o.event=@eventId AND p.id!=@eventId AND json_extract(proposal,'$.prediction')
                IS NOT NULL
            ORDER BY p.rowid LIMIT 16
            """,
            new { eventId });

    internal List<string> Responsibilities(string id) =>
        db.Query<string>(
            """
            SELECT id FROM pending_obligations WHERE focus=@id ORDER BY seq LIMIT 16
            """,
            new { id });

    internal int InsertPromise(
        string id,
        string thread,
        string? source,
        string proposal,
        string now) =>
        db.Execute(
            """
            INSERT INTO brain_promises(id,thread,source,proposal,created)
            VALUES(@id,@thread,@source,@proposal,@now) ON CONFLICT(id) DO NOTHING
            """,
            new { id, thread, source, proposal, now });

    internal int UpdateConfirmDelivery(
        string eventId,
        string closed,
        string id,
        string conversationId,
        string state) =>
        db.Execute(
            """
            UPDATE brain_promises SET
                state=CASE WHEN json_extract(proposal,'$.kind')='expectation'
                    THEN 'reviewed' ELSE 'delivered' END,
                delivery=CASE WHEN json_extract(proposal,'$.kind')='expectation'
                    THEN NULL ELSE @eventId END,closed=@closed
            WHERE id=@id AND thread=@conversationId AND state=@state
                AND (@state='queued' OR json_extract(proposal,'$.kind') IS NOT 'expectation')
            """,
            new { eventId, closed, id, conversationId, state });

    internal int UpdateEvaluatePrediction(string outcome, string evaluated, string id) =>
        db.Execute(
            """
            UPDATE brain_promises SET evaluation=@outcome,evaluated=@evaluated
            WHERE id=@id AND state!='released' AND observation IS NOT NULL AND evaluation IS
                NULL
            AND json_extract(proposal,'$.prediction') IS NOT NULL
            """,
            new { outcome, evaluated, id });

    internal int UpdateQueueReview(string itemId) =>
        db.Execute(
            """
            UPDATE brain_promises SET state='queued' WHERE id=@itemId AND state='open'
            """,
            new { itemId });

    internal int UpdateQueueReviewObservation(string observation, string now, string itemId) =>
        db.Execute(
            """
            UPDATE brain_promises SET observation=@observation,observed=@now WHERE id=@itemId
            """,
            new { observation, now, itemId });

    internal int UpdateReleasePromise(
        string now,
        string id,
        string reviewEvent,
        string reconsiderEvent) =>
        db.Execute(
            """
            UPDATE brain_promises SET state='released',closed=coalesce(closed,@now)
            WHERE id=@id AND NOT EXISTS(SELECT 1 FROM discovery_items
                WHERE reason='prediction' AND reference IN (@reviewEvent,@reconsiderEvent)
                AND state IN ('running','uncertain'))
            AND (state='open' OR (state='queued' AND EXISTS(
                SELECT 1 FROM brain_inbox WHERE event=@reviewEvent AND state NOT IN
                ('running','uncertain'))) OR (state IN ('reviewed','delivered')
                AND evaluation IS NULL AND json_extract(proposal,'$.prediction') IS NOT NULL
                AND NOT EXISTS(SELECT 1 FROM brain_inbox WHERE event=@reconsiderEvent
                    AND state IN ('running','uncertain'))))
            """,
            new { now, id, reviewEvent, reconsiderEvent });
}
