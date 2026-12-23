using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private void InitializeDocumentGraph()
    {
        if (writer.Scalar("SELECT 1 FROM sqlite_master WHERE name='document_edges'") != null)
            return;
        writer.Exec(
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
            """
        );
    }

    private List<StoredDocument> DocumentNeighbours(StoredDocument seed)
    {
        List<string> ids = writer.Rows(
            """
            SELECT d.id FROM document_edges e JOIN documents d
                ON d.id=CASE WHEN e.dst=$0 THEN e.src ELSE e.dst END
            WHERE ((e.dst=$0 AND e.target_rev=$1 AND e.rev=d.revision)
                OR (e.src=$0 AND e.rev=$1 AND e.target_rev=d.revision))
                AND d.owner='local' AND d.personal=1
            ORDER BY e.kind='supersedes' AND e.dst=$0 DESC,e.kind='contradicts' DESC,d.rowid DESC
            LIMIT 8
            """,
            r => r.GetString(0),
            seed.Id,
            seed.Revision
        );
        return ids.Select(id => ReadDocument("local", id)).ToList();
    }

    private StoredDocument ScopeLinks(StoredDocument doc)
    {
        if (doc.Links.Length == 0)
            return doc;
        List<DocumentLink> links = writer.Rows(
            """
            SELECT e.kind,e.dst FROM document_edges e JOIN documents d ON d.id=e.dst
            WHERE e.src=$0 AND e.rev=$1 AND d.revision=e.target_rev
                AND d.personal=1 AND d.owner='local' ORDER BY e.rowid
            """,
            r => new DocumentLink(r.GetString(0), r.GetString(1)),
            doc.Id,
            doc.Revision
        );
        return doc with { Links = links.ToArray() };
    }

    private DocumentMatches GraphDocuments(DocumentMatches matches, int limit, GraphMode mode)
    {
        StoredDocument[] seeds = matches.Items.Where(
            d => CurrentDocument(new("local", true), d.Id) == d.Revision
        ).Take(limit).ToArray();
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
        int depth
    )
    {
        if (visited.Count >= 24 || !visited.Add(seed.Id))
            return;
        List<StoredDocument> neighbours = DocumentNeighbours(seed);
        if (depth < 3)
            foreach (StoredDocument child in neighbours.Where(
                d => d.Links.Any(l => l.Id == seed.Id && l.Kind == "supersedes")
            ))
                VisitDocument(child, visited, ordered, depth + 1);
        ordered.Add(seed);
        if (depth == 0)
            foreach (StoredDocument child in neighbours)
                VisitDocument(child, visited, ordered, depth + 1);
    }

    private void AddDocumentEdges(
        List<Relationship> links,
        Candidate[] selected,
        Exchange[] turns
    )
    {
        StoredDocument[] docs = selected.Select(c => c.Content).OfType<StoredDocument>().ToArray();
        foreach (StoredDocument doc in docs)
        {
            string source = "document:" + doc.Id;
            foreach (StoredDocument dest in docs)
                links.AddRange(
                    writer.Rows(
                        """
                        SELECT kind FROM document_edges
                        WHERE src=$0 AND rev=$1 AND dst=$2 AND target_rev=$3
                        """,
                        r => new Relationship(
                            source,
                            r.GetString(0),
                            "document:" + dest.Id,
                            "link"
                        ),
                        doc.Id,
                        doc.Revision,
                        dest.Id,
                        dest.Revision
                    )
                );
            foreach (Exchange turn in turns)
                if (doc.EvidenceEvents?.Contains(turn.EventId) == true)
                    links.Add(new(source, "derivedFrom", "event:" + turn.EventId, "record"));
        }
    }
}
