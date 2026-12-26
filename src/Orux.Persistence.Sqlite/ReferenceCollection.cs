using static Orux.Persistence.Sqlite.ReferenceCollection;
using Orux.Application;
using System.Text.Json.Nodes;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.ConversationAttention;
using static Orux.Persistence.Sqlite.DiscoveryCycle;
using static Orux.Persistence.Sqlite.DocumentLibrary;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed class ReferenceCollection(
    SqliteWriteContext writer)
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

    internal void CheckCollectionSize()
    {
        writer.Document.ApprovedReferences.DeleteCheckCollectionSize();
        if ((long)writer.Document.ApprovedReferences.Count()! > 64)
            throw new ApiError(409, "reference_capacity");
    }

    internal static void RequireResearch(BrainReceipt item)
    {
        if (!IsDiscovery(item.EventId))
            throw new ApiError(403, "forbidden");
    }

    internal static SourceReference Citation(string id, long revision, int version, string now) =>
        new($"ref/{id}/{revision}", id, revision, version, now, "external_claim");

    internal void RegisterRead(string run, string root, SourceReference source)
    {
        writer.Document.ReferenceReads.InsertRegisterRead(
            run,
            root,
            source.Id,
            source.Revision,
            source.RetrievedAt);
    }

    internal SourceReference[] ResearchSources(string run, string root) =>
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

internal sealed record ReferencesQuery()
    : IQuery<object>;

internal sealed class ReferencesHandler(SqliteWriteContext writer)
    : QueryHandler<ReferencesQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(ReferencesQuery message)
    {
        lock (writer.Sync)
            return writer.Document.ApprovedReferences.References()
                .Select(r => new { id = r.Id, revision = r.Revision }).ToList();
    }
}

internal sealed record ApproveReferenceCommand(
    string Id,
    long Revision,
    bool Enabled)
    : ICommand<object>;

internal sealed class ApproveReferenceHandler(
    DocumentLibrary Documents,
    SqliteWriteContext writer,
    ReferenceCollection ledger)
    : CommandHandler<ApproveReferenceCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(ApproveReferenceCommand message)
    {
        string id = message.Id;
        long revision = message.Revision;
        if (revision < 1)
            throw new ApiError(422, "invalid_reference");
        if (message.Enabled)
        {
            StoredDocument source = Documents.ReadDocument("local", id);
            if (source.Personal || source.Revision != revision)
                throw new ApiError(422, "invalid_reference");
            writer.Document.ApprovedReferences.InsertApproveReference(id, revision);
            ledger.CheckCollectionSize();
        }
        else
            writer.Document.ApprovedReferences.DeleteApproveReference(id, revision);
        return writer.Queries.Get<ReferencesQuery, object>(new ReferencesQuery()).Value;
    }
}

internal sealed record ExploreCommand(
    string Run,
    BrainReceipt Item,
    JsonObject Request)
    : ICommand<object>;

internal sealed class ExploreHandler(
    SqliteWriteContext writer,
    ReferenceCollection ledger)
    : CommandHandler<ExploreCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(ExploreCommand message)
    {
        JsonObject request = message.Request;
        RequireResearch(message.Item);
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
            ledger.RegisterRead(message.Run, message.Item.RunId!, claim.reference);
        return new { topic, questions = request["questions"], claims };
    }
}

internal sealed record ResearchCommand(
    string Run,
    BrainReceipt Item,
    string Interpretation)
    : ICommand<object>;

internal sealed class ResearchHandler(
    SqliteWriteContext writer,
    Catalog Catalog,
    ReferenceCollection ledger)
    : CommandHandler<ResearchCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(ResearchCommand message)
    {
        string run = message.Run;
        string interpretation = message.Interpretation;
        RequireResearch(message.Item);
        SourceReference[] sources = ledger.ResearchSources(run, message.Item.RunId!);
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
    }
}
