using System.Text.Json.Nodes;
using Orux.Core;
using static Orux.Application.Ledger.ConversationAttention;
using static Orux.Application.Ledger.BrainInbox;
using static Orux.Application.Ledger.ReflectionEvidence;

namespace Orux.Application.Ledger;

public sealed partial class DiscoveryCycle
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

    /// <summary>Records a request for attention.</summary>
    public object RequestInterest(BrainReceipt item, JsonObject request)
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

    /// <summary>Records a signal.</summary>
    public object Signal(BrainReceipt item, JsonObject request)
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
