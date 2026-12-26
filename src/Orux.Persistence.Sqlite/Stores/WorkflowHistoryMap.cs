namespace Orux.Persistence.Sqlite;

internal sealed class WorkflowHistoryMap(SqliteWriteContext db)
{
    internal List<string> HistoryVersions(string id) =>
        db.Query<string>(
            """
            SELECT version FROM workflow_history WHERE id=@id ORDER BY published DESC
            """,
            new { id });

    internal long? IsPublished(string id, string version) =>
        db.Scalar<long?>(
            "SELECT 1 FROM workflow_history WHERE id=@id AND version=@version",
            new { id, version });

    internal int RecordDefinition(string fileId, string version, string published) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO workflow_history(id, version, published) VALUES(@fileId,
                @version,@published)
            """,
            new { fileId, version, published });
}
