namespace Orux.Persistence.Sqlite;

internal sealed class SqliteBrainInboxMap(SqliteWriteContext db) : BrainInboxMap
{
    internal const string NextQueuedEvent = """
        SELECT event FROM (
            SELECT seq,event,unixepoch(created)<=unixepoch()-300 AS aged,
                CASE WHEN event LIKE ' review %' OR event LIKE ' reconsider %' THEN 0
                    WHEN instr(event,' ')=0 THEN 1
                    WHEN event LIKE '@%' THEN 3 ELSE 2 END AS priority
            FROM brain_inbox WHERE state='queued' AND operating_held=0
        )
        ORDER BY aged DESC,CASE WHEN aged THEN seq END,
            max(priority,1),(seq-1)/4,priority,seq LIMIT 1
        """;

    internal override List<ReceiptRow> Activation(string run) =>
        db.Query<ReceiptRow>(
            """
            SELECT event,thread,message,state,run,reply, CASE WHEN state='queued' AND
                operating_held THEN 'operating_allowance_exhausted' ELSE reason END AS Reason,
                sources FROM brain_inbox WHERE run=coalesce((SELECT root FROM invocations WHERE
                child=@run),@run)
            AND state IN ('running','discovering')
            """,
            new { run });

    internal override List<ReceiptRow> BrainHistory(string thread, string? eventId) =>
        db.Query<ReceiptRow>(
            """
            SELECT event,thread,message,state,run,reply, CASE WHEN state='queued' AND
                operating_held THEN 'operating_allowance_exhausted' ELSE reason END AS Reason,
                sources FROM brain_inbox WHERE thread=@thread AND ((@eventId IS NULL AND event
                NOT LIKE ' reconsider %'
                AND NOT EXISTS(SELECT 1 FROM discovery_items
                    WHERE reason='prediction' AND reference=brain_inbox.event))
                OR event=@eventId) ORDER BY seq DESC LIMIT 32
            """,
            new { thread, eventId });

    internal override List<BrainStatusRow> BrainStatus() =>
        db.Query<BrainStatusRow>(
            """
            SELECT thread, substr(message,1,72) AS Message, min(seq) AS Sequence FROM
                brain_inbox
            WHERE instr(thread,' ')=0 GROUP BY thread
            ORDER BY (SELECT max(seq) FROM brain_inbox i
            WHERE i.thread=brain_inbox.thread) DESC LIMIT 100
            """);

    internal override List<DiscoveryProgressRow> DiscoveryProgress(string item) =>
        db.Query<DiscoveryProgressRow>(
            """
            SELECT l.id,l.revision FROM brain_inbox b
            JOIN learned_documents l ON l.activation=b.event
            JOIN documents d USING(id,revision) WHERE b.thread=' discovery ' AND b.message=@item
            ORDER BY l.rowid DESC LIMIT 8
            """,
            new { item });

    internal override object? GetAttemptsByEvent(string id) =>
        db.Scalar("SELECT attempts FROM brain_inbox WHERE event=@id", new { id });

    internal override object? GetRememberByEvent(string id) =>
        db.Scalar("SELECT remember FROM brain_inbox WHERE event=@id", new { id });

    internal override object? GetThreadByEvent(string? brainEvent) =>
        db.Scalar("SELECT thread FROM brain_inbox WHERE event=@brainEvent", new { brainEvent });

    internal override IEnumerable<IntegrationStimulusRow> IntegrationStimulus(
        string conversationId,
        int limit) =>
        db.Stream<IntegrationStimulusRow>(
            """
            SELECT message,reply FROM brain_inbox
            WHERE thread=@conversationId AND state='handled' ORDER BY seq DESC LIMIT @limit
            """,
            new { conversationId, limit });

    internal override List<ReceiptRow> NextBrainActivation() =>
        db.Query<ReceiptRow>(
            $"""
            SELECT event,thread,message,state,run,reply, CASE WHEN state='queued' AND
                operating_held THEN 'operating_allowance_exhausted' ELSE reason END AS Reason,
                sources FROM brain_inbox WHERE event=({NextQueuedEvent})
            """);

