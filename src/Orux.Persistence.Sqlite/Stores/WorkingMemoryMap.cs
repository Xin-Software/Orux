namespace Orux.Persistence.Sqlite;

internal sealed class SqliteWorkingMemoryMap(SqliteWriteContext db) : WorkingMemoryMap
{

    public override List<ContextHistoryRow> ContextHistory(string id, bool archive) =>
        db.Query<ContextHistoryRow>(
            """
            SELECT objective,revision,level,cue FROM working_memory
            WHERE id=@id AND (level!='retired' OR @archive)
            """,
            new { id, archive });

    public override List<FindSubjectsRow> FindSubjects(string query, long offset) =>
        db.Query<FindSubjectsRow>(
            """
            SELECT id,objective,revision, substr(cue,1,128) AS Cue FROM working_memory WHERE
                level!='retired'
                AND (instr(lower(id),lower(@query)) OR instr(lower(objective),lower(@query))
                    OR instr(lower(cue),lower(@query)))
            ORDER BY id LIMIT 13 OFFSET @offset
            """,
            new { query, offset });

    public override object? GetLevelById(string id) =>
        db.Scalar("SELECT level FROM working_memory WHERE id=@id", new { id });

    public override object? GetRevisionById(string id) =>
        db.Scalar("SELECT revision FROM working_memory WHERE id=@id", new { id });

    public override List<OlderSubjectsRow> OlderSubjects(
        string? previous,
        int recentSubjects) =>
        db.Query<OlderSubjectsRow>(
            """
            WITH older AS (
                SELECT id,revision,level,visits,last_use,activity FROM working_memory
                WHERE level!='retired' ORDER BY id IS @previous DESC,activity DESC,id
                LIMIT -1 OFFSET @recentSubjects
            )
            SELECT id,revision,level,visits, last_use AS LastUse, (SELECT count(*) FROM
                focus_episodes
                    WHERE focus=older.id AND processed=0 AND archived=0) AS Pending,
                EXISTS(SELECT 1 FROM pending_obligations p WHERE p.focus=older.id) AS
                HasObligations FROM older ORDER BY activity,id LIMIT 3
            """,
            new { previous, recentSubjects });

    public override object? ReadAttention(string id) =>
        db.Scalar("SELECT cue FROM working_memory WHERE id=@id AND level!='retired'", new { id });

    public override object? ReadEmergencyCue(string id) =>
        db.Scalar(
            """
            SELECT cue FROM working_memory WHERE id=@id AND EXISTS(
                SELECT 1 FROM focus_episodes WHERE focus=@id AND processed=1 AND archived=0)
            """,
            new { id });

    public override long? ReadOverCapacity(long contexts, long detailBytes) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM (SELECT count(*) AS n,sum(size) AS bytes FROM focus_usage
            WHERE level!='retired') WHERE (@contexts>0 AND n>@contexts) OR bytes>@detailBytes
            """,
            new { contexts, detailBytes });

    public override object? ReadSubjectCount() =>
        db.Scalar("SELECT count(*) FROM working_memory WHERE level!='retired'");

    public override long? ReadVerifyReplacement(string id, long expected) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM working_memory WHERE id=@id AND revision=@expected AND
                level!='retired'
            """,
            new { id, expected });

    public override int InsertEnsureSubject(string id, string objective, string lastUse) =>
        db.Execute(
            """
            INSERT INTO working_memory(id, objective, revision, level, visits, last_use,
                activity, cue) VALUES(@id,@objective,0,'detailed',0,@lastUse,0,'')
            ON CONFLICT(id) DO UPDATE SET objective=@objective,level='detailed',cue='',visits=0
                WHERE level='retired'
            """,
            new { id, objective, lastUse });

    public override int UpdateStoreRepresentation(string id, string level, string summary) =>
        db.Execute(
            """
            UPDATE working_memory SET level=@level,cue=@summary,revision=revision+1 WHERE id=@id
            """,
            new { id, level, summary });
}
