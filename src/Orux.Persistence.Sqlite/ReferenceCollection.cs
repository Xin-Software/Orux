using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private void InitializeReferences() => writer.Exec(
        """
        CREATE TABLE IF NOT EXISTS approved_references(
            id TEXT,revision INTEGER,PRIMARY KEY(id,revision),
            FOREIGN KEY(id,revision) REFERENCES document_versions(id,revision) ON DELETE CASCADE
        ) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS reference_reads(
            run TEXT REFERENCES runs(id),root TEXT REFERENCES runs(id),id TEXT,
            revision INTEGER,retrieved TEXT,released INTEGER,
            PRIMARY KEY(run,id,revision)
        ) WITHOUT ROWID;
        CREATE INDEX IF NOT EXISTS reference_roots ON reference_reads(root,id,revision);
        CREATE TABLE IF NOT EXISTS reference_citations(
            id TEXT,revision INTEGER,citations TEXT,PRIMARY KEY(id,revision),
            FOREIGN KEY(id,revision) REFERENCES learned_documents(id,revision) ON DELETE CASCADE
        ) WITHOUT ROWID;
        """
    );

    private const string ApprovedReferences =
        """
        FROM approved_references a JOIN documents d USING(id,revision)
        JOIN document_versions v USING(id,revision)
        """;

    private const string AvailableReferences = " WHERE d.owner='local' AND d.personal=0";
    private const string Collection = ApprovedReferences + AvailableReferences;

    internal object References()
    {
        lock (writer.Sync)
            return writer.Rows(
                "SELECT d.id,d.revision " + Collection + " ORDER BY d.id",
                r => new { id = r.GetString(0), revision = r.GetInt64(1) }
            );
    }

    internal object ApproveReference(string id, long revision, bool enabled) => writer.Write(
        () =>
        {
            if (revision < 1)
                throw new ApiError(422, "invalid_reference");
            if (enabled)
            {
                StoredDocument source = ReadDocument("local", id);
                if (source.Personal || source.Revision != revision)
                    throw new ApiError(422, "invalid_reference");
                writer.Exec(
                    "INSERT OR IGNORE INTO approved_references VALUES($0,$1)",
                    id,
                    revision
                );
                CheckCollectionSize();
            }
            else
                writer.Exec(
                    "DELETE FROM approved_references WHERE id=$0 AND revision=$1",
                    id,
                    revision
                );
            return References();
        }
    );

    private void CheckCollectionSize()
    {
        writer.Exec(
            """
            DELETE FROM approved_references WHERE NOT EXISTS (
                SELECT 1 FROM documents d WHERE d.id=approved_references.id
                AND d.revision=approved_references.revision)
            """
        );
        if ((long)writer.Scalar("SELECT count(*) FROM approved_references")! > 64)
            throw new ApiError(409, "reference_capacity");
    }

    internal object Explore(string run, BrainReceipt item, JsonObject request) => writer.Write(
        () =>
        {
            RequireResearch(item);
            string topic = (string?)request["topic"] ?? "";
            if (topic.Length is 0 or > 128 || request.ToJsonString().Length > 2048)
                throw new ApiError(422, "invalid_topic");
            string[] words = DocumentWords().Matches(topic)
                .Select(m => m.Value).Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToArray();
            if (words.Length == 0)
                throw new ApiError(422, "invalid_topic");
            // Only topic tokens enter this local lookup. Never forward a context to a source.
            string terms = string.Join(" OR ", words.Select(word => $"\"{word}\""));
            int offset = (int?)request["offset"] ?? 0;
            if (offset is < 0 or >= 64)
                throw new ApiError(422, "invalid_offset");
            string now = Now();
            var claims = writer.Rows(
                """
                SELECT d.id,d.revision,v.version,
                    CASE WHEN length(v.payload)<=768 THEN v.payload
                        ELSE substr(content,max(1,instr(highlight(document_search,0,$2,''),$2)-240),
                                    768) END,
                    length(v.payload)>768
                """ + " " + ApprovedReferences +
                """
                 JOIN document_search ON document_search.rowid=d.rowid
                """ + AvailableReferences +
                " AND document_search MATCH $0 ORDER BY rank,d.id LIMIT 4 OFFSET $1",
                r => new
                {
                    reference = Citation(r.GetString(0), r.GetInt64(1), r.GetInt32(2), now),
                    excerpt = r.GetString(3),
                    truncated = r.GetBoolean(4),
                },
                terms,
                offset,
                Guid.NewGuid().ToString("N")
            );
            foreach (var claim in claims)
                RegisterRead(run, item.RunId!, claim.reference);
            return new { topic, questions = request["questions"], claims };
        }
    );

    private static void RequireResearch(BrainReceipt item)
    {
        if (!IsDiscovery(item.EventId))
            throw new ApiError(403, "forbidden");
    }

    private static SourceReference Citation(string id, long revision, int version, string now) =>
        new($"ref/{id}/{revision}", id, revision, version, now, "external_claim");

    private void RegisterRead(string run, string root, SourceReference source)
    {
        writer.Exec(
            "INSERT OR IGNORE INTO reference_reads VALUES($0,$1,$2,$3,$4,0)",
            run,
            root,
            source.Id,
            source.Revision,
            source.RetrievedAt
        );
    }

    internal object Research(string run, BrainReceipt item, string interpretation) =>
        writer.Write<object>(
            () =>
            {
                RequireResearch(item);
                SourceReference[] sources = ResearchSources(run, item.RunId!);
                if ((long)writer.Scalar(
                    "SELECT count(*) FROM reference_reads WHERE run=$0",
                    run
                )! != sources.Length)
                    return new { status = "revoked" };
                if (sources.Length == 0)
                {
                    object? any = writer.Scalar("SELECT 1 " + Collection + " LIMIT 1");
                    return new { status = any == null ? "unavailable" : "no_current_matches" };
                }
                Catalog.Secrets.Reject(interpretation);
                writer.Exec("UPDATE reference_reads SET released=1 WHERE run=$0", run);
                return new
                {
                    status = "found",
                    sources,
                    fullPage = sources.Length == 4,
                    kind = "inference",
                    interpretation = Excerpt(interpretation, 1200),
                    truncated = interpretation.Length > 1200,
                };
            }
        );

    private SourceReference[] ResearchSources(string run, string root) =>
        writer.Rows(
            "SELECT d.id,d.revision,v.version,rr.retrieved "
                + ApprovedReferences + " JOIN reference_reads rr USING(id,revision)"
                + AvailableReferences +
            " AND rr.run=$0 AND rr.root=$1 ORDER BY d.id LIMIT 4",
            r => Citation(r.GetString(0), r.GetInt64(1), r.GetInt32(2), r.GetString(3)),
            run,
            root
        ).ToArray();

    private SourceReference ReadCitation(string root, string reference) => writer.Rows(
        """
        SELECT d.id,d.revision,v.version,rr.retrieved FROM reference_reads rr
        JOIN approved_references a USING(id,revision)
        JOIN documents d USING(id,revision)
        JOIN document_versions v USING(id,revision)
        WHERE rr.root=$0 AND rr.released=1 AND d.owner='local' AND d.personal=0
        AND 'ref/'||d.id||'/'||d.revision=$1 ORDER BY rr.retrieved DESC,rr.run LIMIT 1
        """,
        r => Citation(r.GetString(0), r.GetInt64(1), r.GetInt32(2), r.GetString(3)),
        root,
        reference
    ).SingleOrDefault() ?? throw new ApiError(403, "reference_unavailable");

    private Discovery SelectCitations(
        BrainReceipt item,
        Discovery change,
        List<SourceReference> citations
    )
    {
        if (change.Sources == null || !IsDiscovery(item.EventId))
            return change;
        if (change.Sources.Length is 0 or > 32)
            throw new ApiError(422, "invalid_evidence");
        List<string> events = [];
        foreach (string source in change.Sources)
        {
            if (source == null)
                throw new ApiError(422, "invalid_evidence");
            if (source.StartsWith("ref/", StringComparison.Ordinal))
                citations.Add(ReadCitation(item.RunId!, source));
            else
                events.Add(source);
        }
        return change with { Sources = events.Count == 0 ? null : events.ToArray() };
    }

    private StoredDocument Cite(
        StoredDocument result,
        List<SourceReference> citations
    )
    {
        if (citations.Count == 0)
            return result;
        SourceReference[] references = citations.DistinctBy(c => c.Reference).ToArray();
        if (references.Length > 16)
            throw new ApiError(422, "too_many_references");
        writer.Exec(
            "INSERT INTO reference_citations VALUES($0,$1,$2)",
            result.Id,
            result.Revision,
            JsonSerializer.Serialize(references)
        );
        return result with { References = references };
    }
}
