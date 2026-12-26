namespace Orux.Persistence.Sqlite;

internal sealed class MemoryPresentationsMap(SqliteWriteContext db)
{
    internal sealed class DiscoveryViewRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
    }

    internal sealed class PresentRow
    {
        internal int Count { get; init; }
        internal int Bytes { get; init; }
    }

    internal sealed class ProcedureEffortRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Event { get; init; } = null!;
    }

    internal List<DiscoveryViewRow> DiscoveryView(string run) =>
        db.Query<DiscoveryViewRow>(
            """
            SELECT id,revision FROM memory_presentations WHERE run=@run
            ORDER BY id,revision LIMIT 4
            """,
            new { run });

    internal List<PresentRow> Present(string run) =>
        db.Query<PresentRow>(
            """
            SELECT count(*) AS Count, coalesce(sum(bytes),0) AS Bytes FROM
                memory_presentations WHERE run=@run
            """,
            new { run });

    internal List<ProcedureEffortRow> ProcedureEffort(
        string run,
        string procedureMemory,
        string profile) =>
        db.Query<ProcedureEffortRow>(
            """
            WITH visible AS (
                SELECT id,revision FROM memory_presentations WHERE run=@run
                UNION SELECT id,revision FROM learning_reads WHERE run=@run
            )
            SELECT DISTINCT d.id,d.revision,e.event,e.seq FROM visible v
            JOIN documents d USING(id,revision) JOIN learned_documents l USING(id,revision)
            JOIN json_each(l.evidence) j JOIN focus_episodes e ON e.event=j.value
            JOIN brain_inbox b ON b.event=e.event JOIN runs r ON r.id=b.run
            LEFT JOIN sessions s ON s.id=r.session AND s.environment IS NOT NULL
            WHERE d.owner='local' AND d.personal=1 AND d.name=@procedureMemory AND
                instr(e.event,' ')=0
                AND coalesce(substr(s.environment,2),'none')=@profile
                AND NOT EXISTS(SELECT 1 FROM memory_challenges WHERE target=d.id)
            ORDER BY e.seq DESC,d.id LIMIT 3
            """,
            new { run, procedureMemory, profile });

    internal int InsertPresent(string run, string matchId, long revision, int bytes) =>
        db.Execute(
            """
            INSERT INTO memory_presentations(run, id, revision, bytes) VALUES(@run,@matchId,
                @revision,@bytes)
            """,
            new { run, matchId, revision, bytes });
}
