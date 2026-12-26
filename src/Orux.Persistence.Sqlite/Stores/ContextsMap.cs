namespace Orux.Persistence.Sqlite;

internal sealed class SqliteContextsMap(SqliteWriteContext db) : ContextsMap
{
    internal override object? GetErrorById(string run) =>
        db.Scalar("SELECT error FROM contexts WHERE id=@run", new { run });

    internal override object? GetParentById(string source) =>
        db.Scalar("SELECT parent FROM contexts WHERE id=@source", new { source });

    internal override long? HasId(string run) =>
        db.Scalar<long?>("SELECT 1 FROM contexts WHERE id=@run", new { run });

    internal override long? ReadStageCheckpoint(string run) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM contexts JOIN runs USING(id) WHERE id=@run AND state='running'
            """,
            new { run });

    internal override int InsertAcquireContext(string id) =>
        db.Execute("INSERT OR IGNORE INTO contexts(id) VALUES(@id)", new { id });

    internal override int InsertDerive(string id, string parent) =>
        db.Execute(
            "INSERT OR IGNORE INTO contexts(id,parent) VALUES(@id,@parent)",
            new { id, parent });

    internal override int UpdateDeclare(string run, string? error) =>
        db.Execute("UPDATE contexts SET error=@error WHERE id=@run", new { run, error });

    internal override int UpdateDerive(string id) =>
        db.Execute("UPDATE contexts SET period=period+1,error=NULL WHERE id=@id", new { id });
}
