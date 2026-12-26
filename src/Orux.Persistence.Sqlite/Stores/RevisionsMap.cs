namespace Orux.Persistence.Sqlite;

internal sealed class SqliteRevisionsMap(SqliteWriteContext db) : RevisionsMap
{
    internal override int InsertWriteContext(string schemaText, string value) =>
        db.Execute(
            "INSERT INTO revisions(schema_text,value) VALUES(@schemaText,@value)",
            new { schemaText, value });
}
