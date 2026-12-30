namespace Orux.Persistence.Sqlite;

[LedgerTable("BlockValues")]
internal sealed partial class SqliteWorkflowStateStore
{
    public string? ReadAssignTypedVariable(string run, string? variableKey) =>
        db.Scalar<string>(
            "SELECT value FROM block_values WHERE run=@run AND name=@variableKey",
            new { run, variableKey });

    public string? ReadBlockValue(string run, string name) =>
        db.Scalar<string>(
            "SELECT value FROM block_values WHERE run=@run AND name=@name",
            new { run, name });

    public string? ReadExistingCallBlockValues(string prior) =>
        db.Scalar<string>(
            """
            SELECT value FROM block_values WHERE run=@prior AND name='call.delegation'
            """,
            new { prior });

    public string? ReplyOutcome(string run) =>
        db.Scalar<string>(
            """
            SELECT value FROM block_values WHERE run=@run AND name='reply.outcome'
            """,
            new { run });

    private string? ReplyVisit(string run) =>
        db.Scalar<string>(
            """
            SELECT value FROM block_values WHERE run=@run AND name='reply.visit'
            """,
            new { run });

    public void SetBlockVariable(string run, string? name, string value) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO block_values(run, name, value) VALUES(@run,@name,@value)
            """,
            new { run, name, value });

    public int PutBlockValue(string run, string name, string? value) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO block_values(run, name, value) VALUES(@run,@name,@value)
            """,
            new { run, name, value });

    public void InitializeVariable(string run, string? name, string value) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO block_values(run,name,value) VALUES(@run,@name,@value)
            """,
            new { run, name, value });

    public void SaveSelection(string run, string value) =>
        db.Execute(
            """
            INSERT INTO block_values(run, name, value) VALUES(@run,'call.delegation',@value)
            """,
            new { run, value });

    private void SetReply(string run, string value) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO block_values(run, name, value) VALUES(@run,'reply.outcome',
                @value)
            """,
            new { run, value });

    private int SetRunReply(string run, string value) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO block_values(run, name, value) VALUES(@run,'reply.visit',
                @value)
            """,
            new { run, value });

    public WorkflowReply? LoadReply(string run) =>
        ReplyVisit(run) is { } visit ? new WorkflowReply(run, visit, ReplyOutcome(run)) : null;

    public void SaveReply(WorkflowReply reply)
    {
        if (SetRunReply(reply.Run, reply.Visit) != 1)
            throw new InvalidDataException("competing_replies");
        if (reply.Outcome != null)
            SetReply(reply.Run, reply.Outcome);
    }
}
