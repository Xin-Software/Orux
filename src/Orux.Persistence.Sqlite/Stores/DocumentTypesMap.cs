using Orux.Application.Resources;
using System.Text.Json;

namespace Orux.Persistence.Sqlite;

[LedgerTable("DocumentTypes")]
internal sealed partial class SqliteDocumentStore
{
    public long NextTypeVersion(string owner, string name) =>
        db.Scalar<long>(
            """
            SELECT COALESCE(MAX(version),0)+1 FROM document_types
            WHERE owner=@owner AND name=@name
            """,
            new { owner, name });

    private object? DefinitionJson(string owner, string name, long version) =>
        db.Scalar(
            """
            SELECT definition FROM document_types WHERE owner=@owner AND name=@name AND
                version=@version
            """,
            new { owner, name, version });

    public string? ReadEnsurePersonalType(string name) =>
        db.Scalar<string>(
            """
            SELECT definition FROM document_types WHERE owner='local' AND name=@name AND
                version=1
            """,
            new { name });

    private int InsertAddType(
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

    public DocumentDefinition? ReadDocumentType(string owner, string name, long version) =>
        DefinitionJson(owner, name, version) is string json
            ? JsonSerializer.Deserialize<DocumentDefinition>(json) : null;

    public void SaveDefinition(string owner, DocumentDefinition definition) =>
        InsertAddType(
            owner,
            definition.Name,
            definition.Version,
            JsonSerializer.Serialize(definition));
}
