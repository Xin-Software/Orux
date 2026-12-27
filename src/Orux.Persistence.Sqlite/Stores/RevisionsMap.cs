namespace Orux.Persistence.Sqlite;

[LedgerTable("Revisions")]
internal sealed partial class SqliteContextStore
{
    private void WriteContextRevision(string schemaText, string value) =>
        db.Execute(
            "INSERT INTO revisions(schema_text,value) VALUES(@schemaText,@value)",
            new { schemaText, value });

    public void SetValue(string context, string name, string schema, string value)
    {
        WriteContextRevision(schema, value);
        WriteContextValue(context, name);
    }
}
