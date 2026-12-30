using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

/// <summary>Carries discovery data.</summary>
public sealed record Discovery(
    string Name,
    int Version,
    JsonElement Payload,
    DocumentDefinition? Definition = null,
    string? Id = null,
    long ExpectedRevision = 0,
    DocumentLink[]? Links = null,
    [property: System.Text.Json.Serialization.JsonIgnore(
        Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string[]? Sources = null);

/// <summary>Carries replacement data.</summary>
public sealed record Replacement(
    string ContextId,
    long ExpectedRevision,
    string Level,
    string Summary,
    string[] Events);

internal sealed class LearningChanges(
    IDocumentStore documentData,
    IExecutionReader executionData,
    DiscoveryCycle Discovery,
    DocumentLibrary Documents,
    EffortHistory Effort,
    MemoryRecallIndex Memory)
{
    // The receipt survives forgetting a document. Only surviving revisions carry payloads.
    internal StoredDocument[]? ReplayLearning(string activation, string operation, string digest)
    {
        string? prior = (string?)documentData.ReadReplayLearning(
                                activation,
                                operation);
        if (prior != null && prior != digest)
            throw new ApiError(409, "idempotency_conflict");
        if (prior == null)
        {
            documentData.RememberReplay(activation, operation, digest);
            return null;
        }
        return documentData.ReplayLearning(activation, operation)
            .Select(r => Documents.ReadDocument("local", r.Id, r.Revision)).ToList().ToArray();
    }

    internal StoredDocument LearnDocument(
        BrainReceipt item,
        Discovery change,
        string[] events,
        string batch,
        string? model)
    {
        Memory.PrepareLearningType(item, change);
        StoredDocument? prior =
            change.Id == null ? null : Documents.ReadDocument("local", change.Id);
        if (prior is { EvidenceEvents: null })
            throw new ApiError(403, "protected_document");
        if (!documentData.HasName(change.Name))
            throw new ApiError(403, "protected_definition");
        foreach (DocumentLink link in change.Links ?? [])
            if (link == null || !Documents.ReadDocument("local", link.Id).Personal)
                throw new ApiError(403, "protected_document");
        var edit = new DocumentEdit(
            change.Name,
            change.Version,
            prior?.RunId ?? item.RunId!,
            change.ExpectedRevision,
            change.Payload,
            change.Id,
            change.Links,
            true);
        StoredDocument document = documentData.WriteDocument(
            executionData,
            "local",
            edit,
            prior != null && prior.Version != change.Version,
            model);
        string[] sources =
            (prior?.EvidenceEvents ?? []).Union(Effort.DiscoverySources(change, events))
            .TakeLast(64).ToArray();
        documentData.LearnDocument(
            document.Id,
            document.Revision,
            item.EventId,
            JsonSerializer.Serialize(sources),
            batch);
        Memory.IndexAssociations(document);
        Discovery.OfferFinding(item, document);
        return document with { EvidenceEvents = sources };
    }

    internal void LearnType(string source, Discovery change, DocumentDefinition definition)
    {
        if (definition.Name != change.Name || definition.Version != change.Version)
            throw new ApiError(422, "definition_mismatch");
        if (definition.Version == 1)
        {
            documentData.AddType("local", definition);
            documentData.LearnType(definition.Name, source);
            return;
        }
        if (!documentData.HasName(definition.Name))
            throw new ApiError(403, "protected_definition");
        documentData.AddType("local", definition);
    }
}
