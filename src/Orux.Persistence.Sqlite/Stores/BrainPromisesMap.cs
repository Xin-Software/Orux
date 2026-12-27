namespace Orux.Persistence.Sqlite;

[LedgerTable("BrainPromises")]
internal sealed partial class SqlitePromiseStore
{
    public List<ActivePredictionsProjection> ActivePredictions(
        string eventId,
        string conversationId,
        string? subject) =>
        db.Query<ActivePredictionsProjection>(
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

    public List<CallForecastsProjection> CallForecasts(string run, string call) =>
        db.Query<CallForecastsProjection>(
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

    public string? GetEvaluationById(string id) =>
        db.Scalar<string>("SELECT evaluation FROM brain_promises WHERE id=@id", new { id });

    public string? GetObservationById(string id) =>
        db.Scalar<string>("SELECT observation FROM brain_promises WHERE id=@id", new { id });

    public List<OutstandingObligationsProjection> OutstandingObligations(
        string? thread,
        int limit) =>
        db.Query<OutstandingObligationsProjection>(
            """
            SELECT id, json_extract(proposal,'$.objective') AS Objective,
                json_extract(proposal,'$.reviewAt') AS ReviewAt,
                coalesce(json_extract(proposal,'$.kind'),'intention') AS Kind,thread,event,
                focus
            FROM pending_obligations WHERE @thread IS NULL OR thread=@thread
            ORDER BY json_extract(proposal,'$.reviewAt') NULLS LAST,seq LIMIT @limit
            """,
            new { thread, limit });

    public List<PromisesProjection> Promises(
        string reviewPrefix,
        string? id,
        long offset,
        string reconsiderPrefix,
        int limit) =>
        db.Query<PromisesProjection>(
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

    public List<QueueReviewsProjection> QueueReviews(string now, string reviewPrefix) =>
        db.Query<QueueReviewsProjection>(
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

    public Commitment? Load(string id) =>
        db.Query<Commitment>(
            """
            SELECT p.id AS Id,o.event AS Event,p.proposal AS Proposal FROM brain_promises p
            JOIN brain_origins o ON o.run=p.source WHERE p.id=@id
            """,
            new { id }).SingleOrDefault();

    public bool Add(Commitment promise, string conversation, string? source) =>
        InsertPromise(
            promise.Id,
            conversation,
            source,
            promise.Proposal,
            DateTimeOffset.UtcNow.ToString("O")) == 1;

    public string? ReadOfferReview(string id) =>
        db.Scalar<string>(
            """
            SELECT o.event FROM brain_promises p JOIN brain_origins o ON p.source=o.run
            JOIN focus_episodes e ON e.event=o.event WHERE p.id=@id
            """,
            new { id });

    public string? ReadResourcePressure() =>
        db.Scalar<string>(
            """
            SELECT min(json_extract(proposal,'$.reviewAt')) FROM pending_obligations
            """);

    public long ReadResourcePressureCount() =>
        db.Scalar<long>("SELECT count(*) FROM pending_obligations");

    public string? ReadStimulusKind(string id) =>
        db.Scalar<string>(
            """
            SELECT json_extract(proposal,'$.prediction') FROM brain_promises WHERE id=@id
            """,
            new { id });

    public List<RelatedPredictionsProjection> RelatedPredictions(string eventId) =>
        db.Query<RelatedPredictionsProjection>(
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

    public List<string> Responsibilities(string id) =>
        db.Query<string>(
            """
            SELECT id FROM pending_obligations WHERE focus=@id ORDER BY seq LIMIT 16
            """,
            new { id });

    private int InsertPromise(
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

    public CommitmentStatus? LoadStatus(string id) =>
        db.Query<StatusRow>(
            """
            SELECT id, thread, state, json_extract(proposal,'$.kind') IS 'expectation'
                AS Expectation, json_extract(proposal,'$.prediction') IS NOT NULL AS Prediction,
                observation IS NOT NULL AS Observed, evaluation IS NOT NULL AS Evaluated
            FROM brain_promises WHERE id=@id
            """,
            new { id }).Select(row => new CommitmentStatus(
                row.Id,
                row.Thread,
                row.State,
                row.Expectation != 0,
                row.Prediction != 0,
                row.Observed != 0,
                row.Evaluated != 0)).SingleOrDefault();

    private sealed record StatusRow(
        string Id,
        string Thread,
        string State,
        long Expectation,
        long Prediction,
        long Observed,
        long Evaluated);

    public bool Save(CommitmentDelivery delivery, string closed) =>
        db.Execute(
            """
            UPDATE brain_promises SET state=@State,delivery=@Event,closed=@closed
            WHERE id=@Id AND state=@Previous
            """,
            new { delivery.State, delivery.Event, closed, delivery.Id, delivery.Previous }) == 1;

    public bool Evaluate(CommitmentStatus status, string outcome, string evaluated) =>
        db.Execute(
            """
            UPDATE brain_promises SET evaluation=@outcome,evaluated=@evaluated
            WHERE id=@Id AND state=@State AND evaluation IS NULL
            """,
            new { outcome, evaluated, status.Id, status.State }) == 1;

    public bool QueueReview(string id, string? observation, string now)
    {
        if (observation != null)
            UpdateQueueReviewObservation(observation, now, id);
        return UpdateQueueReview(id);
    }

    private bool UpdateQueueReview(string itemId) =>
        db.Execute(
            """
            UPDATE brain_promises SET state='queued' WHERE id=@itemId AND state='open'
            """,
            new { itemId }) == 1;

    private void UpdateQueueReviewObservation(
        string observation,
        string now,
        string itemId) =>
        db.Execute(
            """
            UPDATE brain_promises SET observation=@observation,observed=@now WHERE id=@itemId
            """,
            new { observation, now, itemId });

    public bool Release(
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
            new { now, id, reviewEvent, reconsiderEvent }) > 0;
}
