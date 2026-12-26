namespace Orux.Persistence.Sqlite;

internal sealed class SqliteActivityOccurrencesMap(SqliteWriteContext db) : ActivityOccurrencesMap
{

    internal override List<string> ExecutionPressure(string run) =>
        db.Query<string>(
            """
            SELECT json_extract(provenance,'$.refusal') AS Value FROM activity_occurrences
            WHERE run=@run AND json_extract(provenance,'$.refusal') IS NOT NULL
            ORDER BY rowid DESC LIMIT 1
            """,
            new { run });

    internal override object? GetNumberByVisit(string visit) =>
        db.Scalar("SELECT number FROM activity_occurrences WHERE visit=@visit", new { visit });

    internal override object? GetRunByVisit(string visit) =>
        db.Scalar("SELECT run FROM activity_occurrences WHERE visit=@visit", new { visit });

    internal override List<string> ObjectiveProgress(string run) =>
        db.Query<string>(
            """
            SELECT json_extract(provenance,'$.modelWindow') AS Value FROM activity_occurrences
                WHERE run=@run
            AND json_extract(provenance,'$.modelWindow') IS NOT NULL
            ORDER BY rowid DESC LIMIT 1
            """,
            new { run });

    internal override List<OccurrenceRow> Occurrence(string run, string id) =>
        db.Query<OccurrenceRow>(
            """
            SELECT visit,run,block,title,number,status, result_case AS ResultCase,behavior,
                outcomes,started,updated,completed,duration,activations,provenance,phases,
                binding FROM activity_occurrences WHERE run=@run AND visit=@id
            """,
            new { run, id });

    internal override List<OccurrenceRow> Occurrences(
        string run,
        long cursor,
        int pageLimit) =>
        db.Query<OccurrenceRow>(
            """
            SELECT visit,run,block,title,number,status, result_case AS ResultCase,behavior,
                outcomes,started,updated,completed,duration,activations,provenance,phases,
                binding FROM activity_occurrences WHERE run=@run AND rowid>@cursor ORDER BY
                rowid LIMIT @pageLimit
            """,
            new { run, cursor, pageLimit });

    internal override object? ReadExecutionPressure(string run) =>
        db.Scalar(
            """
            SELECT block FROM activity_occurrences
            WHERE run=@run AND (status='faulted'
                OR json_extract(provenance,'$.refusal') IS NOT NULL)
            ORDER BY rowid DESC LIMIT 1
            """,
            new { run });

    internal override object? ReadModelBinding(string? visit, string run) =>
        db.Scalar(
            """
            SELECT binding FROM activity_occurrences WHERE visit=@visit AND run=@run
            """,
            new { visit, run });

    internal override object? ReadOccurrences(string run, string after) =>
        db.Scalar(
            """
            SELECT rowid FROM activity_occurrences WHERE run=@run AND visit=@after
            """,
            new { run, after });

    internal override int InsertBeginVisit(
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

    internal override int InsertRecordActivity(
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

    internal override int UpdateRecordActivity(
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

    internal override int UpdateRecordCompaction(string run, string visit, string compaction) =>
        db.Execute(
            """
            UPDATE activity_occurrences
            SET provenance=json_set(COALESCE(provenance,'{}'),'$.compaction',json(@compaction))
            WHERE run=@run AND visit=@visit
            """,
            new { run, visit, compaction });

    internal override int UpdateRecordOccurrenceSemantics(
        string run,
        string visit,
        string contributions) =>
        db.Execute(
            """
            UPDATE activity_occurrences SET provenance=json_set(COALESCE(provenance,'{}'),
                '$.contributions',json(@contributions)) WHERE run=@run AND visit=@visit
            """,
            new { run, visit, contributions });

    internal override int SetBehavior(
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

    internal override int SetBinding(string run, string visit, string binding) =>
        db.Execute(
            """
            UPDATE activity_occurrences SET binding=@binding WHERE run=@run AND visit=@visit
            """,
            new { run, visit, binding });

    internal override int AddOutcome(string run, string visit, string? value) =>
        db.Execute(
            """
            UPDATE activity_occurrences SET outcomes=json_insert(outcomes,'$[#]',@value),
                result_case=COALESCE(result_case,'success'),
                behavior=COALESCE(behavior,'executed')
            WHERE run=@run AND visit=@visit
                AND NOT EXISTS(SELECT 1 FROM json_each(outcomes) WHERE value=@value)
            """,
            new { run, visit, value });

    internal override int SetContinuation(
        string run,
        string visit,
        string continuation) =>
        db.Execute(
            """
            UPDATE activity_occurrences SET provenance=json_set(COALESCE(provenance,'{}'),
                '$.continuation',json(@continuation)) WHERE run=@run AND visit=@visit
            """,
            new { run, visit, continuation });

    internal override int SetProvenanceField(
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

    internal override int UpdateRecordOperationalResult(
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

    internal override int UpdateRecordRefusal(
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

    internal override int UpdateRecordWindow(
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
