using static Orux.Application.Exploration.DiscoveryEvents;

namespace Orux.Application.Learning;

/// <summary>Provides personal learning operations.</summary>
public sealed class PersonalLearning
{
    /// <summary>Identifies a consolidated experience with separate navigation fields.</summary>
    public const string OverviewType = "orux.overview";

    private readonly IDocumentReader Documents;
    private readonly ExperienceSources Effort;
    private readonly ReferenceCollection ResearchQueries;
    private readonly LearningReads learningReads;
    private readonly DiscoveryQueue discoveryQueue;
    private readonly DocumentRevisionReader revisions;

    internal PersonalLearning(
        IDocumentReader Documents,
        ExperienceSources Effort,
        ReferenceCollection ResearchQueries,
        LearningReads learningReads,
        DiscoveryQueue discoveryQueue,
        DocumentRevisionReader revisions)
    {
        this.Documents = Documents;
        this.Effort = Effort;
        this.ResearchQueries = ResearchQueries;
        this.learningReads = learningReads;
        this.discoveryQueue = discoveryQueue;
        this.revisions = revisions;
    }

    /// <summary>Identifies finding type.</summary>
    public const string FindingType = "orux.discovery";
    /// <summary>Identifies knowledge type.</summary>
    public const string KnowledgeType = "orux.knowledge";

    internal (Discovery Change, string[] Events, List<SourceReference> Citations) ResolveEvidence(
        BrainReceipt item,
        Discovery change,
        StoredDocument? prior)
    {
        List<SourceReference> citations = [];
        change = ResearchQueries.SelectCitations(item, change, citations);
        change = ResolveWindowSources(item, change, citations.Count);
        bool externalOnly = change.Sources == null && citations.Count > 0;
        citations.AddRange(prior?.References ?? []);
        string[] events = PersonalSources(item, change, citations);
        if (change.Links == null && prior != null)
            change = change with { Links = SurvivingLinks(prior) };
        return (change, externalOnly ? [] : events, citations);
    }

    private Discovery ResolveWindowSources(BrainReceipt item, Discovery change, int citations)
    {
        if (!Progressive || !IsDiscovery(item.EventId))
            return change;
        if (discoveryQueue.WindowSources(DiscoveryItem(item.EventId)).Length == 0)
            return change;
        if (change.Sources is { } sources)
            return change with
            {
                Sources = sources.Select(discoveryQueue.ResolveSource).ToArray(),
            };
        if (Lineage && citations == 0)
            throw new ApiError(422, "invalid_evidence");
        return change;
    }

    // Retaining existing relationships adds no evidence. An explicit empty array clears them.
    private DocumentLink[] SurvivingLinks(StoredDocument prior) => prior.Links.Where(
        link => revisions.CurrentDocument(new("local", true), link.Id) != null).ToArray();

    internal StoredDocument CheckLearningRevision(BrainReceipt item, string id, long expected)
    {
        StoredDocument current = Documents.RequireDocument("local", id);
        if (current.EvidenceEvents == null)
            throw new ApiError(403, "protected_document");
        if (expected != current.Revision || !learningReads.ReadRevision(item, current))
            throw new ApiError(409, "document_conflict");
        return current;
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
            StoredDocument source = Documents.RequireDocument("local", link.Id);
            if (!learningReads.ReadRevision(item, source))
                throw new ApiError(409, "evidence_conflict");
            events.AddRange(source.EvidenceEvents!);
            citations.AddRange(source.References ?? []);
        }
        string? origin = IsDiscovery(item.EventId)
            ? discoveryQueue.DiscoveryOrigin(item.EventId) : item.EventId;
        // A research trigger identifies the work. Only selected sources support the claim.
        if (origin != null
            && (change.Sources != null || (events.Count == 0 && citations.Count == 0)))
            events.Add(origin);
        return change.Sources == null
            ? events.Distinct().TakeLast(64).ToArray()
            : SelectedSources(item, change, events);
    }

    private string[] WindowEvidence(BrainReceipt item, Discovery change, string[] ids)
    {
        string[] selected = change.Sources!;
        if (selected.Length is 0 or > 32)
            throw new ApiError(422, "invalid_evidence");
        foreach (string source in selected.Except(ids))
            if (!discoveryQueue.Delivered(item.RunId, source))
                throw new ApiError(403, "evidence_unavailable");
        return Effort.DiscoverySources(change, selected, requireCurrent: false);
    }

    private string[] SelectedSources(BrainReceipt item, Discovery change, List<string> events)
    {
        if (IsDiscovery(item.EventId))
        {
            string[] ids = discoveryQueue.WindowSources(DiscoveryItem(item.EventId));
            if (ids.Length > 0)
            {
                return WindowEvidence(item, change, ids);
            }
            if (change.Sources!.Except(events).Any(
                id => !discoveryQueue.DiscoveryMember(item.Text, id)))
                throw new ApiError(403, "evidence_unavailable");
        }
        return Effort.DiscoverySources(change, events.ToArray(), requireCurrent: false);
    }
}
