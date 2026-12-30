namespace Orux.Persistence.Sqlite;

[LedgerTable("ToolArtifacts")]
internal sealed partial class SqliteDispatchStore
{
    public ArtifactSlice? ArtifactPage(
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
            new { run, id, expires, offset, limit }).Select(row => new ArtifactSlice(
                id,
                offset,
                row.Content,
                row.Length,
                offset + limit < row.Length)).SingleOrDefault();

    public List<string> ArtifactText(string run, string call, long expires) =>
        db.Query<string>(
            """
            SELECT body FROM tool_artifacts WHERE run=@run AND id=@call AND expires>@expires
            """,
            new { run, call, expires });

    public long ArtifactBytes() =>
        db.Scalar<long>("SELECT coalesce(sum(size),0) FROM tool_artifacts");

    public long ArtifactBytesForRun(string root) =>
        db.Scalar<long>(
            "SELECT coalesce(sum(size),0) FROM tool_artifacts WHERE root=@root",
            new { root });

    public List<ToolArtifactsProjection> ToolArtifacts(string run, long expires) =>
        db.Query<ToolArtifactsProjection>(
            """
            SELECT id,size,expires FROM tool_artifacts WHERE run=@run AND expires>@expires
                ORDER BY rowid
            """,
            new { run, expires });

    public void PurgeExpiredArtifacts(long now) =>
        db.Execute("DELETE FROM tool_artifacts WHERE expires<=@now", new { now });

    public bool TryStoreArtifact(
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
            new { call, run, root, expires, body, size }) == 1;
}
