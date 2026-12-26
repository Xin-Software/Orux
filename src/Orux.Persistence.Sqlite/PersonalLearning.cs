using System.Security.Cryptography;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.DiscoveryCommands;
using static Orux.Persistence.Sqlite.MemoryQueries;

namespace Orux.Persistence.Sqlite;

internal sealed class PersonalLearning(
    SqliteWriteContext writer,
    DiscoveryCommands Discovery,
    DocumentQueries Documents,
    EffortQueries Effort,
    ReferenceCommands ResearchQueries,
    LearningChanges Changes,
    ActivationQueries Activation)
{
    internal const string FindingType = "orux.discovery";
    internal const string KnowledgeType = "orux.knowledge";

    internal object PendingDiscoveries(BrainReceipt item)
    {
        lock (writer.Sync)
        {
            (_, BrainSettings settings, bool external) = Activation.Activation(item.RunId!);
            if (external)
                throw new ApiError(403, "forbidden");
            return writer.Document.Documents.PendingDiscoveries(
                       FindingType,
                       Math.Min(4, settings.RecallLimit)).Select(r => new
                       {
                           id = r.Id,
                           revision = r.Revision,
                           scope = r.Content,
                       }).ToList();
        }
    }

    internal void RecordLearningReads(BrainReceipt item, IEnumerable<StoredDocument> documents)
    {
        if (item.RunId == null)
            return;
        foreach (StoredDocument document in documents.Where(d => d.EvidenceEvents != null))
            writer.Document.LearningReads.InsertRecordLearningReads(
                item.RunId,
                document.Id,
                document.Revision);
    }

    internal object PersonalChange(
        BrainReceipt item,
        string operation,
        Discovery change,
        string? model) => writer.Write<object>(
            () =>
        {
            if (Activation.Activation(item.RunId!).External)
                throw new ApiError(403, "forbidden");
            string digest = Convert.ToHexString(
                SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(change)));
            if (Changes.ReplayLearning(item.EventId, operation, digest) is { } saved)
                return saved.Length == 0 ? new { forgotten = true } : saved.Single();
            StoredDocument? prior = change.Id is { } id
                ? CheckLearningRevision(item, id, change.ExpectedRevision) : null;
            if (change.Name is FindingType or KnowledgeType)
                EnsureFindingType(item, change);
            (Discovery resolved, string[] events, List<SourceReference> citations) =
                ResolveEvidence(item, change, prior);
            StoredDocument result = Changes.LearnDocument(
                item,
                resolved,
                events,
                operation,
                model);
            RecordLearningReads(item, [result]);
            return ResearchQueries.Cite(result, citations);
        });

    private (Discovery Change, string[] Events, List<SourceReference> Citations) ResolveEvidence(
        BrainReceipt item,
        Discovery change,
        StoredDocument? prior)
    {
        List<SourceReference> citations = [];
        change = ResearchQueries.SelectCitations(item, change, citations);
        bool externalOnly = change.Sources == null && citations.Count > 0;
        citations.AddRange(prior?.References ?? []);
        string[] events = PersonalSources(item, change, citations);
        if (change.Links == null && prior != null)
            change = change with { Links = SurvivingLinks(prior) };
        return (change, externalOnly ? [] : events, citations);
    }

    // Retaining existing relationships adds no evidence. An explicit empty array clears them.
    private DocumentLink[] SurvivingLinks(StoredDocument prior) => prior.Links.Where(
        link => Documents.CurrentDocument(new("local", true), link.Id) != null).ToArray();

    private StoredDocument CheckLearningRevision(BrainReceipt item, string id, long expected)
    {
        StoredDocument current = Documents.ReadDocument("local", id);
        if (current.EvidenceEvents == null)
            throw new ApiError(403, "protected_document");
        if (expected != current.Revision || !ReadRevision(item, current))
            throw new ApiError(409, "document_conflict");
        return current;
    }

    internal bool ReadRevision(BrainReceipt item, StoredDocument document) =>
        writer.Document.LearningReads.ReadRevision(
                                item.RunId,
                                document.Id,
                                document.Revision) != null;

    internal object LearningConflict(BrainReceipt item, string id)
    {
        lock (writer.Sync)
        {
            (_, BrainSettings settings, bool external) = Activation.Activation(item.RunId!);
            StoredDocument current = Documents.ReadDocument("local", id);
            if (external || current.EvidenceEvents == null)
                throw new ApiError(403, "forbidden");
            if (FitEvidence([current], settings.RecallLimit).Length == 0)
                return new { error = "document_conflict", id, current.Revision };
            RecordLearningReads(item, [current]);
            return new { error = "document_conflict", current };
        }
    }

    private string[] PersonalSources(
        BrainReceipt item,
        Discovery change,
        List<SourceReference> citations)
    {
        List<string> events = [];
        foreach (DocumentLink link in change.Links ?? [])
        {
            if (link == null)
                throw new ApiError(422, "invalid_links");
            StoredDocument source = Documents.ReadDocument("local", link.Id);
            if (!ReadRevision(item, source))
                throw new ApiError(409, "evidence_conflict");
            events.AddRange(source.EvidenceEvents!);
            citations.AddRange(source.References ?? []);
        }
        string? origin = IsDiscovery(item.EventId)
            ? Discovery.DiscoveryOrigin(item.EventId) : item.EventId;
        // A research trigger identifies the work. Only selected sources support the claim.
        if (origin != null
            && (change.Sources != null || (events.Count == 0 && citations.Count == 0)))
            events.Add(origin);
        if (change.Sources != null)
        {
            if (IsDiscovery(item.EventId) && change.Sources.Except(events).Any(
                id => !Discovery.DiscoveryMember(item.Text, id)))
                throw new ApiError(403, "evidence_unavailable");
            return Effort.DiscoverySources(change, events.ToArray(), requireCurrent: false);
        }
        return events.Distinct().TakeLast(64).ToArray();
    }

    private void EnsureFindingType(BrainReceipt item, Discovery change)
    {
        var text = new { type = "string" };
        JsonElement schema = JsonSerializer.SerializeToElement(
            new
            {
                type = "object",
                properties = new { finding = text, scope = text, uncertainty = text },
                required = new[] { "finding", "scope", "uncertainty" },
            });
        var definition = new DocumentDefinition(
            change.Name,
            1,
            schema,
            new(["scope"], ["finding", "scope"]));
        EnsurePersonalType(item, change, definition);
    }

    internal void EnsurePersonalType(
        BrainReceipt item,
        Discovery change,
        DocumentDefinition definition)
    {
        // An earlier installation may already own this name. Never adopt a different schema.
        if (writer.Document.DocumentTypes.ReadEnsurePersonalType(change.Name) is not string prior)
            Changes.LearnType(item.EventId, change, definition);
        else if (prior != JsonSerializer.Serialize(definition))
            throw new ApiError(403, "protected_definition");
    }

    internal DocumentDefinition PersonalDefinition(
        BrainReceipt item,
        string operation,
        DocumentDefinition definition) => writer.Write(
            () =>
        {
            if (Activation.Activation(item.RunId!).External)
                throw new ApiError(403, "forbidden");
            string digest = Convert.ToHexString(
                SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(definition)));
            if (Changes.ReplayLearning(item.EventId, operation, digest) == null)
                Changes.LearnType(
                    item.EventId,
                    new(definition.Name, definition.Version, default),
                    definition);
            return definition;
        });
}
