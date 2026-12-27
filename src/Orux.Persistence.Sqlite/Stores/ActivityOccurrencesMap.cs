namespace Orux.Persistence.Sqlite;

[LedgerTable("ActivityOccurrences")]
internal sealed partial class SqliteExecutionStore
{
    public List<string> ExecutionPressureActivityOccurrences(string run) =>
        db.Query<string>(
            """
            SELECT json_extract(provenance,'$.refusal') AS Value FROM activity_occurrences
            WHERE run=@run AND json_extract(provenance,'$.refusal') IS NOT NULL
            ORDER BY rowid DESC LIMIT 1
            """,
            new { run });

    public long? GetNumberByVisit(string visit) =>
        db.Scalar<long?>(
            "SELECT number FROM activity_occurrences WHERE visit=@visit",
            new { visit });

    public string? GetRunByVisit(string visit) =>
        db.Scalar<string>("SELECT run FROM activity_occurrences WHERE visit=@visit", new { visit });

    public List<string> ObjectiveProgressActivityOccurrences(string run) =>
        db.Query<string>(
            """
            SELECT json_extract(provenance,'$.modelWindow') AS Value FROM activity_occurrences
                WHERE run=@run
            AND json_extract(provenance,'$.modelWindow') IS NOT NULL
            ORDER BY rowid DESC LIMIT 1
            """,
            new { run });

    public List<OccurrenceProjection> Occurrence(string run, string id) =>
        db.Query<OccurrenceProjection>(
            """
            SELECT visit,run,block,title,number,status, result_case AS ResultCase,behavior,
                outcomes,started,updated,completed,duration,activations,provenance,phases,
                binding FROM activity_occurrences WHERE run=@run AND visit=@id
            """,
            new { run, id });

    public List<OccurrenceProjection> Occurrences(
        string run,
        long cursor,
        int pageLimit) =>
        db.Query<OccurrenceProjection>(
            """
            SELECT visit,run,block,title,number,status, result_case AS ResultCase,behavior,
                outcomes,started,updated,completed,duration,activations,provenance,phases,
                binding FROM activity_occurrences WHERE run=@run AND rowid>@cursor ORDER BY
                rowid LIMIT @pageLimit
            """,
            new { run, cursor, pageLimit });

    public string? ReadExecutionPressure(string run) =>
        db.Scalar<string>(
            """
            SELECT block FROM activity_occurrences
            WHERE run=@run AND (status='faulted'
                OR json_extract(provenance,'$.refusal') IS NOT NULL)
            ORDER BY rowid DESC LIMIT 1
            """,
            new { run });

    public string? ReadModelBinding(string? visit, string run) =>
        db.Scalar<string>(
            """
            SELECT binding FROM activity_occurrences WHERE visit=@visit AND run=@run
            """,
            new { visit, run });

    public long? ReadOccurrences(string run, string after) =>
        db.Scalar<long?>(
            """
            SELECT rowid FROM activity_occurrences WHERE run=@run AND visit=@after
            """,
            new { run, after });

    public void BeginVisit(
        string run,
        string visit,
        string block,
        string title,
        string started) =>
        db.Execute(
            """
            INSERT INTO activity_occurrences(run,visit,block,title,number,started,updated)
            SELECT @run,@visit,@block,@title,COUNT(*)+1,@started,@started FROM
                activity_occurrences WHERE run=@run AND
            block=@block
            ON CONFLICT(visit) DO UPDATE SET title=excluded.title
            """,
            new { run, visit, block, title, started });

    public void StartActivity(
        string run,
        string visit,
        string block,
        string started,
        string status,
        string? completed,
        double duration,
        int activations,
        string? title) =>
        db.Execute(
            """
            INSERT INTO activity_occurrences(
                run,visit,block,number,started,updated,status,completed,duration,
                activations,title
            )
            SELECT @run,@visit,@block,COUNT(*)+1,@started,@started,@status,@completed,@duration,
                @activations,@title
            FROM activity_occurrences WHERE run=@run AND block=@block
            ON CONFLICT(visit) DO UPDATE SET status=excluded.status,updated=excluded.updated,
                title=COALESCE(excluded.title,activity_occurrences.title),
                completed=excluded.completed,
                duration=activity_occurrences.duration+excluded.duration,
                activations=activity_occurrences.activations+excluded.activations
            """,
            new
            {
                run,
                visit,
                block,
                started,
                status,
                completed,
                duration,
                activations,
                title,
            });

