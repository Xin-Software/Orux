namespace Orux.Persistence.Sqlite;

[LedgerTable("WorkspaceUsage")]
internal sealed partial class SqliteSessionStore
{
    private void InsertReserveWorkspaceWrite(string workspace) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO workspace_usage(workspace, files, bytes) VALUES(@workspace,0,
                0)
            """,
            new { workspace });

    public bool ReserveWrite(string workspace, int bytes)
    {
        InsertReserveWorkspaceWrite(workspace);
        return db.Execute(
            """
            UPDATE workspace_usage SET files=files+1,bytes=bytes+@bytes WHERE
                workspace=@workspace AND files<4096 AND bytes+@bytes<=16777216
            """,
            new { workspace, bytes }) == 1;
    }
}
