namespace Orux.Persistence.Sqlite;

internal sealed class ResolutionsMap(SqliteWriteContext db)
{
    internal sealed class ResolvedRow
    {
        internal string Type { get; init; } = null!;
        internal string Id { get; init; } = null!;
        internal string Revision { get; init; } = null!;
    }

    internal List<ResolvedRow> Resolved(string run) =>
        db.Query<ResolvedRow>(
            """
            SELECT type,id,revision FROM resolutions WHERE run=@run ORDER BY rowid LIMIT 128
            """,
            new { run });

    internal int InsertWriteResolution(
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