    public void FinishActivity(
        string run,
        string ownerOccurrence,
        string now,
        string path,
        string phase) =>
        db.Execute(
            """
            UPDATE activity_occurrences SET updated=@now,phases=json_set(phases,@path,
                json(@phase))
            WHERE run=@run AND visit=@ownerOccurrence
            """,
            new { run, ownerOccurrence, now, path, phase });

    public void RecordCompaction(string run, string visit, string compaction) =>
        db.Execute(
            """
            UPDATE activity_occurrences
            SET provenance=json_set(COALESCE(provenance,'{}'),'$.compaction',json(@compaction))
            WHERE run=@run AND visit=@visit
            """,
            new { run, visit, compaction });

    public void RecordSemantics(
        string run,
        string visit,
        string contributions) =>
        db.Execute(
            """
            UPDATE activity_occurrences SET provenance=json_set(COALESCE(provenance,'{}'),
                '$.contributions',json(@contributions)) WHERE run=@run AND visit=@visit
            """,
            new { run, visit, contributions });

    public void SetBehavior(
        string run,
        string visit,
        string recovery) =>
        db.Execute(
            """
            UPDATE activity_occurrences SET behavior='recovered',
                provenance=json_set(COALESCE(provenance,'{}'),'$.recovery',json(@recovery))
                WHERE run=@run AND visit=@visit
            """,
            new { run, visit, recovery });

    public void SetBinding(string run, string visit, string binding) =>
        db.Execute(
            """
            UPDATE activity_occurrences SET binding=@binding WHERE run=@run AND visit=@visit
            """,
            new { run, visit, binding });

    public void AddOutcome(string run, string visit, string? value) =>
        db.Execute(
            """
            UPDATE activity_occurrences SET outcomes=json_insert(outcomes,'$[#]',@value),
                result_case=COALESCE(result_case,'success'),
                behavior=COALESCE(behavior,'executed')
            WHERE run=@run AND visit=@visit
                AND NOT EXISTS(SELECT 1 FROM json_each(outcomes) WHERE value=@value)
            """,
            new { run, visit, value });

    public void SetContinuation(
        string run,
        string visit,
        string continuation) =>
        db.Execute(
            """
            UPDATE activity_occurrences SET provenance=json_set(COALESCE(provenance,'{}'),
                '$.continuation',json(@continuation)) WHERE run=@run AND visit=@visit
            """,
            new { run, visit, continuation });

    public void SetProvenanceField(
        string run,
        string visit,
        string path,
        string payload) =>
        db.Execute(
            """
            UPDATE activity_occurrences SET provenance=json_set(COALESCE(provenance,'{}'),
                @path,json(@payload)) WHERE run=@run AND visit=@visit
            """,
            new { run, visit, path, payload });

    public int RecordOperationalResult(
        string run,
        string visit,
        string kind,
        string behavior,
        string payload) =>
        db.Execute(
            """
            UPDATE activity_occurrences SET result_case=@kind,behavior=@behavior,
                provenance=json_set(COALESCE(provenance,'{}'),'$.origin',json(@payload))
            WHERE run=@run AND visit=@visit
            """,
            new { run, visit, kind, behavior, payload });

    public void RecordRefusal(
        string run,
        string? visit,
        int limit,
        int requested,
        string unit,
        long remaining) =>
        db.Execute(
            """
            UPDATE activity_occurrences SET provenance=json_set(
                coalesce(provenance,'{}'),'$.refusal',
                json_object('limit',@limit,'requested',@requested,'unit',@unit,'remaining',
                @remaining))
            WHERE run=@run AND visit=@visit
            """,
            new { run, visit, limit, requested, unit, remaining });

    public void RecordWindow(
        string run,
        string visit,
        string attempt,
        int estimate,
        int? window) =>
        db.Execute(
            """
            UPDATE activity_occurrences SET provenance=json_set(
                coalesce(provenance,'{}'),'$.modelWindow',json_object(
                    'attempt',@attempt,'estimatedInput',@estimate,'limit',@window,
                'estimatedRemaining',@window-@estimate))
            WHERE run=@run AND visit=@visit
            """,
            new { run, visit, attempt, estimate, window });
}
