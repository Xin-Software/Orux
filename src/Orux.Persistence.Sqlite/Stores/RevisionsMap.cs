namespace Orux.Persistence.Sqlite;

[LedgerTable("Revisions")]
internal sealed partial class SqliteContextStore
{
    public int WriteContextRevision(string schemaText, string value) =>
        db.Execute(
            "INSERT INTO revisions(schema_text,value) VALUES(@schemaText,@value)",
            new { schemaText, value });
}
