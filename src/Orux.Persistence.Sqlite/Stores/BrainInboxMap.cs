using System.Text.Json;

namespace Orux.Persistence.Sqlite;

[LedgerTable("BrainInbox")]
internal sealed partial class SqliteBrainStore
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

    public List<BrainReceipt> Activation(string run) =>
        db.Query<ReceiptProjection>(
            """
            SELECT event,thread,message,state,run,reply, CASE WHEN state='queued' AND
                operating_held THEN 'operating_allowance_exhausted' ELSE reason END AS Reason,
                sources FROM brain_inbox WHERE run=coalesce((SELECT root FROM invocations WHERE
                child=@run),@run)
            AND state IN ('running','discovering')
            """,
            new { run }).ConvertAll(Receipt);

    public List<BrainReceipt> BrainHistory(string thread, string? eventId) =>
        db.Query<ReceiptProjection>(
            """
            SELECT event,thread,message,state,run,reply, CASE WHEN state='queued' AND
                operating_held THEN 'operating_allowance_exhausted' ELSE reason END AS Reason,
                sources FROM brain_inbox WHERE thread=@thread AND ((@eventId IS NULL AND event
                NOT LIKE ' reconsider %'
                AND NOT EXISTS(SELECT 1 FROM discovery_items
                    WHERE reason='prediction' AND reference=brain_inbox.event))
                OR event=@eventId) ORDER BY seq DESC LIMIT 32
            """,
            new { thread, eventId }).ConvertAll(Receipt);

    public List<BrainStatusProjection> BrainStatus() =>
        db.Query<BrainStatusProjection>(
            """
            SELECT thread, substr(message,1,72) AS Message, min(seq) AS Sequence FROM
                brain_inbox
            WHERE instr(thread,' ')=0 GROUP BY thread
            ORDER BY (SELECT max(seq) FROM brain_inbox i
            WHERE i.thread=brain_inbox.thread) DESC LIMIT 100
            """);

    public List<DiscoveryProgressProjection> DiscoveryProgress(string item) =>
        db.Query<DiscoveryProgressProjection>(
            """
            SELECT l.id,l.revision FROM brain_inbox b
            JOIN learned_documents l ON l.activation=b.event
            JOIN documents d USING(id,revision) WHERE b.thread=' discovery ' AND b.message=@item
            ORDER BY l.rowid DESC LIMIT 8
            """,
            new { item });

    public long? GetAttemptsByEvent(string id) =>
        db.Scalar<long?>("SELECT attempts FROM brain_inbox WHERE event=@id", new { id });

    public long? GetRememberByEvent(string id) =>
        db.Scalar<long?>("SELECT remember FROM brain_inbox WHERE event=@id", new { id });

    public string? GetThreadByEvent(string? brainEvent) =>
        db.Scalar<string>(
            "SELECT thread FROM brain_inbox WHERE event=@brainEvent",
            new { brainEvent });

    public IEnumerable<IntegrationStimulusProjection> IntegrationStimulus(
        string conversationId,
        int limit) =>
        db.Stream<IntegrationStimulusProjection>(
            """
            SELECT message,reply FROM brain_inbox
            WHERE thread=@conversationId AND state='handled' ORDER BY seq DESC LIMIT @limit
            """,
            new { conversationId, limit });

    public List<BrainReceipt> NextBrainActivation() =>
        db.Query<ReceiptProjection>(
            $"""
            SELECT event,thread,message,state,run,reply, CASE WHEN state='queued' AND
                operating_held THEN 'operating_allowance_exhausted' ELSE reason END AS Reason,
                sources FROM brain_inbox WHERE event=({NextQueuedEvent})
            """).ConvertAll(Receipt);

    public List<BrainReceipt> NextBrainActivationEvent() =>
        db.Query<ReceiptProjection>(
            """
            SELECT event,thread,message,state,run,reply, CASE WHEN state='queued' AND
                operating_held THEN 'operating_allowance_exhausted' ELSE reason END AS Reason,
                sources FROM brain_inbox WHERE state='running' OR (state='deferred' AND
                reason='capacity_changed'
                AND wake IS NULL AND run IN (SELECT run FROM brain_origins WHERE decision IS NOT
                    NULL))
            ORDER BY state DESC,seq LIMIT 1
            """).ConvertAll(Receipt);

    public bool CanCompareEffort(string? runId, string eventId) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_inbox WHERE run=@runId AND event=@eventId
            AND state IN ('running','discovering')
            """,
            new { runId, eventId }) != null;

    public bool AtGrantCapacity(string grant) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_inbox WHERE state IN ('queued','running','deferred')
                AND instr(event,'@'||@grant||' ')=1 LIMIT 1 OFFSET 15
            """,
            new { grant }) != null;

    public bool HasPendingMessage(string conversationId, string text) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_inbox WHERE thread=@conversationId AND message=@text
                AND state IN ('queued','running','deferred') LIMIT 1
            """,
            new { conversationId, text }) != null;

    public string? ReadCommandProfile(string run) =>
        db.Scalar<string>(
            """
            SELECT substr(e.environment,2) FROM brain_inbox b JOIN runs r ON r.id=b.run
            JOIN sessions e ON e.id=r.session AND e.environment IS NOT NULL
            WHERE b.run=@run AND b.state='running' AND instr(b.event,' ')=0
            """,
            new { run });

    public string? ReadEffortFor(string run) =>
        db.Scalar<string>(
            """
            SELECT event FROM brain_inbox WHERE run=@run AND state IN ('running','discovering')
            """,
            new { run });

    public long ReadHeldWork() =>
        db.Scalar<long>(
            """
            SELECT count(*) FROM brain_inbox WHERE state='queued'
                AND (event LIKE ' review %' OR event LIKE ' reconsider %')
                AND operating_held=1
            """);

    public long ReadHeldWorkCount() =>
        db.Scalar<long>(
            """
            SELECT count(*) FROM brain_inbox WHERE state='queued' AND operating_held=1
            """);

    public string? ReadImprovementEvidence(string reference) =>
        db.Scalar<string>(
            """
            SELECT reply FROM brain_inbox
            WHERE event=@reference AND state='handled' AND reason='improvement'
            """,
            new { reference });

    public string? BrainEventFor(string run) =>
        db.Scalar<string>(
            """
            SELECT event FROM brain_inbox
            WHERE run=coalesce((SELECT root FROM invocations WHERE child=@run),@run)
            """,
            new { run });

    public bool HasHandledEvent(string sessionId) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_inbox b JOIN runs r ON r.id=b.run
            WHERE r.session=@sessionId AND b.state='handled' AND instr(b.event,' ')=0 LIMIT 1
            """,
            new { sessionId }) != null;

    public string? ReadProcedureAuthority(string run, string sessionId) =>
        db.Scalar<string>(
            """
            SELECT b.event FROM brain_inbox b JOIN runs r ON r.id=b.run
            WHERE b.run=@run AND r.session=@sessionId AND b.state='running'
            """,
            new { run, sessionId });

    public string? ReadRecordRecall(string runId) =>
        db.Scalar<string>(
            """
            SELECT sources FROM brain_inbox WHERE run=@runId AND state IN ('running',
                'discovering')
            """,
            new { runId });

    public bool NeedsHoldChange(bool hold) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_inbox WHERE state='queued' AND operating_held IS NOT (@hold AND
                NOT EXISTS(
                SELECT 1 FROM active_admissions WHERE stimulus='event:'||brain_inbox.event))
                LIMIT 1
            """,
            new { hold }) != null;

    public bool HasQueuedStimuli() =>
        db.Scalar<long?>("SELECT 1 FROM brain_inbox WHERE state='queued' LIMIT 1") != null;

    public string? ReadCurrentEvent() =>
        db.Scalar<string>(NextQueuedEvent);

    public string? ReadFailedEvent() =>
        db.Scalar<string>("SELECT event FROM brain_inbox WHERE state='running' LIMIT 1");

    public bool IsRunningEvent(string origin, string? runId) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_inbox WHERE event=@origin AND state='running' AND run IS @runId
            """,
            new { origin, runId }) != null;

    public long ReadResourcePressure() =>
        db.Scalar<long>(
            """
            SELECT count(*) FROM brain_inbox WHERE state='queued' AND instr(event,' ')=0
            """);

    public long ReadResourcePressureCount() =>
        db.Scalar<long>(
            """
            SELECT count(*) FROM brain_inbox WHERE state IN ('queued','deferred')
            """);

    public bool HasDueStimuli(string now) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_inbox WHERE state='deferred' AND wake<=@now LIMIT 1
            """,
            new { now }) != null;

    public List<BrainReceipt> ReceiveBrainMessage(string eventId) =>
        db.Query<ReceiptProjection>(
            """
            SELECT event,thread,message,state,run,reply, CASE WHEN state='queued' AND
                operating_held THEN 'operating_allowance_exhausted' ELSE reason END AS Reason,
                sources FROM brain_inbox WHERE event=@eventId
            """,
            new { eventId }).ConvertAll(Receipt);

    public List<RecentWorkProjection> RecentWork(string current, string profile) =>
        db.Query<RecentWorkProjection>(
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

    public List<BrainReceipt> RecordPromise(string eventArg) =>
        db.Query<ReceiptProjection>(
            """
            SELECT event,thread,message,state,run,reply, CASE WHEN state='queued' AND
                operating_held THEN 'operating_allowance_exhausted' ELSE reason END AS Reason,
                sources FROM brain_inbox WHERE event=@eventArg AND state='handled'
            """,
            new { eventArg }).ConvertAll(Receipt);

    public void QueueConsolidation(string eventArg, string message, string created) =>
        db.Execute(
            """
            INSERT INTO brain_inbox(event,thread,message,remember,created)
            VALUES(@eventArg,@eventArg,@message,0,@created)
            """,
            new { eventArg, message, created });

    public void QueueReview(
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

    public void ReceiveMessage(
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

    public bool TryActivate(string run, string? brainEvent) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state='running',run=@run,sources='[]',attempts=attempts+1
            WHERE event=@brainEvent AND state='queued'
            """,
            new { run, brainEvent }) == 1;

    public bool DeferForAllowance(string runId, string wake) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state='deferred',reason='weekly_budget_exhausted',
                attempts=attempts-1,wake=@wake WHERE run=@runId AND state='running'
            """,
            new { runId, wake }) == 1;

    public void MarkCapacityChanged() =>
        db.Execute(
            """
            UPDATE brain_inbox SET reason='capacity_changed'
            WHERE state='deferred' AND reason='attention_capacity' AND wake IS NULL
            """);

    public void AttachDiscovery(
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

    public void CloseExperiment(string reference, string? reply, string? reason) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state='handled',reply=@reply,reason=@reason WHERE
                event=@reference
            """,
            new { reference, reply, reason });

    public void CommitDisposition(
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

    public void CompleteDiscovery(string run, string state) =>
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

    public int NotifySubscribers(string run, string now) =>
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

    public void QueueExperiment(string reference) =>
        db.Execute(
            "UPDATE brain_inbox SET state='background' WHERE event=@reference",
            new { reference });

    public void RecordRecall(string runId, string sources) =>
        db.Execute(
            "UPDATE brain_inbox SET sources=@sources WHERE run=@runId",
            new { runId, sources });

    public int RefreshStimuli(bool hold) =>
        db.Execute(
            """
            UPDATE brain_inbox SET operating_held=1-operating_held WHERE state='queued' AND
                operating_held IS NOT (@hold AND NOT EXISTS(
                SELECT 1 FROM active_admissions WHERE stimulus='event:'||brain_inbox.event))
            """,
            new { hold });

    public bool RejectEvent(string state, string reason, string id) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state=@state,reason=@reason WHERE event=@id
            AND (state IN ('running','queued') OR
                (state='deferred' AND wake IS NULL AND reason='capacity_changed'))
            """,
            new { state, reason, id }) > 0;

    public bool CancelReviews(string review, string reconsider) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state='ignored',reason='released'
            WHERE event IN (@review,@reconsider) AND state IN ('queued','deferred',
                'background');
            UPDATE discovery_items SET state='discarded' WHERE reason='prediction'
            AND reference IN (@review,@reconsider) AND state IN ('pending','backlog','failed')
            """,
            new { review, reconsider }) > 0;

    public bool RetryReview(string id, string reason, string wake) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state='deferred',reason=@reason,wake=@wake
            WHERE event=@id AND state='running' AND attempts<3
            """,
            new { id, reason, wake }) == 1;

    public void SaveCandidate(string id, string reply) =>
        db.Execute(
            "UPDATE brain_inbox SET state='handled',reply=@reply WHERE event=@id",
            new { id, reply });

    public int SettleDecision(string eventId, string runId) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state='deferred',reason='attention_capacity'
            WHERE event=@eventId AND run=@runId
            """,
            new { eventId, runId });

    public int WakeDeferred(string now) =>
        db.Execute(
            """
            UPDATE brain_inbox SET state='queued',run=NULL,wake=NULL WHERE state='deferred' AND
                wake<=@now
            """,
            new { now });

    private static BrainReceipt Receipt(ReceiptProjection row) =>
        new(
            row.Event,
            row.Thread,
            row.Message,
            row.State,
            row.Run,
            row.Reply,
            row.Reason,
            JsonSerializer.Deserialize<BrainEvidence[]>(row.Sources)!);

    /// <summary>Projects receipt data from brain inbox.</summary>
    private sealed class ReceiptProjection
    {
        /// <summary>Gets the run.</summary>
        public string? Run { get; init; }
        /// <summary>Gets the reply.</summary>
        public string? Reply { get; init; }
        /// <summary>Gets the reason.</summary>
        public string? Reason { get; init; }
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
        /// <summary>Gets the thread.</summary>
        public string Thread { get; init; } = null!;
        /// <summary>Gets the message.</summary>
        public string Message { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
        /// <summary>Gets the sources.</summary>
        public string Sources { get; init; } = null!;
    }
}
