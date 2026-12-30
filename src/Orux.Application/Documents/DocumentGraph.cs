using static Orux.Application.Recall.ExchangeTraversal;
using static Orux.Application.Recall.EvidenceSelection;
using static Orux.Application.Conversations.DialogueRecall;
using Orux.Core;

namespace Orux.Application.Documents;

/// <summary>Provides document library operations.</summary>
public sealed partial class DocumentLibrary
{
    private List<StoredDocument> DocumentNeighbours(StoredDocument seed)
    {
        List<string> ids = relationshipData.DocumentNeighbours(
                               seed.Id,
                               seed.Revision);
        return ids.Select(id => ReadDocument("local", id)).ToList();
    }

    private StoredDocument ScopeLinks(StoredDocument doc)
    {
        if (doc.Links.Length == 0)
            return doc;
        List<DocumentLink> links =
            relationshipData.ScopeLinks(doc.Id, doc.Revision)
                .Select(r => new DocumentLink(r.Kind, r.Dst)).ToList();
        return doc with { Links = links.ToArray() };
    }

    internal DocumentMatches GraphDocuments(DocumentMatches matches, int limit, GraphMode mode)
    {
        StoredDocument[] seeds = matches.Items.Where(
            d => revisions.CurrentDocument(new("local", true), d.Id) == d.Revision)
            .Take(limit).ToArray();
        if (mode == GraphMode.Direct)
            return new(seeds.Select(ScopeLinks).ToArray(), matches.SemanticComplete);
        HashSet<string> visited = [];
        var ordered = new List<StoredDocument>();
        foreach (StoredDocument seed in seeds)
            VisitDocument(seed, visited, ordered, 0);
        return new(ordered.Take(limit).Select(ScopeLinks).ToArray(), matches.SemanticComplete);
    }

    private void VisitDocument(
        StoredDocument seed,
        HashSet<string> visited,
        List<StoredDocument> ordered,
        int depth)
    {
        if (visited.Count >= 24 || !visited.Add(seed.Id))
            return;
        List<StoredDocument> neighbours = DocumentNeighbours(seed);
        if (depth < 3)
            foreach (StoredDocument child in neighbours.Where(
                d => d.Links.Any(l => l.Id == seed.Id && l.Kind == "supersedes")))
                VisitDocument(child, visited, ordered, depth + 1);
        ordered.Add(seed);
        if (depth == 0)
            foreach (StoredDocument child in neighbours)
                VisitDocument(child, visited, ordered, depth + 1);
    }

    internal static void AddDocumentEdges(
        List<Relationship> links,
        Candidate[] selected,
        Exchange[] turns)
    {
        StoredDocument[] docs = selected.Select(c => c.Content).OfType<StoredDocument>().ToArray();
        var order = docs.Select((doc, index) => (doc.Id, index)).ToDictionary(
            item => item.Id,
            item => item.index);
        foreach (StoredDocument doc in docs)
        {
            string source = "document:" + doc.Id;
            // ScopeLinks already checked target revisions and visibility. Keep selection order.
            foreach (DocumentLink link in doc.Links.Where(l => order.ContainsKey(l.Id))
                .OrderBy(l => order[l.Id]).ThenBy(l => l.Kind, StringComparer.Ordinal))
                links.Add(new(source, link.Kind, "document:" + link.Id, "link"));
            foreach (Exchange turn in turns)
                if (doc.EvidenceEvents?.Contains(turn.EventId) == true)
                    links.Add(new(source, "derivedFrom", "event:" + turn.EventId, "record"));
        }
    }
}
