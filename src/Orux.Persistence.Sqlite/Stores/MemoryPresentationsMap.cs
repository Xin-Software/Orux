namespace Orux.Persistence.Sqlite;

[LedgerTable("MemoryPresentations")]
internal sealed partial class SqliteDocumentStore
{
    public List<MemoryPresentationsDiscoveryViewProjection> DiscoveryView(string run) =>
        db.Query<MemoryPresentationsDiscoveryViewProjection>(
            """
            SELECT id,revision FROM memory_presentations WHERE run=@run
            ORDER BY id,revision LIMIT 4
            """,
            new { run });

    public List<PresentProjection> Present(string run) =>
        db.Query<PresentProjection>(
            """
            SELECT count(*) AS Count, coalesce(sum(bytes),0) AS Bytes FROM
                memory_presentations WHERE run=@run
            """,
            new { run });

    public List<ProcedureEffortProjection> ProcedureEffort(
        string run,
        string procedureMemory,
        string profile) =>
        db.Query<ProcedureEffortProjection>(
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

    public int InsertPresent(string run, string matchId, long revision, int bytes) =>
        db.Execute(
            """
            INSERT INTO memory_presentations(run, id, revision, bytes) VALUES(@run,@matchId,
                @revision,@bytes)
            """,
            new { run, matchId, revision, bytes });
}
