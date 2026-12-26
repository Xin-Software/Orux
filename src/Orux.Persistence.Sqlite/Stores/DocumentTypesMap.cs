namespace Orux.Persistence.Sqlite;

internal sealed class SqliteDocumentTypesMap(SqliteWriteContext db) : DocumentTypesMap
{
    internal override object? ReadAddType(string owner, string name) =>
        db.Scalar(
            """
            SELECT COALESCE(MAX(version),0)+1 FROM document_types
            WHERE owner=@owner AND name=@name
            """,
            new { owner, name });

    internal override object? ReadDocumentType(string owner, string name, long version) =>
        db.Scalar(
            """
            SELECT definition FROM document_types WHERE owner=@owner AND name=@name AND
                version=@version
            """,
            new { owner, name, version });

    internal override object? ReadEnsurePersonalType(string name) =>
        db.Scalar(
            """
            SELECT definition FROM document_types WHERE owner='local' AND name=@name AND
                version=1
            """,
            new { name });

    internal override int InsertAddType(
        string owner,
        string name,
        long version,
        string? definition) =>
        db.Execute(
            """
            INSERT INTO document_types(owner, name, version, definition) VALUES(@owner,@name,
                @version,@definition)
            """,
            new { owner, name, version, definition });
}
