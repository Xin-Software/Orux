using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed class WorkflowFilesMap(SqliteWriteContext db)
{
    internal List<string> PublishedBodies() =>
        db.Query<string>(
            "SELECT body FROM workflow_files JOIN workflow_revisions USING(id,version)");

    internal List<WorkflowFileReference> Files() =>
        db.Query<WorkflowFileReference>("SELECT id,version,path FROM workflow_files");

    internal int Remove(string id) =>
        db.Execute("DELETE FROM workflow_files WHERE id=@id", new { id });

    internal int RecordDefinition(string fileId, string version, string path) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO workflow_files(id, version, path) VALUES(@fileId,@version,
                @path)
            """,
            new { fileId, version, path });
}
