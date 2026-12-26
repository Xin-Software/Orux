using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.DiscoveryCycle;

namespace Orux.Application.Ledger;

internal sealed class ReferenceCollection(
    LedgerSession writer)
{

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
