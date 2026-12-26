using static Orux.Persistence.Sqlite.DiscoveryCycle;
using Orux.Application;
using System.Text.Json.Nodes;
using Orux.Core;
using static Orux.Persistence.Sqlite.ConversationAttention;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.ReflectionEvidence;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DiscoveryCycle
{
    internal object DiscoveryView(BrainReceipt item)
    {
        if (!IsDiscovery(item.EventId))
            throw new ApiError(403, "discovery_required");
        lock (writer.Sync)
        {
            var source = writer.Discovery.DiscoveryItems.DiscoveryView(item.RunId).Select(r => new
            {
                Id = r.Id,
                Origin = r.Origin,
                Reason = r.Reason,
                Subject = r.Subject,
                Reference = r.Reference,
                Revision = r.Revision,
                Parent = r.Parent,
                Interest = r.Interest,
                Message = r.Message,
                Reply = r.Reply,
                Run = r.Run,
                Previous = r.Previous,
            }).SingleOrDefault() ?? throw new ApiError(409, "discovery_inactive");
            return new
            {
                stage = "discovery",
                itemId = source.Id,
                activation = item.EventId,
                progress = DiscoveryProgress(source.Id),
                assessments = Assessments(""),
                source.Origin,
                originEffort = Effort.ExperienceEffort(source.Origin),
                priorOpportunities = PriorOpportunities(source.Id),
                source.Subject,
                related = writer.Discovery.DiscoveryMembers.DiscoveryView(
                              source.Id,
                              source.Origin).Select(r => new
                              {
                                  eventId = r.Event,
                                  runId = r.Run,
                                  message = r.Message,
                                  reply = r.Reply,
                              }).ToList(),
                source.Reason,
                source.Parent,
                source.Previous,
                source.Message,
                source.Reply,
                selectedReminders = source.Run ==
                    null ? null : writer.Document.MemoryPresentations.DiscoveryView(source.Run)
                    .Select(r => new { id = r.Id, revision = r.Revision }).ToList(),
                interest = source.Interest == null ? null : JsonNode.Parse(source.Interest),
                review = PromiseLedger.ReviewDetails(source.Reference),
                improvement = source.Reason == "observation"
                    ? ImprovementEvidence(source.Reference) : null,
                finding = source.Reason == "finding"
                    ? FindingCue(item, source.Reference, source.Revision) : null,
                observation = source.Run == null ? null
                    : ReflectionEvidence.RunEvidence(
                        source.Origin,
                        source.Run,
                        Math.Min(4096, EvidenceBudget)),
            };
        }
    }

    private string? ImprovementEvidence(string reference)
    {
        return writer.Brain.BrainInbox.ReadImprovementEvidence(reference) is string text
            ? Excerpt(Catalog.Secrets.Redact(text), 512) : null;
    }

    private object DiscoveryProgress(string item) => new
    {
        documents =
            writer.Brain.BrainInbox.DiscoveryProgress(item)
                .Select(r => new { id = r.Id, revision = r.Revision }).ToList(),
        relationships = writer.Relationship.RelationshipChanges.CountItem(item),
        signal = writer.Discovery.DiscoverySignals.HasItem(item) != null,
        followup = writer.Discovery.DiscoveryItems.GetIdByParent(item),
    };

    internal object? FindingCue(BrainReceipt item, string id, long revision)
    {
        if (Documents.CurrentDocument(new("local", true), id) != revision)
            return null;
        StoredDocument current = Documents.ReadDocument("local", id);
        if (current.EvidenceEvents == null)
            return null;
        Personal.RecordLearningReads(item, [current]);
        return new
        {
            id,
            revision,
            excerpt = Excerpt(current.Payload.GetRawText(), 384),
            count = current.EvidenceEvents.Length + (current.References?.Length ?? 0),
            references = current.References?.Select(r => r.Reference).Take(4),
        };
    }

    private string ValidateInterest(JsonObject request)
    {
        string priority = (string?)request["priority"] ?? "normal";
        if (priority is not ("high" or "normal" or "low" or "dormant"))
            throw new ApiError(422, "invalid_priority");
        if ((string?)request["opportunity"] is { } key
            && (string.IsNullOrWhiteSpace(key) || key.Length > 96))
            throw new ApiError(422, "invalid_assessment");
        string text = request.ToJsonString();
        Catalog.Secrets.Reject(text);
        if (text.Length > 1536 || string.IsNullOrWhiteSpace((string?)request["topic"])
            || string.IsNullOrWhiteSpace((string?)request["motivation"]))
            throw new ApiError(422, "invalid_interest");
        return text;
    }

    internal object RequestInterest(BrainReceipt item, JsonObject request)
    {
        if (!IsOperatorEvent(item.EventId) && !IsDiscovery(item.EventId))
            throw new ApiError(403, "forbidden");
        AssessInterest(request);
        string text = ValidateInterest(request);
        return writer.Commands.Send<RequestInterestCommand, object>(
            new RequestInterestCommand(item, text)).Value;
    }

    // One branch per parent. A tangent cannot restart its own topic or extend its lifetime.
    internal void CheckTangent(string origin, string parent, string text)
    {
        if (writer.Discovery.DiscoveryItems.ReadCheckTangent(origin, parent, text) != null)
            throw new ApiError(409, "interest_cycle");
    }

    internal object Assessments(string query) =>
        writer.Discovery.DiscoveryItems.Assessments(query).Select(r => new
        {
            opportunity = r.Topic,
            motivation = r.Motivation,
            priority = r.Priority ?? "normal",
            origins = r.Origins,
            latestOrigin = r.Origin,
            decision = r.Decision,
            lastEffort = Effort.ExperienceEffort(r.Origin),
        }).ToList();

    internal static bool HasSupport(StoredDocument doc) =>
        doc.EvidenceEvents is { Length: > 0 } || doc.References is { Length: > 0 };

    internal object Signal(BrainReceipt item, JsonObject request)
    {
        if (!IsDiscovery(item.EventId))
            throw new ApiError(403, "discovery_required");
        string id = Fields.Key((string?)request["id"]);
        string relevance = (string?)request["relevance"] ?? "";
        if (string.IsNullOrWhiteSpace(relevance) || relevance.Length > 256)
            throw new ApiError(422, "invalid_signal");
        Catalog.Secrets.Reject(relevance);
        return writer.Commands.Send<SignalCommand, object>(
            new SignalCommand(item, request, id, relevance)).Value;
    }
}

