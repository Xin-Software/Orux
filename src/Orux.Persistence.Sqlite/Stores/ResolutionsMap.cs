namespace Orux.Persistence.Sqlite;

internal sealed class SqliteResolutionsMap(SqliteWriteContext db) : ResolutionsMap
{

    public override List<ResolvedRow> Resolved(string run) =>
        db.Query<ResolvedRow>(
            """
            SELECT type,id,revision FROM resolutions WHERE run=@run ORDER BY rowid LIMIT 128
            """,
            new { run });

    public override int InsertWriteResolution(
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
