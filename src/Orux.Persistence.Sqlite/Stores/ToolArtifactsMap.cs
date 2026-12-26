namespace Orux.Persistence.Sqlite;

internal sealed class ToolArtifactsMap(SqliteWriteContext db)
{
    internal sealed class ArtifactPageRow
    {
        internal string Content { get; init; } = null!;
        internal int Length { get; init; }
    }

    internal sealed class ToolArtifactsRow
    {
        internal string Id { get; init; } = null!;
        internal int Size { get; init; }
        internal long Expires { get; init; }
    }

    internal List<ArtifactPageRow> ArtifactPage(
        string run,
        string id,
        long expires,
        long offset,
        int limit) =>
        db.Query<ArtifactPageRow>(
            """
            SELECT substr(body,@offset+1,@limit) AS Content, length(body) AS Length FROM
                tool_artifacts WHERE run=@run AND id=@id AND expires>@expires
            """,
            new { run, id, expires, offset, limit });

    internal List<string> ArtifactText(string run, string call, long expires) =>
        db.Query<string>(
            """
            SELECT body FROM tool_artifacts WHERE run=@run AND id=@call AND expires>@expires
            """,
            new { run, call, expires });

    internal object? ReadStoreToolArtifact() =>
        db.Scalar("SELECT coalesce(sum(size),0) FROM tool_artifacts");

    internal object? ReadStoreToolArtifactCoalesce(string root) =>
        db.Scalar(
            "SELECT coalesce(sum(size),0) FROM tool_artifacts WHERE root=@root",
            new { root });

    internal List<ToolArtifactsRow> ToolArtifacts(string run, long expires) =>
        db.Query<ToolArtifactsRow>(
            """
            SELECT id,size,expires FROM tool_artifacts WHERE run=@run AND expires>@expires
                ORDER BY rowid
            """,
            new { run, expires });

    internal int DeleteStoreToolArtifact(long now) =>
        db.Execute("DELETE FROM tool_artifacts WHERE expires<=@now", new { now });

    internal int InsertStoreToolArtifact(
        string call,
        string run,
        string root,
        long expires,
        string body,
        int size) =>
        db.Execute(
            """
            INSERT INTO tool_artifacts(id, run, root, expires, body, size) SELECT id,run,@root,
                @expires,@body,@size FROM local_calls WHERE id=@call AND run=@run AND done=0
            """,
            new { call, run, root, expires, body, size });
}
