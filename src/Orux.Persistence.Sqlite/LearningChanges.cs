using System.Security.Cryptography;
using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed record Discovery(
    string Name,
    int Version,
    JsonElement Payload,
    DocumentDefinition? Definition = null,
    string? Id = null,
    long ExpectedRevision = 0,
    DocumentLink[]? Links = null,
    [property: System.Text.Json.Serialization.JsonIgnore(
        Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    )]
    string[]? Sources = null
);

internal sealed record Replacement(
    string ContextId,
    long ExpectedRevision,
    string Level,
    string Summary,
    string[] Events
);

public sealed partial class RunStore
{
    internal StoredDocument[] CommitLearning(
        BrainReceipt item,
        Discovery[] changes,
        Replacement? replacement,
        string? model,
        string? operation
    ) => writer.Write(
        () =>
        {
            if (Activation(item.RunId!).External)
                throw new ApiError(403, "forbidden");
            if (changes.Length > 8 || (replacement?.Events.Length == 0 && changes.Length > 0))
                throw new ApiError(422, "invalid_learning");
            string batch = Convert.ToHexString(
                SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { changes, replacement }))
            );
            operation ??= replacement == null ? "save:" + batch :
                $"replace:{replacement.ContextId}:{replacement.ExpectedRevision}";
            if (ReplayLearning(item.EventId, operation, batch) is { } saved)
                return saved;
            if (replacement != null)
                ReplaceFocus(replacement, item);
            string[] events = replacement?.Events ?? [item.EventId];
            return changes.Select(
                change => LearnDocument(item, change, events, operation, model)
            ).ToArray();
        }
    );

    // The receipt survives forgetting a document. Only surviving revisions carry payloads.
    private StoredDocument[]? ReplayLearning(string activation, string operation, string digest)
    {
        string? prior = (string?)writer.Scalar(
            "SELECT digest FROM learning_receipts WHERE activation=$0 AND operation=$1",
            activation,
            operation
        );
        if (prior != null && prior != digest)
            throw new ApiError(409, "idempotency_conflict");
        if (prior == null)
        {
            writer.Exec(
                "INSERT INTO learning_receipts VALUES($0,$1,$2)",
                activation,
                operation,
                digest
            );
            // Upgrade a pre-receipt batch on first replay without reapplying its changes.
            if (operation.StartsWith("named:", StringComparison.Ordinal) || writer.Exec(
                "DELETE FROM learning_receipts WHERE activation=$0 AND operation=$1",
                activation,
                digest
            ) == 0)
                return null;
            writer.Exec(
                "UPDATE learned_documents SET batch=$0 WHERE activation=$1 AND batch=$2",
                operation,
                activation,
                digest
            );
        }
        return writer.Rows(
            """
            SELECT id,revision FROM learned_documents
            WHERE activation=$0 AND batch=$1 ORDER BY rowid
            """,
            r => ReadDocument("local", r.GetString(0), r.GetInt64(1)),
            activation,
            operation
        ).ToArray();
    }

    private StoredDocument LearnDocument(
        BrainReceipt item,
        Discovery change,
        string[] events,
        string batch,
        string? model
    )
    {
        if (change.Definition is { } definition)
            LearnType(item.EventId, change, definition);
        StoredDocument? prior = change.Id == null ? null : ReadDocument("local", change.Id);
        if (prior is { EvidenceEvents: null })
            throw new ApiError(403, "protected_document");
        if (writer.Scalar("SELECT 1 FROM learned_types WHERE name=$0", change.Name) == null)
            throw new ApiError(403, "protected_definition");
        foreach (DocumentLink link in change.Links ?? [])
            if (link == null || !ReadDocument("local", link.Id).Personal)
                throw new ApiError(403, "protected_document");
        var edit = new DocumentEdit(
            change.Name,
            change.Version,
            prior?.RunId ?? item.RunId!,
            change.ExpectedRevision,
            change.Payload,
            change.Id,
            change.Links,
            true
        );
        StoredDocument document = WriteDocument(
            "local",
            edit,
            prior != null && prior.Version != change.Version,
            model
        );
        string[] sources = (prior?.EvidenceEvents ?? []).Union(DiscoverySources(change, events))
            .TakeLast(64).ToArray();
        writer.Exec(
            "INSERT INTO learned_documents VALUES($0,$1,$2,$3,$4)",
            document.Id,
            document.Revision,
            item.EventId,
            JsonSerializer.Serialize(sources),
            batch
        );
        OfferFinding(item, document);
        return document with { EvidenceEvents = sources };
    }

    private void LearnType(string source, Discovery change, DocumentDefinition definition)
    {
        if (definition.Name != change.Name || definition.Version != change.Version)
            throw new ApiError(422, "definition_mismatch");
        if (definition.Version == 1)
        {
            AddType("local", definition);
            writer.Exec("INSERT INTO learned_types VALUES($0,$1)", definition.Name, source);
            return;
        }
        if (writer.Scalar(
            "SELECT 1 FROM learned_types WHERE name=$0",
            definition.Name
        ) == null)
            throw new ApiError(403, "protected_definition");
        AddType("local", definition);
    }
}
