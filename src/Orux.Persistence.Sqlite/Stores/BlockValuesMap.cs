namespace Orux.Persistence.Sqlite;

[LedgerTable("BlockValues")]
internal sealed partial class SqliteExecutionStore
{
    public object? ReadAssignTypedVariable(string run, string? variableKey) =>
        db.Scalar(
            "SELECT value FROM block_values WHERE run=@run AND name=@variableKey",
            new { run, variableKey });

    public object? ReadBlockValue(string run, string name) =>
        db.Scalar(
            "SELECT value FROM block_values WHERE run=@run AND name=@name",
            new { run, name });

    public object? ReadExistingCallBlockValues(string prior) =>
        db.Scalar(
            """
            SELECT value FROM block_values WHERE run=@prior AND name='call.delegation'
            """,
            new { prior });

    public object? ReadSetReplyCore(string run) =>
        db.Scalar(
            """
            SELECT value FROM block_values WHERE run=@run AND name='reply.outcome'
            """,
            new { run });

    public object? ReadSetReplyCoreValue(string run) =>
        db.Scalar(
            """
            SELECT value FROM block_values WHERE run=@run AND name='reply.visit'
            """,
            new { run });

    public int SetBlockVariable(string run, string? name, string value) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO block_values(run, name, value) VALUES(@run,@name,@value)
            """,
            new { run, name, value });

    public int InsertPutBlockValue(string run, string name, string? value) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO block_values(run, name, value) VALUES(@run,@name,@value)
            """,
            new { run, name, value });

    public int InsertRun(string run, string? name, string value) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO block_values(run,name,value) VALUES(@run,@name,@value)
            """,
            new { run, name, value });

    public int InsertSaveSelection(string run, string value) =>
        db.Execute(
            """
            INSERT INTO block_values(run, name, value) VALUES(@run,'call.delegation',@value)
            """,
            new { run, value });

    public int InsertSetReplyCore(string run, string value) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO block_values(run, name, value) VALUES(@run,'reply.outcome',
                @value)
            """,
            new { run, value });

    public int InsertSetReplyCoreRun(string run, string value) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO block_values(run, name, value) VALUES(@run,'reply.visit',
                @value)
            """,
            new { run, value });
}
