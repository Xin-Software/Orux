namespace Orux.Persistence.Sqlite;

internal sealed class SqliteProcedureTrialsMap(SqliteWriteContext db) : ProcedureTrialsMap
{

    internal override List<CallableAvailableRow> CallableAvailable(
        string parent,
        string binding) =>
        db.Query<CallableAvailableRow>(
            """
            SELECT grant_id AS GrantId,creation FROM procedure_trials WHERE parent=@parent AND
                binding=@binding
            """,
            new { parent, binding });

    internal override int InsertPermitTrial(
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
