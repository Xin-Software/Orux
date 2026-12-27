namespace Orux.Persistence.Sqlite;

[LedgerTable("DiscoveryItems")]
internal sealed partial class SqliteDiscoveryStore
{
    public List<AssessmentsProjection> Assessments(string query) =>
        db.Query<AssessmentsProjection>(
            """
            WITH notes AS (
                SELECT rowid AS seq,origin,json_extract(interest,'$.opportunity') AS topic,
                    json_extract(interest,'$.motivation') AS rationale,
                    json_extract(interest,'$.priority') AS priority,
                    json_extract(interest,'$.decision') AS decision
                FROM discovery_items WHERE reason='interest' AND interest IS NOT NULL
                    AND instr(lower(json_extract(interest,'$.opportunity')),lower(@query))>0
                    AND EXISTS(SELECT 1 FROM brain_inbox WHERE event=origin AND state='handled')
                    AND state IN ('pending','backlog','running','done')
                    AND json_extract(interest,'$.opportunity') IS NOT NULL
            )
            SELECT substr(topic,1,96) AS Topic, substr(rationale,1,192) AS Motivation,
                priority, count(DISTINCT origin) AS Origins,
                origin, max(seq) AS LatestSequence,decision FROM notes GROUP BY topic
            ORDER BY lower(topic)=lower(@query) DESC,max(seq) DESC LIMIT 4
            """,
            new { query });

    public List<DiscoveryBlockProjection> DiscoveryBlock(
        string? runId,
        int blockSize) =>
        db.Query<DiscoveryBlockProjection>(
            """
            SELECT d.thread,d.route,d.position FROM discovery_items i
            JOIN dialogue_turns d ON d.event=i.origin
            WHERE i.run=@runId AND i.state='running' AND d.position % @blockSize=0
            """,
            new { runId, blockSize });

    public List<DiscoveryStatusProjection> DiscoveryStatus(long offset) =>
        db.Query<DiscoveryStatusProjection>(
            """
            SELECT id,origin,reason,subject,reference,revision,parent,state,
                attempts,run,detail,created,due,step,failures, json_extract(interest,
                '$.priority') AS Priority, json_extract(interest,'$.opportunity') AS Opportunity,
                json_extract(interest,'$.decision') AS Decision FROM discovery_items
            ORDER BY state NOT IN ('done','expired','discarded') DESC,
                rowid DESC LIMIT 32 OFFSET @offset
            """,
            new { offset });

    public List<DiscoveryItemsDiscoveryViewProjection> DiscoveryViewDiscoveryItems(string? runId) =>
        db.Query<DiscoveryItemsDiscoveryViewProjection>(
            """
            SELECT d.id,d.origin,d.reason,d.subject,d.reference,d.revision,d.parent,d.interest,
                CASE WHEN e.event IS NOT NULL THEN substr(b.message,1,512) END AS Message,
                CASE WHEN e.event IS NOT NULL THEN substr(b.reply,1,512) END AS Reply, CASE
                WHEN e.event IS NOT NULL OR (d.reason='experience'
                    AND d.reference=b.run AND b.state='handled') THEN b.run END AS Run,
                coalesce(d.checkpoint,d.detail) AS Previous FROM discovery_items d JOIN
                brain_inbox b ON b.event=d.origin
            LEFT JOIN focus_episodes e ON e.event=b.event
            WHERE d.run=@runId AND d.state='running'
            """,
            new { runId });

    public string? GetIdByParent(string item) =>
        db.Scalar<string>("SELECT id FROM discovery_items WHERE parent=@item", new { item });

    public string? GetInterestById(string id) =>
        db.Scalar<string>("SELECT interest FROM discovery_items WHERE id=@id", new { id });

    public long GetStepById(string id) =>
        db.Scalar<long>("SELECT step FROM discovery_items WHERE id=@id", new { id });

