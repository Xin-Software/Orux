using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.DiscoveryCycle;

namespace Orux.Application.Ledger;

/// <summary>Provides personal learning operations.</summary>
public sealed class PersonalLearning
{
    private readonly LedgerSession writer;
    private readonly DiscoveryCycle Discovery;
    private readonly DocumentLibrary Documents;
    private readonly EffortHistory Effort;
    private readonly ReferenceCollection ResearchQueries;
    private readonly LearningChanges Changes;

    internal PersonalLearning(
        LedgerSession writer,
        DiscoveryCycle Discovery,
        DocumentLibrary Documents,
        EffortHistory Effort,
        ReferenceCollection ResearchQueries,
        LearningChanges Changes)
    {
        this.writer = writer;
        this.Discovery = Discovery;
        this.Documents = Documents;
        this.Effort = Effort;
        this.ResearchQueries = ResearchQueries;
        this.Changes = Changes;
    }

    /// <summary>Identifies finding type.</summary>
    public const string FindingType = "orux.discovery";
    /// <summary>Identifies knowledge type.</summary>
    public const string KnowledgeType = "orux.knowledge";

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

    internal (Discovery Change, string[] Events, List<SourceReference> Citations) ResolveEvidence(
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

    internal StoredDocument CheckLearningRevision(BrainReceipt item, string id, long expected)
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

    internal void EnsureFindingType(BrainReceipt item, Discovery change)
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
}
