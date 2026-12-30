using Orux.Core;
using System.Text.Json.Nodes;
using static Orux.Application.Ledger.ConversationAttention;
using static Orux.Application.Ledger.DiscoveryCycle;
using static Orux.Application.Ledger.ReflectionEvidence;

namespace Orux.Application.Ledger;

internal sealed class DiscoveryEvidence(
    IBrainStore brainData,
    IDiscoveryStore discoveryData,
    IDocumentReader documentData,
    IRelationshipStore relationshipData,
    ILedgerSynchronization synchronization,
    PromiseLedger PromiseLedger,
    Catalog Catalog,
    DocumentLibrary Documents,
    EffortHistory Effort,
    LearningReads learningReads)
{
    internal object DiscoveryView(BrainReceipt item, ReflectionEvidence evidence)
    {
        if (!IsDiscovery(item.EventId))
            throw new ApiError(403, "discovery_required");
        lock (synchronization.Sync)
        {
            var source = discoveryData.DiscoveryViewDiscoveryItems(item.RunId).Select(r => new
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
                related = discoveryData.DiscoveryViewDiscoveryMembers(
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
                    null ? null : documentData.DiscoveryView(source.Run)
                    .Select(r => new { id = r.Id, revision = r.Revision }).ToList(),
                interest = source.Interest == null ? null : JsonNode.Parse(source.Interest),
                review = PromiseLedger.ReviewDetails(source.Reference),
                improvement = source.Reason == "observation"
                    ? ImprovementEvidence(source.Reference) : null,
                finding = source.Reason == "finding"
                    ? FindingCue(item, source.Reference, source.Revision) : null,
                observation = source.Run == null ? null
                    : evidence.RunEvidence(
                        source.Origin,
                        source.Run,
                        Math.Min(4096, EvidenceBudget)),
            };
        }
    }

    private string? ImprovementEvidence(string reference)
    {
        return brainData.ReadImprovementEvidence(reference) is string text
            ? Excerpt(Catalog.Secrets.Redact(text), 512) : null;
    }

    private object DiscoveryProgress(string item) => new
    {
        documents =
            brainData.DiscoveryProgress(item)
                .Select(r => new { id = r.Id, revision = r.Revision }).ToList(),
        relationships = relationshipData.CountItem(item),
        signal = discoveryData.HasItem(item),
        followup = discoveryData.GetIdByParent(item),
    };

    internal object? FindingCue(BrainReceipt item, string id, long revision)
    {
        if (Documents.CurrentDocument(new("local", true), id) != revision)
            return null;
        StoredDocument current = Documents.ReadDocument("local", id);
        if (current.EvidenceEvents == null)
            return null;
        learningReads.RecordLearningReads(item, [current]);
        return new
        {
            id,
            revision,
            excerpt = Excerpt(current.Payload.GetRawText(), 384),
            count = current.EvidenceEvents.Length + (current.References?.Length ?? 0),
            references = current.References?.Select(r => r.Reference).Take(4),
        };
    }

    internal string ValidateInterest(JsonObject request)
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

    // One branch per parent. A tangent cannot restart its own topic or extend its lifetime.
    internal void CheckTangent(string origin, string parent, string text)
    {
        if (discoveryData.HasDuplicateTopic(origin, parent, text))
            throw new ApiError(409, "interest_cycle");
    }

    internal object Assessments(string query) =>
        discoveryData.Assessments(query).Select(r => new
        {
            opportunity = r.Topic,
            motivation = r.Motivation,
            priority = r.Priority ?? "normal",
            origins = r.Origins,
            latestOrigin = r.Origin,
            decision = r.Decision,
            lastEffort = Effort.ExperienceEffort(r.Origin),
        }).ToList();

    // The current event owns admission and spending. Earlier cues supply context only.
    // Never grant access to an older transcript or tool invocation through a cue.
    internal void AttachOpportunities(string id, string run) =>
        discoveryData.AttachOpportunities(id, run);

    private object PriorOpportunities(string id) =>
        discoveryData.PriorOpportunities(id)
            .Select(r => new OpportunityCue(r.Origin, r.Reason, r.Reply, r.Focus))
                .ToList().Select(CueEvidence).ToArray();

    internal object CueEvidence(OpportunityCue cue) => new
    {
        cue.Origin,
        cue.Subject,
        cue.Reason,
        cue.Review,
        effort = Effort.ExperienceEffort(cue.Origin),
    };

    internal object InvestigationCosts() =>
        discoveryData.InvestigationCosts().Select(r => new
        {
            topic = r.Topic,
            tokens = r.Tokens,
            unsettled = r.Unsettled,
            inputTokens = r.InputTokens,
            outputTokens = r.OutputTokens,
        }).ToList();
}
