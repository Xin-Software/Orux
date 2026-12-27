namespace Orux.Persistence.Sqlite;

[LedgerTable("MutationReceipts")]
internal sealed partial class SqliteExecutionStore
{
    public List<PriorMutationProjection> PriorMutation(string run, string visit) =>
        db.Query<PriorMutationProjection>(
            """
            SELECT variable,value FROM mutation_receipts WHERE run=@run AND visit=@visit
            """,
            new { run, visit });

    public int RecordVariableMutation(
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

    public int UpdateRetireContexts() =>
        db.Execute(
            """
            UPDATE mutation_receipts SET value='' WHERE run IN retired_contexts;
            DELETE FROM context_values WHERE context IN retired_contexts;
            DELETE FROM reconciled WHERE source IN retired_contexts;
            DELETE FROM contexts WHERE id IN retired_contexts;
            DELETE FROM retired_contexts;
            """);
}
