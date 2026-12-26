namespace Orux.Persistence.Sqlite;

internal sealed class SqliteProcessResultsMap(SqliteWriteContext db) : ProcessResultsMap
{
    internal override int InsertSettleProcess(
        string call,
        string environment,
        string? workspace,
        string access,
        int? exitCode,
        string? error) =>
        db.Execute(
            """
            INSERT INTO process_results(call, environment, workspace, access, exit_code, error)
                VALUES(@call,@environment,@workspace,@access,@exitCode,@error)
            """,
            new { call, environment, workspace, access, exitCode, error });
}
