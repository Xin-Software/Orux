namespace Orux.Persistence.Sqlite;

[LedgerTable("LearnedTypes")]
internal sealed partial class SqliteDocumentStore
{
    public long? HasName(string name) =>
        db.Scalar<long?>("SELECT 1 FROM learned_types WHERE name=@name", new { name });

    public int InsertLearnType(string name, string origin) =>
        db.Execute(
            "INSERT INTO learned_types(name, origin) VALUES(@name,@origin)",
            new { name, origin });
}