    public List<InvestigationCostsProjection> InvestigationCosts() =>
        db.Query<InvestigationCostsProjection>(
            """
            WITH RECURSIVE recent AS (
            SELECT id,coalesce(json_extract(interest,'$.topic'),subject,reason) AS topic,rowid
            FROM discovery_items WHERE state='done' AND attempts>0 ORDER BY rowid DESC LIMIT 3
            ), tree(item,run) AS (
                SELECT discovery_item AS item,run FROM brain_origins
                WHERE discovery_item IN (SELECT id FROM recent)
                UNION SELECT item,child FROM tree JOIN invocations ON parent=tree.run
            )
            SELECT substr(topic,1,80) AS Topic, coalesce(sum(input+output),0) AS Tokens,
                count(*) FILTER (WHERE state!='settled') AS Unsettled, coalesce(sum(input),0)
                AS InputTokens, coalesce(sum(output),0) AS OutputTokens FROM recent JOIN tree
                ON item=recent.id JOIN attempts USING(run)
            GROUP BY recent.id ORDER BY recent.rowid DESC
            """);

    public List<DiscoveryItemsLinkTurnsProjection> LinkTurns(string? runId) =>
        db.Query<DiscoveryItemsLinkTurnsProjection>(
            """
            SELECT t.thread,t.route,t.seq, substr(b.message,1,384) AS Message FROM
                discovery_items i
            JOIN dialogue_turns t ON t.event=i.origin JOIN brain_inbox b ON b.event=t.event
            WHERE i.run=@runId AND i.state='running'
                AND i.reason IN ('experience','interest')
            """,
            new { runId });

    public List<DiscoveryItemsOpportunitiesProjection> OpportunitiesDiscoveryItems() =>
        db.Query<DiscoveryItemsOpportunitiesProjection>(
            """
            WITH latest AS (
                SELECT json_extract(interest,'$.opportunity') AS key,max(rowid) AS seq
                FROM discovery_items WHERE reason='interest' AND interest IS NOT NULL
                    AND state IN ('done','pending','running','backlog') GROUP BY key
            )
            SELECT key, substr(json_extract(interest,'$.motivation'),1,128) AS Reply FROM
                latest JOIN discovery_items d ON d.rowid=seq
            WHERE key IS NOT NULL AND json_extract(interest,'$.decision')='defer'
            ORDER BY seq DESC LIMIT 2
            """);

