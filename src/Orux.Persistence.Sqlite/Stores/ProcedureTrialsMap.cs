namespace Orux.Persistence.Sqlite;

[LedgerTable("ProcedureTrials")]
internal sealed partial class SqliteWorkflowStore
{
    public List<CallableAvailableProjection> CallableAvailable(
        string parent,
        string binding) =>
        db.Query<CallableAvailableProjection>(
            """
            SELECT grant_id AS GrantId,creation FROM procedure_trials WHERE parent=@parent AND
                binding=@binding
            """,
            new { parent, binding });

    public int InsertPermitTrial(
        string parent,
        string binding,
        string grantId,
        bool creation) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO procedure_trials(parent, binding, grant_id, creation)
                VALUES(@parent,@binding,@grantId,@creation)
            """,
            new { parent, binding, grantId, creation });
}
