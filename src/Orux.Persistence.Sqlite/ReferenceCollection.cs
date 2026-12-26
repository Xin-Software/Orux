using System.Text.Json.Nodes;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.AttentionCommands;
using static Orux.Persistence.Sqlite.DiscoveryCommands;
using static Orux.Persistence.Sqlite.DocumentQueries;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed class ReferenceCommands(
    SqliteWriteContext writer,
    Catalog Catalog,
    DocumentQueries Documents)
{
    internal void InitializeReferences() => writer.Execute(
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
        """);

    internal object References()
    {
        lock (writer.Sync)
            return writer.Document.ApprovedReferences.References()
                .Select(r => new { id = r.Id, revision = r.Revision }).ToList();
    }

    internal object ApproveReference(string id, long revision, bool enabled) => writer.Write(
        () =>
        {
            if (revision < 1)
                throw new ApiError(422, "invalid_reference");
            if (enabled)
            {
                StoredDocument source = Documents.ReadDocument("local", id);
                if (source.Personal || source.Revision != revision)
                    throw new ApiError(422, "invalid_reference");
                writer.Document.ApprovedReferences.InsertApproveReference(id, revision);
                CheckCollectionSize();
            }
            else
                writer.Document.ApprovedReferences.DeleteApproveReference(id, revision);
            return References();
        });

    private void CheckCollectionSize()
    {
        writer.Document.ApprovedReferences.DeleteCheckCollectionSize();
        if ((long)writer.Document.ApprovedReferences.Count()! > 64)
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
            var claims = writer.Document.ApprovedReferences.Explore(
                             terms,
                             offset,
                             Guid.NewGuid().ToString("N")).Select(r => new
                             {
                                 reference = Citation(r.Id, r.Revision, r.Version, now),
                                 excerpt = r.Excerpt,
                                 truncated = r.Truncated,
                             }).ToList();
            foreach (var claim in claims)
                RegisterRead(run, item.RunId!, claim.reference);
            return new { topic, questions = request["questions"], claims };
        });

    private static void RequireResearch(BrainReceipt item)
    {
        if (!IsDiscovery(item.EventId))
            throw new ApiError(403, "forbidden");
    }

    private static SourceReference Citation(string id, long revision, int version, string now) =>
        new($"ref/{id}/{revision}", id, revision, version, now, "external_claim");

    private void RegisterRead(string run, string root, SourceReference source)
    {
        writer.Document.ReferenceReads.InsertRegisterRead(
            run,
            root,
            source.Id,
            source.Revision,
            source.RetrievedAt);
    }

    internal object Research(string run, BrainReceipt item, string interpretation) =>
        writer.Write<object>(
            () =>
            {
                RequireResearch(item);
                SourceReference[] sources = ResearchSources(run, item.RunId!);
                if ((long)writer.Document.ReferenceReads.CountRun(run)! != sources.Length)
                    return new { status = "revoked" };
                if (sources.Length == 0)
                {
                    object? any = writer.Document.ApprovedReferences.ReadResearch();
                    return new { status = any == null ? "unavailable" : "no_current_matches" };
                }
                Catalog.Secrets.Reject(interpretation);
                writer.Document.ReferenceReads.UpdateResearch(run);
                return new
                {
                    status = "found",
                    sources,
                    fullPage = sources.Length == 4,
                    kind = "inference",
                    interpretation = Excerpt(interpretation, 1200),
                    truncated = interpretation.Length > 1200,
                };
            });

    private SourceReference[] ResearchSources(string run, string root) =>
        writer.Document.ApprovedReferences.ResearchSources(run, root)
            .Select(r => Citation(r.Id, r.Revision, r.Version, r.Retrieved)).ToList().ToArray();

    private SourceReference ReadCitation(string root, string reference) =>
        writer.Document.ReferenceReads.ReadCitation(root, reference)
            .Select(r => Citation(r.Id, r.Revision, r.Version, r.Retrieved)).SingleOrDefault()
                ?? throw new ApiError(403, "reference_unavailable");

    internal Discovery SelectCitations(
        BrainReceipt item,
        Discovery change,
        List<SourceReference> citations)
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

    internal StoredDocument Cite(
        StoredDocument result,
        List<SourceReference> citations)
    {
        if (citations.Count == 0)
            return result;
        SourceReference[] references = citations.DistinctBy(c => c.Reference).ToArray();
        if (references.Length > 16)
            throw new ApiError(422, "too_many_references");
        writer.Document.ReferenceCitations.InsertCite(
            result.Id,
            result.Revision,
            JsonSerializer.Serialize(references));
        return result with { References = references };
    }
}
