namespace Orux.Persistence.Sqlite;

internal sealed class WorkspaceUsageMap(SqliteWriteContext db)
{
    internal int InsertReserveWorkspaceWrite(string workspace) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO workspace_usage(workspace, files, bytes) VALUES(@workspace,0,
                0)
            """,
            new { workspace });

    internal int UpdateReserveWorkspaceWrite(string workspace, int bytes) =>
        db.Execute(
            """
            UPDATE workspace_usage SET files=files+1,bytes=bytes+@bytes WHERE
                workspace=@workspace AND files<4096 AND bytes+@bytes<=16777216
            """,
            new { workspace, bytes });
}