internal sealed record RequestInterestCommand(
    BrainReceipt Item,
    string Text)
    : ICommand<object>;

internal sealed class RequestInterestHandler(
    SqliteWriteContext writer,
    DiscoveryCycle ledger)
    : CommandHandler<RequestInterestCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(RequestInterestCommand message)
    {
        BrainReceipt item = message.Item;
        string text = message.Text;
        string origin = item.EventId;
        string? parent = null;
        if (IsDiscovery(origin))
        {
            parent = item.Text;
            origin = writer.Discovery.DiscoveryItems.ReadRequestInterest(
                        parent,
                        item.RunId) as string
                            ?? throw new ApiError(409, "discovery_inactive");
            ledger.CheckTangent(origin, parent, text);
        }
        else if (writer.Brain.BrainInbox.ReadRequestInterest(origin, item.RunId) == null)
            throw new ApiError(409, "brain_changed");
        string id = ledger.OfferDiscovery(
            new(origin, "interest", parent ?? "", Parent: parent, Interest: text))
                ?? throw new ApiError(409, "discovery_unavailable");
        if ((string?)writer.Discovery.DiscoveryItems.GetInterestById(id) != text)
            throw new ApiError(409, "interest_conflict");
        if (parent != null)
            writer.Discovery.DiscoveryItems.UpdateRequestInterest(id, parent);
        else if (ledger.AgentIntake())
            ledger.AttachOpportunities(id, item.RunId!);
        return new { itemId = id };
    }
}

internal sealed record FindAssessmentsQuery(string Query)
    : IQuery<object>;

internal sealed class FindAssessmentsHandler(
    SqliteWriteContext writer,
    DiscoveryCycle ledger)
    : QueryHandler<FindAssessmentsQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(FindAssessmentsQuery message)
    {
        string query = message.Query;
        lock (writer.Sync)
            return ledger.Assessments(query);
    }
}

internal sealed record SignalCommand(
    BrainReceipt Item,
    JsonObject Request,
    string Id,
    string Relevance)
    : ICommand<object>;

internal sealed class SignalHandler(
    DocumentLibrary Documents,
    SqliteWriteContext writer,
    DiscoveryCycle ledger)
    : CommandHandler<SignalCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(SignalCommand message)
    {
        StoredDocument doc = Documents.ReadDocument("local", message.Id);
        if (!HasSupport(doc) || !ledger.Personal.ReadRevision(message.Item, doc)
            || doc.Revision != (long?)message.Request["revision"])
            throw new ApiError(409, "evidence_conflict");
        int added = writer.Discovery.DiscoverySignals.InsertSignal(
                        message.Item.Text,
                        message.Id,
                        doc.Revision,
                        message.Relevance);
        return new { added };
    }
}

internal sealed record DiscoverySignalsCommand(BrainReceipt Item)
    : ICommand<object>;

internal sealed class DiscoverySignalsHandler(
    SqliteWriteContext writer,
    DiscoveryCycle ledger)
    : CommandHandler<DiscoverySignalsCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(DiscoverySignalsCommand message)
    {
        BrainReceipt item = message.Item;
        var signals = writer.Discovery.DiscoverySignals.DiscoverySignals().Select(r => new
        {
            Item = r.Item,
            Id = r.Document,
            Revision = r.Revision,
            Relevance = r.Relevance,
        }).ToList();
        foreach (var s in signals)
            writer.Discovery.DiscoveryPresented.InsertDiscoverySignals(item.RunId, s.Item);
        return signals.Select(
            s => new
            {
                s.Relevance,
                evidence = ledger.FindingCue(
                item,
                s.Id,
                s.Revision)
            }).ToArray();
    }
}

internal sealed record DiscoveryViewQuery(BrainReceipt Item) : IQuery<object>;

internal sealed class DiscoveryViewHandler(
    DiscoveryCycle ledger) : QueryHandler<DiscoveryViewQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(DiscoveryViewQuery request) =>
        ledger.DiscoveryView(request.Item);
}