    internal override List<ReceiptRow> NextBrainActivationEvent() =>
        db.Query<ReceiptRow>(
            """
            SELECT event,thread,message,state,run,reply, CASE WHEN state='queued' AND
                operating_held THEN 'operating_allowance_exhausted' ELSE reason END AS Reason,
                sources FROM brain_inbox WHERE state='running' OR (state='deferred' AND
                reason='capacity_changed'
                AND wake IS NULL AND run IN (SELECT run FROM brain_origins WHERE decision IS NOT
                    NULL))
            ORDER BY state DESC,seq LIMIT 1
            """);

    internal override long? ReadCanCompareEffort(string? runId, string eventId) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_inbox WHERE run=@runId AND event=@eventId
            AND state IN ('running','discovering')
            """,
            new { runId, eventId });

    internal override long? ReadCheckSource(string grant) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_inbox WHERE state IN ('queued','running','deferred')
                AND instr(event,'@'||@grant||' ')=1 LIMIT 1 OFFSET 15
            """,
            new { grant });

    internal override long? ReadCheckSourceThread(string conversationId, string text) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_inbox WHERE thread=@conversationId AND message=@text
                AND state IN ('queued','running','deferred') LIMIT 1
            """,
            new { conversationId, text });

    internal override object? ReadCommandProfile(string run) =>
        db.Scalar(
            """
            SELECT substr(e.environment,2) FROM brain_inbox b JOIN runs r ON r.id=b.run
            JOIN sessions e ON e.id=r.session AND e.environment IS NOT NULL
            WHERE b.run=@run AND b.state='running' AND instr(b.event,' ')=0
            """,
            new { run });

    internal override object? ReadEffortFor(string run) =>
        db.Scalar(
            """
            SELECT event FROM brain_inbox WHERE run=@run AND state IN ('running','discovering')
            """,
            new { run });

    internal override object? ReadHeldWork() =>
        db.Scalar(
            """
            SELECT count(*) FROM brain_inbox WHERE state='queued'
                AND (event LIKE ' review %' OR event LIKE ' reconsider %')
                AND operating_held=1
            """);

    internal override object? ReadHeldWorkCount() =>
        db.Scalar(
            """
            SELECT count(*) FROM brain_inbox WHERE state='queued' AND operating_held=1
            """);

    internal override object? ReadImprovementEvidence(string reference) =>
        db.Scalar(
            """
            SELECT reply FROM brain_inbox
            WHERE event=@reference AND state='handled' AND reason='improvement'
            """,
            new { reference });

    internal override long? ReadInstructionsFor(string run) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_inbox
            WHERE run=coalesce((SELECT root FROM invocations WHERE child=@run),@run)
            """,
            new { run });

    internal override long? ReadLastWorking(string sessionId) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_inbox b JOIN runs r ON r.id=b.run
            WHERE r.session=@sessionId AND b.state='handled' AND instr(b.event,' ')=0 LIMIT 1
            """,
            new { sessionId });

    internal override object? ReadProcedureAuthority(string run, string sessionId) =>
        db.Scalar(
            """
            SELECT b.event FROM brain_inbox b JOIN runs r ON r.id=b.run
            WHERE b.run=@run AND r.session=@sessionId AND b.state='running'
            """,
            new { run, sessionId });

    internal override object? ReadRecordRecall(string runId) =>
        db.Scalar(
            """
            SELECT sources FROM brain_inbox WHERE run=@runId AND state IN ('running',
                'discovering')
            """,
            new { runId });

    internal override long? ReadRefreshStimuli(bool hold) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_inbox WHERE state='queued' AND operating_held IS NOT (@hold AND
                NOT EXISTS(
                SELECT 1 FROM active_admissions WHERE stimulus='event:'||brain_inbox.event))
                LIMIT 1
            """,
            new { hold });

    internal override long? ReadRefreshStimuliState() =>
        db.Scalar<long?>("SELECT 1 FROM brain_inbox WHERE state='queued' LIMIT 1");

    internal override object? ReadRejectBrainEvent() =>
        db.Scalar(NextQueuedEvent);

    internal override object? ReadRejectBrainEventEvent() =>
        db.Scalar("SELECT event FROM brain_inbox WHERE state='running' LIMIT 1");

    internal override long? ReadRequestInterest(string origin, string? runId) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_inbox WHERE event=@origin AND state='running' AND run IS @runId
            """,
            new { origin, runId });

    internal override object? ReadResourcePressure() =>
        db.Scalar(
            """
            SELECT count(*) FROM brain_inbox WHERE state='queued' AND instr(event,' ')=0
            """);

    internal override object? ReadResourcePressureCount() =>
        db.Scalar(
            """
            SELECT count(*) FROM brain_inbox WHERE state IN ('queued','deferred')
            """);

    internal override long? ReadWakeDeferred(string now) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_inbox WHERE state='deferred' AND wake<=@now LIMIT 1
            """,
            new { now });

    internal override List<ReceiptRow> ReceiveBrainMessage(string eventId) =>
        db.Query<ReceiptRow>(
            """
            SELECT event,thread,message,state,run,reply, CASE WHEN state='queued' AND
                operating_held THEN 'operating_allowance_exhausted' ELSE reason END AS Reason,
                sources FROM brain_inbox WHERE event=@eventId
            """,
            new { eventId });

    internal override List<RecentWorkRow> RecentWork(string current, string profile) =>
        db.Query<RecentWorkRow>(
            """
            SELECT b.event, substr(b.message,1,1024) AS Message FROM brain_inbox b JOIN runs r
                ON r.id=b.run
            LEFT JOIN sessions s ON s.id=r.session AND s.environment IS NOT NULL
            WHERE b.seq<(SELECT seq FROM brain_inbox WHERE event=@current)
                AND instr(b.event,' ')=0 AND b.state='handled'
                AND coalesce(substr(s.environment,2),'none')=@profile
            ORDER BY b.seq DESC LIMIT 256
            """,
            new { current, profile });

    internal override List<ReceiptRow> RecordPromise(string eventArg) =>
        db.Query<ReceiptRow>(
            """
            SELECT event,thread,message,state,run,reply, CASE WHEN state='queued' AND
                operating_held THEN 'operating_allowance_exhausted' ELSE reason END AS Reason,
                sources FROM brain_inbox WHERE event=@eventArg AND state='handled'
            """,
            new { eventArg });

    internal override int InsertConsolidate(string eventArg, string message, string created) =>
        db.Execute(
            """
            INSERT INTO brain_inbox(event,thread,message,remember,created)
            VALUES(@eventArg,@eventArg,@message,0,@created)
            """,
            new { eventArg, message, created });

    internal override int InsertQueueReview(
        string eventArg,
        string thread,
        string message,
        string created) =>
        db.Execute(
            """
            INSERT INTO brain_inbox(event,thread,message,remember,created)
            VALUES(@eventArg,@thread,@message,0,@created)
            """,
            new { eventArg, thread, message, created });

    internal override int InsertReceiveBrainMessage(
        string eventArg,
        string thread,
        string message,
        bool remember,
        string created) =>
        db.Execute(
            """
            INSERT INTO brain_inbox(event,thread,message,remember,created)
            VALUES(@eventArg,@thread,@message,@remember,@created)
            """,
            new { eventArg, thread, message, remember, created });

    internal override int UpdateAttachActivation(string run, string? brainEvent) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state='running',run=@run,sources='[]',attempts=attempts+1
            WHERE event=@brainEvent AND state='queued'
            """,
            new { run, brainEvent });

    internal override int UpdateAwaitAllowance(string runId, string wake) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state='deferred',reason='weekly_budget_exhausted',
                attempts=attempts-1,wake=@wake WHERE run=@runId AND state='running'
            """,
            new { runId, wake });

    internal override int UpdateCapacityChanged() =>
        db.Execute(
            """
            UPDATE brain_inbox SET reason='capacity_changed'
            WHERE state='deferred' AND reason='attention_capacity' AND wake IS NULL
            """);

    internal override int UpdateClaimDiscovery(
        string run,
        string item,
        string? brainEvent,
        string now) =>
        db.Execute(
            """
            UPDATE brain_inbox SET attempts=attempts+1
            WHERE event=(SELECT reference FROM discovery_items WHERE id=@item AND
                reason='prediction');
            INSERT INTO brain_inbox(event,thread,message,remember,created,state,run)
            VALUES(@brainEvent,' discovery ',@item,0,@now,'discovering',@run)
            ON CONFLICT(event) DO UPDATE SET state='discovering',run=@run;
            INSERT INTO brain_origins(run,event,discovery_item) VALUES(@run,@brainEvent,@item)
            """,
            new { run, item, brainEvent, now });

    internal override int UpdateCloseExperiment(string reference, string? reply, string? reason) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state='handled',reply=@reply,reason=@reason WHERE
                event=@reference
            """,
            new { reference, reply, reason });

    internal override int UpdateCommitDisposition(
        string state,
        string? reply,
        string? reason,
        string? wake,
        string eventId) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state=@state,reply=@reply,reason=@reason,wake=@wake WHERE
                event=@eventId
            """,
            new { state, reply, reason, wake, eventId });

    internal override int UpdateCompleteDiscovery(string run, string state) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state='considered' WHERE run=@run;
            UPDATE discovery_items SET state=CASE
                WHEN json_extract(interest,'$.priority')='dormant' THEN 'done'
                ELSE 'pending' END
                WHERE @state IN ('done','deferred') AND state='staged'
                AND parent=(SELECT id FROM discovery_items WHERE run=@run);
            """,
            new { run, state });

    internal override int UpdateNotifySubscribers(string run, string now) =>
        db.Execute(
            """
            WITH subscribers AS (SELECT s.run,s.thread FROM workflow_subscriptions s
            JOIN run_tree t ON t.ancestor=s.run WHERE t.child=@run),
            events(id,run,state,question) AS (
                SELECT id||' '||state,id,state,NULL FROM runs
                WHERE id IN (SELECT run FROM subscribers) AND state IN ('completed','failed',
                'cancelled','interrupted','uncertain')
                UNION ALL
                SELECT q.id,t.ancestor,'input',q.id FROM block_questions q
                JOIN run_tree t ON t.child=q.run WHERE q.state='pending'
                    AND t.ancestor IN (SELECT run FROM subscribers)
            )
            INSERT OR IGNORE INTO brain_inbox(event,thread,message,remember,created)
            SELECT ' workflow '||e.id||' '||s.thread,s.thread,
                json_object('runId',e.run,'state',e.state,'interactionId',e.question),
                0,@now FROM events e JOIN subscribers s ON s.run=e.run
            """,
            new { run, now });

    internal override int UpdateQueueExperiment(string reference) =>
        db.Execute(
            "UPDATE brain_inbox SET state='background' WHERE event=@reference",
            new { reference });

    internal override int UpdateRecordRecall(string runId, string sources) =>
        db.Execute(
            "UPDATE brain_inbox SET sources=@sources WHERE run=@runId",
            new { runId, sources });

    internal override int UpdateRefreshStimuli(bool hold) =>
        db.Execute(
            """
            UPDATE brain_inbox SET operating_held=1-operating_held WHERE state='queued' AND
                operating_held IS NOT (@hold AND NOT EXISTS(
                SELECT 1 FROM active_admissions WHERE stimulus='event:'||brain_inbox.event))
            """,
            new { hold });

    internal override int UpdateRejectBrainEvent(string state, string reason, string id) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state=@state,reason=@reason WHERE event=@id
            AND (state IN ('running','queued') OR
                (state='deferred' AND wake IS NULL AND reason='capacity_changed'))
            """,
            new { state, reason, id });

    internal override int UpdateReleasePromise(string review, string reconsider) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state='ignored',reason='released'
            WHERE event IN (@review,@reconsider) AND state IN ('queued','deferred',
                'background');
            UPDATE discovery_items SET state='discarded' WHERE reason='prediction'
            AND reference IN (@review,@reconsider) AND state IN ('pending','backlog','failed')
            """,
            new { review, reconsider });

    internal override int UpdateRetryReview(string id, string reason, string wake) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state='deferred',reason=@reason,wake=@wake
            WHERE event=@id AND state='running' AND attempts<3
            """,
            new { id, reason, wake });

    internal override int UpdateSaveCandidate(string id, string reply) =>
        db.Execute(
            "UPDATE brain_inbox SET state='handled',reply=@reply WHERE event=@id",
            new { id, reply });

    internal override int UpdateSettleDecision(string eventId, string runId) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state='deferred',reason='attention_capacity'
            WHERE event=@eventId AND run=@runId
            """,
            new { eventId, runId });

    internal override int UpdateWakeDeferred(string now) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state='queued',run=NULL,wake=NULL WHERE state='deferred' AND
                wake<=@now
            """,
            new { now });
}
