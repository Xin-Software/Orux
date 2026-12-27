namespace Orux.Persistence.Sqlite;

[LedgerTable("Contexts")]
internal sealed partial class SqliteContextStore
{
    public SessionContext? Load(string id) =>
        db.Query<SessionContext>(
            "SELECT id AS Id, parent AS Parent, error AS Error FROM contexts WHERE id=@id",
            new { id }).SingleOrDefault();

    public bool HasId(string run) =>
        db.Scalar<long?>("SELECT 1 FROM contexts WHERE id=@run", new { run }) != null;

    public bool CanStageCheckpoint(string run) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM contexts JOIN runs USING(id) WHERE id=@run AND state='running'
            """,
            new { run }) != null;

    public void EnsureRoot(string id) =>
        db.Execute("INSERT OR IGNORE INTO contexts(id) VALUES(@id)", new { id });

    public void Snapshot(SessionContext branch)
    {
        if (branch.Parent == null)
            throw new InvalidDataException("missing_parent");
        db.Execute(
            """
            INSERT INTO contexts(id,parent) VALUES(@Id,@Parent)
            ON CONFLICT(id) DO UPDATE SET period=period+1,error=NULL
            """,
            branch);
        db.Execute("DELETE FROM context_values WHERE context=@Id", branch);
        CopyValues(branch.Id, branch.Parent);
    }

    public void RejectDeclaration(string run, string name) =>
        db.Execute(
            "UPDATE contexts SET error=@error WHERE id=@run",
            new { run, error = "Incompatible session schema for " + name });
}
