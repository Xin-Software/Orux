namespace Orux.Persistence.Sqlite;

[LedgerTable("Resolutions")]
internal sealed partial class SqliteExternalOperationStore
{
    public List<ResolvedProjection> Resolved(string run) =>
        db.Query<ResolvedProjection>(
            """
            SELECT type,id,revision FROM resolutions WHERE run=@run ORDER BY rowid LIMIT 128
            """,
            new { run });

    public void WriteResolution(
        string run,
        string type,
        string resourceId,
        string revision) =>
        db.Execute(
            """
            INSERT INTO resolutions(run,type,id,revision) VALUES(@run,@type,@resourceId,
                @revision)
            """,
            new { run, type, resourceId, revision });
}
