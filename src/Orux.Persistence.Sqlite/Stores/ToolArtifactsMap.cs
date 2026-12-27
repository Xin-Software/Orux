namespace Orux.Persistence.Sqlite;

[LedgerTable("ToolArtifacts")]
internal sealed partial class SqliteDispatchStore
{
    public List<ArtifactPageProjection> ArtifactPage(
        string run,
        string id,
        long expires,
        long offset,
        int limit) =>
        db.Query<ArtifactPageProjection>(
            """
            SELECT substr(body,@offset+1,@limit) AS Content, length(body) AS Length FROM
                tool_artifacts WHERE run=@run AND id=@id AND expires>@expires
            """,
            new { run, id, expires, offset, limit });

    public List<string> ArtifactText(string run, string call, long expires) =>
        db.Query<string>(
            """
            SELECT body FROM tool_artifacts WHERE run=@run AND id=@call AND expires>@expires
            """,
            new { run, call, expires });

    public object? ReadStoreToolArtifact() =>
        db.Scalar("SELECT coalesce(sum(size),0) FROM tool_artifacts");

    public object? ReadStoreToolArtifactCoalesce(string root) =>
        db.Scalar(
            "SELECT coalesce(sum(size),0) FROM tool_artifacts WHERE root=@root",
            new { root });

    public List<ToolArtifactsProjection> ToolArtifacts(string run, long expires) =>
        db.Query<ToolArtifactsProjection>(
            """
            SELECT id,size,expires FROM tool_artifacts WHERE run=@run AND expires>@expires
                ORDER BY rowid
            """,
            new { run, expires });

    public int DeleteStoreToolArtifact(long now) =>
        db.Execute("DELETE FROM tool_artifacts WHERE expires<=@now", new { now });

    public int InsertStoreToolArtifact(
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
