namespace Orux.Persistence.Sqlite;

[LedgerTable("Contexts")]
internal sealed partial class SqliteContextStore
{
    public object? GetErrorById(string run) =>
        db.Scalar("SELECT error FROM contexts WHERE id=@run", new { run });

    public object? GetParentById(string source) =>
        db.Scalar("SELECT parent FROM contexts WHERE id=@source", new { source });

    public long? HasId(string run) =>
        db.Scalar<long?>("SELECT 1 FROM contexts WHERE id=@run", new { run });

    public long? ReadStageCheckpoint(string run) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM contexts JOIN runs USING(id) WHERE id=@run AND state='running'
            """,
            new { run });

    public int InsertAcquireContext(string id) =>
        db.Execute("INSERT OR IGNORE INTO contexts(id) VALUES(@id)", new { id });

    public int InsertDeriveContexts(string id, string parent) =>
        db.Execute(
            "INSERT OR IGNORE INTO contexts(id,parent) VALUES(@id,@parent)",
            new { id, parent });

    public int UpdateDeclare(string run, string? error) =>
        db.Execute("UPDATE contexts SET error=@error WHERE id=@run", new { run, error });

    public int UpdateDerive(string id) =>
        db.Execute("UPDATE contexts SET period=period+1,error=NULL WHERE id=@id", new { id });
}
