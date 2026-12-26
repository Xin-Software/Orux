using Orux.Core;
using static Orux.Persistence.Sqlite.ConversationAttention;
using static Orux.Persistence.Sqlite.MemoryRecallIndex;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DocumentLibrary
{
    internal void InitializeDocumentGraph()
    {
        if (writer.Scalar("SELECT 1 FROM sqlite_master WHERE name='document_edges'") != null)
            return;
        writer.Execute(
            """
            CREATE TABLE document_edges(
                src TEXT REFERENCES documents(id) ON DELETE CASCADE,
                rev INTEGER,dst TEXT REFERENCES documents(id) ON DELETE CASCADE,
                target_rev INTEGER,kind TEXT,PRIMARY KEY(src,rev,dst,kind));
            CREATE INDEX incoming_document ON document_edges(dst,target_rev,kind);
            CREATE VIEW document_adjacency AS
                SELECT v.id src,v.revision rev,d.id dst,d.revision target_rev,
                       json_extract(j.value,'$.Kind') kind
                FROM document_versions v JOIN json_each(v.links) j
                JOIN documents d ON d.id=json_extract(j.value,'$.Id');
            INSERT INTO document_edges SELECT a.* FROM document_adjacency a
                JOIN documents d ON a.src=d.id AND a.rev=d.revision;
            CREATE TRIGGER index_document_edge AFTER INSERT ON document_versions BEGIN
                INSERT INTO document_edges SELECT * FROM document_adjacency
                    WHERE src=NEW.id AND rev=NEW.revision;
            END;
            """);
    }

    private List<StoredDocument> DocumentNeighbours(StoredDocument seed)
    {
        List<string> ids = writer.Relationship.DocumentEdges.DocumentNeighbours(
                               seed.Id,
                               seed.Revision);
        return ids.Select(id => ReadDocument("local", id)).ToList();
    }

    private StoredDocument ScopeLinks(StoredDocument doc)
    {
        if (doc.Links.Length == 0)
            return doc;
        List<DocumentLink> links =
            writer.Relationship.DocumentEdges.ScopeLinks(doc.Id, doc.Revision)
                .Select(r => new DocumentLink(r.Kind, r.Dst)).ToList();
        return doc with { Links = links.ToArray() };
    }

    internal DocumentMatches GraphDocuments(DocumentMatches matches, int limit, GraphMode mode)
    {
        StoredDocument[] seeds = matches.Items.Where(
            d => CurrentDocument(new("local", true), d.Id) == d.Revision).Take(limit).ToArray();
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
