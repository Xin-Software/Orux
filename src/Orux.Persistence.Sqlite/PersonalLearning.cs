using static Orux.Persistence.Sqlite.PersonalLearning;
using Orux.Application;
using System.Security.Cryptography;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.DiscoveryCycle;
using static Orux.Persistence.Sqlite.MemoryRecallIndex;

namespace Orux.Persistence.Sqlite;

internal sealed class PersonalLearning(
    SqliteWriteContext writer,
    DiscoveryCycle Discovery,
    DocumentLibrary Documents,
    EffortHistory Effort,
    ReferenceCollection ResearchQueries,
    LearningChanges Changes)
{
    internal const string FindingType = "orux.discovery";
    internal const string KnowledgeType = "orux.knowledge";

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

internal sealed record PendingDiscoveriesQuery(BrainReceipt Item)
    : IQuery<object>;

internal sealed class PendingDiscoveriesHandler(
    SqliteWriteContext writer)
    : QueryHandler<PendingDiscoveriesQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(PendingDiscoveriesQuery message)
    {
        BrainReceipt item = message.Item;
        lock (writer.Sync)
        {
            (_, BrainSettings settings, bool external) = writer.Queries.Get<
                ActivationQuery,
                (BrainReceipt Item, BrainSettings Settings, bool External)>(
                    new ActivationQuery(item.RunId!)).Value;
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
}

internal sealed record PersonalChangeCommand(
    BrainReceipt Item,
    string Operation,
    Discovery Change,
    string? Model)
    : ICommand<object>;

internal sealed class PersonalChangeHandler(
    ActivationContext Activation,
    LearningChanges Changes,
    ReferenceCollection ResearchQueries,
    PersonalLearning ledger)
    : CommandHandler<PersonalChangeCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(PersonalChangeCommand message)
    {
        BrainReceipt item = message.Item;
        Discovery change = message.Change;
        if (Activation.Queries.Get<
            ActivationQuery,
            (BrainReceipt Item, BrainSettings Settings, bool External)>(
                new ActivationQuery(item.RunId!)).Value.External)
            throw new ApiError(403, "forbidden");
        string digest = Convert.ToHexString(
            SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(change)));
        if (Changes.ReplayLearning(item.EventId, message.Operation, digest) is { } saved)
            return saved.Length == 0 ? new { forgotten = true } : saved.Single();
        StoredDocument? prior = change.Id is { } id
            ? ledger.CheckLearningRevision(item, id, change.ExpectedRevision) : null;
        if (change.Name is FindingType or KnowledgeType)
            ledger.EnsureFindingType(item, change);
        (Discovery resolved, string[] events, List<SourceReference> citations) =
            ledger.ResolveEvidence(item, change, prior);
        StoredDocument result = Changes.LearnDocument(
            item,
            resolved,
            events,
            message.Operation,
            message.Model);
        ledger.RecordLearningReads(item, [result]);
        return ResearchQueries.Cite(result, citations);
    }
}

internal sealed record LearningConflictQuery(BrainReceipt Item, string Id)
    : IQuery<object>;

internal sealed class LearningConflictHandler(
    SqliteWriteContext writer,
    DocumentLibrary Documents,
    PersonalLearning ledger)
    : QueryHandler<LearningConflictQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(LearningConflictQuery message)
    {
        string id = message.Id;
        lock (writer.Sync)
        {
            (_, BrainSettings settings, bool external) = writer.Queries.Get<
                ActivationQuery,
                (BrainReceipt Item, BrainSettings Settings, bool External)>(
                    new ActivationQuery(message.Item.RunId!)).Value;
            StoredDocument current = Documents.ReadDocument("local", id);
            if (external || current.EvidenceEvents == null)
                throw new ApiError(403, "forbidden");
            if (FitEvidence([current], settings.RecallLimit).Length == 0)
                return new { error = "document_conflict", id, current.Revision };
            ledger.RecordLearningReads(message.Item, [current]);
            return new { error = "document_conflict", current };
        }
    }
}

internal sealed record PersonalDefinitionCommand(
    BrainReceipt Item,
    string Operation,
    DocumentDefinition Definition)
    : ICommand<DocumentDefinition>;

internal sealed class PersonalDefinitionHandler(
    ActivationContext Activation,
    LearningChanges Changes)
    : CommandHandler<PersonalDefinitionCommand, DocumentDefinition>
{
    /// <inheritdoc />
    protected override DocumentDefinition Execute(PersonalDefinitionCommand message)
    {
        BrainReceipt item = message.Item;
        DocumentDefinition definition = message.Definition;
        if (Activation.Queries.Get<
            ActivationQuery,
            (BrainReceipt Item, BrainSettings Settings, bool External)>(
                new ActivationQuery(item.RunId!)).Value.External)
            throw new ApiError(403, "forbidden");
        string digest = Convert.ToHexString(
            SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(definition)));
        if (Changes.ReplayLearning(item.EventId, message.Operation, digest) == null)
            Changes.LearnType(
                item.EventId,
                new(definition.Name, definition.Version, default),
                definition);
        return definition;
    }
}
