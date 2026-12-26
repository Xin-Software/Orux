namespace Orux.Persistence.Sqlite;

internal sealed class BlockValuesMap(SqliteWriteContext db)
{
    internal object? ReadAssignTypedVariable(string run, string? variableKey) =>
        db.Scalar(
            "SELECT value FROM block_values WHERE run=@run AND name=@variableKey",
            new { run, variableKey });

    internal object? ReadBlockValue(string run, string name) =>
        db.Scalar(
            "SELECT value FROM block_values WHERE run=@run AND name=@name",
            new { run, name });

    internal object? ReadExistingCall(string prior) =>
        db.Scalar(
            """
            SELECT value FROM block_values WHERE run=@prior AND name='call.delegation'
            """,
            new { prior });

    internal object? ReadSetReplyCore(string run) =>
        db.Scalar(
            """
            SELECT value FROM block_values WHERE run=@run AND name='reply.outcome'
            """,
            new { run });

    internal object? ReadSetReplyCoreValue(string run) =>
        db.Scalar(
            """
            SELECT value FROM block_values WHERE run=@run AND name='reply.visit'
            """,
            new { run });

    internal int InsertAssignTypedVariable(string run, string? name, string value) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO block_values(run, name, value) VALUES(@run,@name,@value)
            """,
            new { run, name, value });

    internal int InsertPutBlockValue(string run, string name, string? value) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO block_values(run, name, value) VALUES(@run,@name,@value)
            """,
            new { run, name, value });

    internal int InsertRun(string run, string? name, string value) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO block_values(run,name,value) VALUES(@run,@name,@value)
            """,
            new { run, name, value });

    internal int InsertSaveSelection(string run, string value) =>
        db.Execute(
            """
            INSERT INTO block_values(run, name, value) VALUES(@run,'call.delegation',@value)
            """,
            new { run, value });

    internal int InsertSetReplyCore(string run, string value) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO block_values(run, name, value) VALUES(@run,'reply.outcome',
                @value)
            """,
            new { run, value });

    internal int InsertSetReplyCoreRun(string run, string value) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO block_values(run, name, value) VALUES(@run,'reply.visit',
                @value)
            """,
            new { run, value });
}
