namespace Orux.Persistence.Sqlite;

internal sealed class SqliteBlockValuesMap(SqliteWriteContext db) : BlockValuesMap
{
    public override object? ReadAssignTypedVariable(string run, string? variableKey) =>
        db.Scalar(
            "SELECT value FROM block_values WHERE run=@run AND name=@variableKey",
            new { run, variableKey });

    public override object? ReadBlockValue(string run, string name) =>
        db.Scalar(
            "SELECT value FROM block_values WHERE run=@run AND name=@name",
            new { run, name });

    public override object? ReadExistingCall(string prior) =>
        db.Scalar(
            """
            SELECT value FROM block_values WHERE run=@prior AND name='call.delegation'
            """,
            new { prior });

    public override object? ReadSetReplyCore(string run) =>
        db.Scalar(
            """
            SELECT value FROM block_values WHERE run=@run AND name='reply.outcome'
            """,
            new { run });

    public override object? ReadSetReplyCoreValue(string run) =>
        db.Scalar(
            """
            SELECT value FROM block_values WHERE run=@run AND name='reply.visit'
            """,
            new { run });

    public override int InsertAssignTypedVariable(string run, string? name, string value) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO block_values(run, name, value) VALUES(@run,@name,@value)
            """,
            new { run, name, value });

    public override int InsertPutBlockValue(string run, string name, string? value) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO block_values(run, name, value) VALUES(@run,@name,@value)
            """,
            new { run, name, value });

    public override int InsertRun(string run, string? name, string value) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO block_values(run,name,value) VALUES(@run,@name,@value)
            """,
            new { run, name, value });

    public override int InsertSaveSelection(string run, string value) =>
        db.Execute(
            """
            INSERT INTO block_values(run, name, value) VALUES(@run,'call.delegation',@value)
            """,
            new { run, value });

    public override int InsertSetReplyCore(string run, string value) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO block_values(run, name, value) VALUES(@run,'reply.outcome',
                @value)
            """,
            new { run, value });

    public override int InsertSetReplyCoreRun(string run, string value) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO block_values(run, name, value) VALUES(@run,'reply.visit',
                @value)
            """,
            new { run, value });
}
