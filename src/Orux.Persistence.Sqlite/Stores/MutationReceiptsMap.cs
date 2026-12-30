namespace Orux.Persistence.Sqlite;

[LedgerTable("MutationReceipts")]
internal sealed partial class SqliteWorkflowStateStore
{
    public List<PriorMutationProjection> PriorMutation(string run, string visit) =>
        db.Query<PriorMutationProjection>(
            """
            SELECT variable,value FROM mutation_receipts WHERE run=@run AND visit=@visit
            """,
            new { run, visit });

    public void RecordVariableMutation(
        string run,
        string visit,
        string? variable,
        string value) =>
        db.Execute(
            """
            INSERT INTO mutation_receipts(run, visit, variable, value) VALUES(@run,@visit,
                @variable,@value)
            """,
            new { run, visit, variable, value });
}