    public bool HasDuplicateTopic(string origin, string parent, string text) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM discovery_items WHERE origin=@origin AND interest IS NOT NULL
                AND parent IS NOT @parent AND lower(trim(json_extract(interest,'$.topic')))=
                    lower(trim(json_extract(@text,'$.topic')))
            """,
            new { origin, parent, text }) != null;

    public string? ReadCurrentObjective(string? runId) =>
        db.Scalar<string>(
            """
            SELECT coalesce(substr(json_extract(interest,'$.topic'),1,256),subject,reason)
            FROM discovery_items WHERE run=@runId
            """,
            new { runId });

    public string? ReadDiscoveryOrigin(string id) =>
        db.Scalar<string>(
            """
            SELECT origin FROM discovery_items d JOIN brain_inbox b ON b.event=d.origin
            LEFT JOIN focus_episodes e ON e.event=d.origin
            WHERE d.id=@id AND instr(origin,' ')=0 AND (e.event IS NOT NULL
                OR (d.reason='experience' AND d.reference=b.run AND b.state='handled'))
            """,
            new { id });

    public bool IsExpired(string id) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM discovery_items d WHERE id=@id AND
              ((interest IS NOT NULL AND created<unixepoch()-604800)
              OR (reason='finding' AND NOT EXISTS(
                SELECT 1 FROM documents WHERE id=d.reference AND revision=d.revision)))
            """,
            new { id }) != null;

    public string? ReadEligibleOpportunityId(bool allowReview, bool allowPrediction) =>
        db.Scalar<string>(
            """
            SELECT d.id FROM discovery_items d
            JOIN brain_inbox b ON b.event=d.origin
            WHERE d.state IN ('pending','backlog') AND d.due<=unixepoch()
                AND b.state NOT IN ('queued','running','deferred')
                AND (@allowPrediction OR d.reason!='prediction')
                AND (@allowReview OR EXISTS(SELECT 1 FROM active_admissions
                    WHERE stimulus='discovery:'||d.id))
            ORDER BY due<=unixepoch()-3600 DESC,
                CASE WHEN due<=unixepoch()-3600 THEN due END,
                CASE json_extract(interest,'$.priority')
                    WHEN 'high' THEN 1 WHEN 'low' THEN -1 ELSE 0 END DESC,
                due,d.rowid LIMIT 1
            """,
            new { allowReview, allowPrediction });

    public string? ReadEvidenceRun(string? runId, string id) =>
        db.Scalar<string>(
            """
            SELECT b.run FROM discovery_items d JOIN brain_inbox b ON d.origin=b.event
            WHERE d.run=@runId AND d.origin=@id AND d.state='running' AND d.reason='experience'
                AND d.reference=b.run AND b.state='handled'
            """,
            new { runId, id });

    public string? ReadExperimentReference(string? runId) =>
        db.Scalar<string>(
            """
            SELECT reference FROM discovery_items
            WHERE run=@runId AND state='running' AND reason='prediction'
            """,
            new { runId });

    public string? ReadFinishManualExperiment(string first, string late) =>
        db.Scalar<string>(
            """
            SELECT state FROM discovery_items WHERE reason='prediction'
                AND reference IN (@first,@late) AND state IN ('running','uncertain')
            """,
            new { first, late });

    public string? NextDiscoveryItem() =>
        db.Scalar<string>("SELECT run FROM discovery_items WHERE state='running'");

    public string? ReadOfferDiscovery(
        string origin,
        string reason,
        string reference,
        long revision) =>
        db.Scalar<string>(
            """
            SELECT id FROM discovery_items
            WHERE origin=@origin AND reason=@reason AND reference=@reference AND
                revision=@revision
            """,
            new { origin, reason, reference, revision });

    public bool HasActiveWork() =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM discovery_items WHERE state IN ('pending','running')
            AND due<=unixepoch() LIMIT 1 OFFSET 255
            """) != null;

    public string? ReadOriginProfile(string run) =>
        db.Scalar<string>(
            """
            SELECT substr(e.environment,2) FROM discovery_items i
            JOIN brain_inbox b ON b.event=i.origin JOIN runs r ON r.id=b.run
            JOIN sessions e ON e.id=r.session AND e.environment IS NOT NULL WHERE i.run=@run
            """,
            new { run });

    public bool HasPendingInvestigation(string origin) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM discovery_items WHERE origin=@origin AND reason='interest'
                AND parent IS NULL AND attempts=0 AND state IN ('pending','backlog')
            """,
            new { origin }) != null;

    public string? ReadQueueEpisode(string origin) =>
        db.Scalar<string>(
            """
            SELECT d.id FROM discovery_items d
            JOIN focus_episodes e ON e.event=d.origin AND e.archived=0
            JOIN focus_episodes n ON n.event=@origin AND n.focus=e.focus AND n.archived=0
            WHERE d.state IN ('pending','backlog') AND d.attempts=0 AND d.reason='experience'
                AND (SELECT count(*) FROM discovery_members WHERE item=d.id)<4
                AND NOT EXISTS(SELECT 1 FROM local_calls c JOIN brain_inbox b ON b.run=c.run
                    WHERE b.event IN (@origin,d.origin))
            ORDER BY d.rowid DESC LIMIT 1
            """,
            new { origin });

    public string? ReadReconcileDiscovery(string runId) =>
        db.Scalar<string>(
            """
            SELECT reference FROM discovery_items WHERE run=@runId AND reason='prediction'
            """,
            new { runId });

    public string? ReadReleaseDiscovery(string id) =>
        db.Scalar<string>(
            "SELECT run FROM discovery_items WHERE id=@id AND state='uncertain'",
            new { id });

    public string? ReadRequestInterest(string parent, string? runId) =>
        db.Scalar<string>(
            """
            SELECT origin FROM discovery_items
            WHERE id=@parent AND state='running' AND run=@runId
            """,
            new { parent, runId });

    public long ReadResourcePressure() =>
        db.Scalar<long>(
            """
            SELECT count(*) FROM discovery_items WHERE state IN ('pending','backlog')
            """);

    public int Offer(
        string id,
        string origin,
        string reason,
        string reference,
        long revision,
        string? parent,
        string? interest,
        long created,
        string state) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO discovery_items(
                id,origin,reason,reference,revision,parent,interest,created,due,state,subject)
            VALUES(@id,@origin,@reason,@reference,@revision,@parent,@interest,@created,@created,
                @state,(SELECT focus FROM focus_episodes WHERE event=@origin))
            """,
            new { id, origin, reason, reference, revision, parent, interest, created, state });

    public bool TryClaim(string run, string id) =>
        db.Execute(
            """
            UPDATE discovery_items SET state='running',run=@run,attempts=attempts+1
            WHERE id=@id AND state IN ('pending','backlog') AND due<=unixepoch()
                AND (SELECT paused FROM discovery_config)=0
                AND NOT EXISTS(SELECT 1 FROM discovery_items WHERE state='running')
                AND NOT EXISTS(SELECT 1 FROM brain_inbox WHERE state IN ('running','queued')
                    AND operating_held=0)
            """,
            new { run, id }) == 1;

    public DiscoveryWork? Load(string id) => Work("d.id=@key", id);

    public DiscoveryWork? ForRun(string run) => Work("d.run=@key", run);

    private DiscoveryWork? Work(string predicate, string key) =>
        db.Query<WorkRow>(
            """
            SELECT d.id, d.run, d.state, d.failures, d.step, d.due, d.checkpoint, d.detail,
                (EXISTS(SELECT 1 FROM discovery_signals WHERE item=d.id)
                OR EXISTS(SELECT 1 FROM relationship_changes WHERE item=d.id)
                OR EXISTS(SELECT 1 FROM discovery_items WHERE parent=d.id)
                OR EXISTS(SELECT 1 FROM learning_receipts l JOIN brain_origins o
                    ON o.event=l.activation WHERE o.run=d.run)) AS Effects
            FROM discovery_items d WHERE
            """ + " " + predicate,
            new { key }).Select(row => new DiscoveryWork(
                row.Id,
                row.Run,
                row.State,
                row.Failures,
                row.Step,
                row.Due,
                row.Checkpoint,
                row.Detail,
                row.Effects != 0)).SingleOrDefault();

    private sealed record WorkRow(
        string Id,
        string? Run,
        string State,
        long Failures,
        long Step,
        long Due,
        string? Checkpoint,
        string? Detail,
        long Effects);

    public bool Save(DiscoveryWork original, DiscoveryWork next) =>
        db.Execute(
            """
            UPDATE discovery_items SET state=@State, detail=@Detail, checkpoint=@Checkpoint,
                step=@Step, failures=@Failures, due=@Due,
                interest=CASE WHEN @State='discarded' THEN NULL ELSE interest END
            WHERE id=@Id AND run IS @Run AND state=@previous AND step=@priorStep
                AND failures=@priorFailures
            """,
            new
            {
                original.Id,
                original.Run,
                previous = original.State,
                priorStep = original.Step,
                priorFailures = original.Failures,
                next.State,
                next.Detail,
                next.Checkpoint,
                next.Step,
                next.Failures,
                next.Due,
            }) == 1;

    public int Expire(string id) =>
        db.Execute(
            """
            UPDATE discovery_items SET state='expired',interest=NULL WHERE id=@id
            """,
            new { id });

    public int Fail(string id, string reason) =>
        db.Execute(
            """
            UPDATE discovery_items SET state='failed',detail=@reason
            WHERE id=@id AND state IN ('pending','backlog')
            """,
            new { id, reason });

    public void FinishExperiment(
        string first,
        string late,
        string closed,
        string id) =>
        db.Execute(
            """
            UPDATE discovery_items SET state='discarded',detail='manual_evaluation'
            WHERE reason='prediction' AND reference IN (@first,@late)
                AND state IN ('pending','backlog','failed');
            UPDATE brain_promises SET state='reviewed',closed=@closed
            WHERE id=@id AND state='queued' AND EXISTS(
                SELECT 1 FROM discovery_items WHERE reference=@first AND reason='prediction');
            """,
            new { first, late, closed, id });

    public void RequestInterest(string id, string parent) =>
        db.Execute(
            """
            UPDATE discovery_items SET created=min(created,
                (SELECT created FROM discovery_items WHERE id=@parent)) WHERE id=@id
            """,
            new { id, parent });
}
