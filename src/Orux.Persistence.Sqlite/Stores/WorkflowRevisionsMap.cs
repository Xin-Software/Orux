using Dapper;
using Microsoft.Data.Sqlite;

namespace Orux.Persistence.Sqlite;

[LedgerTable("WorkflowRevisions")]
internal sealed partial class SqliteWorkflowStore
{
    internal static List<string> TypeConsumers(
        SqliteConnection connection,
        string pattern,
        string alias) =>
        connection.Query<string>(
            """
            SELECT 'workflow:' || r.id || '@' || r.version FROM workflow_revisions r
            WHERE EXISTS (
                SELECT 1 FROM json_each(
                    CASE WHEN json_valid(r.body) THEN r.body END,
                    '$.design.typeDependencies'
                ) p WHERE p.value GLOB @pattern
            )
            UNION SELECT 'draft:' || d.id FROM workflow_drafts d
            WHERE EXISTS (
                SELECT 1 FROM json_tree(d.design) p
                WHERE p.key='$ref' AND (p.value=@alias OR p.value GLOB @pattern)
            )
            """,
            new { pattern, alias }).AsList();

    public List<string> CallableRevisions() =>
        db.Query<string>(
            """
            SELECT version FROM workflow_revisions WHERE CASE WHEN json_valid(body) THEN
                json_type(body,'$.design.callable') END = 'object'
            """);

    public string? GetBodyByVersion(string version) =>
        db.Scalar<string>(
            "SELECT body FROM workflow_revisions WHERE version=@version",
            new { version });

    private void StoreDefinition(string version, string fileId, string body) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO workflow_revisions(version, id, body) VALUES(@version,@fileId,
                @body)
            """,
            new { version, fileId, body });

    public void WriteDefinition(DefinitionFile file, bool published)
    {
        StoreDefinition(file.Version, file.Id, file.Body);
        if (!published)
            return;
        SetPublishedFile(file.Id, file.Version, file.Path);
        RecordPublication(file.Id, file.Version, DateTimeOffset.UtcNow.ToString("O"));
    }
}
