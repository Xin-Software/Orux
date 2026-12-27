namespace Orux.Persistence.Sqlite;

[LedgerTable("WorkflowFiles")]
internal sealed partial class SqliteWorkflowStore
{
    public List<string> PublishedBodies() =>
        db.Query<string>(
            "SELECT body FROM workflow_files JOIN workflow_revisions USING(id,version)");

    public List<WorkflowFileReference> Files() =>
        db.Query<WorkflowFileReference>("SELECT id,version,path FROM workflow_files");

    public int Remove(string id) =>
        db.Execute("DELETE FROM workflow_files WHERE id=@id", new { id });

    private void SetPublishedFile(string fileId, string version, string path) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO workflow_files(id, version, path) VALUES(@fileId,@version,
                @path)
            """,
            new { fileId, version, path });
}
