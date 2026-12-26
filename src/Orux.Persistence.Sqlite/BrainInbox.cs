using System.Text.Json;
using System.Text.RegularExpressions;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    internal static BrainReceipt Receipt(BrainInboxMap.ReceiptRow row) =>
        new(
            row.Event,
            row.Thread,
            row.Message,
            row.State,
            row.Run,
            row.Reply,
            row.Reason,
            JsonSerializer.Deserialize<BrainEvidence[]>(row.Sources)!);

    private static string? EventGrant(string eventId) =>
        eventId.StartsWith('@') && eventId.IndexOf(' ') is > 0 and var end
            ? eventId[1..end] : null;

    internal static bool IsOperatorEvent(string eventId) => !eventId.Contains(' ');

    internal BrainReceipt ReceiveBrainMessage(BrainMessage message, string? grant = null)
    {
        Catalog.Secrets.Reject(message.Text);
        return writer.Write(
            () =>
            {
                BrainReceipt? prior =
                    writer.Brain.BrainInbox.ReceiveBrainMessage(message.EventId)
                        .Select(Receipt).SingleOrDefault();
                if (prior != null)
                    return CheckRetry(message, prior);
                BrainConfig config = RequireBrain();
                if (!config.Enabled)
                    throw new ApiError(409, "brain_disabled");
                if (grant != null)
                {
                    if (message.Remember)
                        throw new ApiError(403, "forbidden");
                    CheckBrainGrant(grant, message.ConversationId, config, reserve: false);
                    CheckSource(message, grant);
                    CheckBrainGrant(grant, message.ConversationId, config, reserve: true);
                }
                writer.Brain.BrainInbox.InsertReceiveBrainMessage(
                    message.EventId,
                    message.ConversationId,
                    message.Text,
                    message.Remember,
                    Now());
                if (grant == null)
                    PinFocus(message.EventId, message.ConversationId, message.Text);
                writer.AfterCommit(Wake);
                return writer.Brain.BrainInbox.ReceiveBrainMessage(message.EventId)
                    .Select(Receipt).Single();
            });
    }

    private BrainReceipt CheckRetry(BrainMessage message, BrainReceipt prior)
    {
        if (prior.Text != message.Text || prior.ConversationId != message.ConversationId
            || Remember(prior.EventId) != message.Remember)
            throw new ApiError(409, "idempotency_conflict");
        return prior;
    }

    private bool Remember(string id) => Convert.ToBoolean(
        writer.Brain.BrainInbox.GetRememberByEvent(id));

    internal BrainReceipt[] BrainHistory(string thread, string? eventId = null)
    {
        lock (writer.Sync)
            return writer.Brain.BrainInbox.BrainHistory(thread, eventId)
                .Select(Receipt).ToList().AsEnumerable().Reverse().ToArray();
    }

    // Reviews can pass at most three direct requests in the same arrival group.
    internal const string NextQueuedEvent = """
        SELECT event FROM (
            SELECT seq,event,unixepoch(created)<=unixepoch()-300 AS aged,
                CASE WHEN event LIKE ' review %' OR event LIKE ' reconsider %' THEN 0
                    WHEN instr(event,' ')=0 THEN 1
                    WHEN event LIKE '@%' THEN 3 ELSE 2 END AS priority
            FROM brain_inbox WHERE state='queued' AND operating_held=0
        )
        ORDER BY aged DESC,CASE WHEN aged THEN seq END,
            max(priority,1),(seq-1)/4,priority,seq LIMIT 1
        """;

    internal void AdvanceBrain(Action<Submission> admit)
    {
        Submission? input = null;
        try
        {
            if (Catalog.Activities.ContainsKey("Managed Agent"))
                input = NextBrainActivation() ?? NextDiscovery();
            if (input != null)
                admit(input);
        }
        catch (ApiError error) when (error.Message is "brain_changed" or "capacity")
        {
            // The next poll rechecks the current configuration and available capacity.
        }
        catch (ApiError error)
        {
            if (input?.BrainEvent is string id && IsDiscovery(id))
                FailDiscovery(id, error.Message);
            else
                RejectBrainEvent(input?.BrainEvent, error.Message);
        }
    }

    private Submission? NextBrainActivation()
    {
        lock (writer.Sync)
        {
            BrainReceipt? pending =
                writer.Brain.BrainInbox.NextBrainActivationEvent()
                    .Select(Receipt).SingleOrDefault();
            if (pending != null && !SettleBrain(pending))
                return null;
            if (Config() is not { Enabled: true } config)
                return null;
            WakeDeferred();
            QueueReviews();
            RefreshStimuli(config);
            BrainReceipt? next =
                writer.Brain.BrainInbox.NextBrainActivation().Select(Receipt).SingleOrDefault();
            if (next == null)
                return null;
            if (EventGrant(next.EventId) == null && (!IsOperatorEvent(next.EventId)
                || writer.Conversation.FocusPins.HasEvent(next.EventId) == null))
                writer.Write(
                    () =>
                    {
                        PinFocus(next.EventId, next.ConversationId, next.Text);
                        return true;
                    });
            return PrepareActivation(config, next);
        }
    }

    private Submission PrepareActivation(BrainConfig config, BrainReceipt next)
    {
        BrainRevision active = config.Active;
        string? grant = EventGrant(next.EventId);
        if (grant != null)
            CheckBrainGrant(grant, next.ConversationId, config, reserve: false);
        JsonElement request = JsonSerializer.SerializeToElement(
            new
            {
                sessionId = active.SessionId,
                workflow = active.Workflow,
                workflowVersion = active.Version,
                idempotencyKey = Guid.NewGuid().ToString("N"),
                input = new { value = Stimulus(next, null, []) },
            });
        return Submission.Parse(request, null, null, this, "local") with
        {
            GrantId = grant,
            BrainEvent = next.EventId,
        };
    }

    internal string StimulusKind(BrainReceipt item)
    {
        if (ExperimentReference(item) != null)
            return "prediction";
        if (IsLearning(item.EventId))
            return "consolidation";
        if (IsReview(item.EventId))
        {
            lock (writer.Sync)
                if (writer.Promise.BrainPromises.ReadStimulusKind(ReviewId(item.EventId)) is string)
                    return "prediction";
        }
        return IsOperatorEvent(item.EventId) ? "operator" : "followup";
    }

    internal bool HasObservation(BrainReceipt item)
    {
        lock (writer.Sync)
        {
            string key = ExperimentReference(item) ?? item.EventId;
            return IsReview(key)
                && writer.Promise.BrainPromises.GetObservationById(ReviewId(key)) is string;
        }
    }

    private object? CurrentWork(BrainReceipt item)
    {
        if (!item.EventId.StartsWith(WorkflowPrefix, StringComparison.Ordinal))
            return null;
        using JsonDocument data = JsonDocument.Parse(item.Text);
        string run = data.RootElement.GetProperty("runId").GetString()!;
        return writer.Execution.Runs.CurrentWork(
                   run,
                   data.RootElement.GetProperty("interactionId").GetString())
                       .Select(row => new { runId = run, state = row.State, pending = row.Pending })
                           .SingleOrDefault();
    }

    internal string ActivationView(BrainReceipt item)
    {
        lock (writer.Sync)
            return Stimulus(item, null, []);
    }

    internal object? Attend(
        BrainReceipt item,
        int limit,
        bool retain,
        string? contextId,
        string? objective) => writer.Write(
            () =>
        {
            if (IsOperatorEvent(item.EventId) && !HasExplicitRoute(item.EventId))
                PinSelection(
                    item,
                    contextId ?? throw new ApiError(422, "context_required"),
                    objective);
            if (writer.Conversation.FocusPins.UpdateAttend(
                    retain ? item.RunId : null,
                    item.EventId) == 0)
                throw new ApiError(409, "context_changed");
            if (!retain && IsOperatorEvent(item.EventId))
                writer.Conversation.DialogueExclusions.InsertAttend(item.EventId);
            return Attention(item, limit);
        });

    private string Stimulus(
        BrainReceipt next,
        object? history,
        Candidate[] selection,
        object? consultation = null,
        bool semanticComplete = false)
    {
        string? grant = EventGrant(next.EventId);
        IEnumerable<object> evidence = selection.Select(c => c.Content);
        return JsonSerializer.Serialize(
            new
            {
                version = 1,
                source = grant switch
                {
                    null when IsLearning(next.EventId) => "consolidation",
                    null when IsReview(next.EventId) => "review",
                    null when IsOperatorEvent(next.EventId) => "operator",
                    null => "internal",
                    _ => "integration",
                },
                origin = JsonSerializer.SerializeToElement(
                    Origin(WorkKey(next.EventId, next.Text), next.ConversationId),
                    JsonSerializerOptions.Web),
                obligation = ReviewDetails(next.EventId),
                currentWork = CurrentWork(next),
                outstanding = IsOperatorEvent(next.EventId)
                    ? OutstandingWork(next.ConversationId) : null,
                beliefs = evidence.OfType<Belief>().Select(
                    b => new
                    {
                        topic = b.Topic,
                        run = b.Run,
                        belief = b.Text,
                        id = b.Id,
                    }),
                experiences = Experiences(next.EventId),
                principal = grant ?? "local",
                eventId = next.EventId,
                conversationId = next.ConversationId,
                replyTo = next.ConversationId,
                time = Now(),
                history,
                consultation,
                semanticComplete,
                ranking = JsonSerializer.SerializeToElement(
                    selection.Select(c => new { c.Category, c.Rank, c.Source }),
                    JsonSerializerOptions.Web),
                memories = evidence.OfType<OperatorMemory>().Select(
                    m => new { source = m.RunId, evidence = m.Text }),
                documents = evidence.OfType<StoredDocument>().Select(
                    d => new
                    {
                        source = d.RunId,
                        id = d.Id,
                        name = d.Name,
                        version = d.Version,
                        links = d.Links,
                        evidenceEvents = d.EvidenceEvents,
                        references = JsonSerializer.SerializeToElement(
                            d.References,
                            JsonSerializerOptions.Web),
                        revision = d.Revision,
                        evidence = d.Payload,
                    }),
                message = next.Text,
            });
    }

    internal (BrainReceipt Item, BrainSettings Settings, bool External) Activation(string run)
    {
        lock (writer.Sync)
        {
            BrainReceipt item =
                writer.Brain.BrainInbox.Activation(run)
                    .Select(Receipt).SingleOrDefault()
                        ?? throw new ApiError(403, "activation_required");
            return (item, RequireBrain().Settings, EventGrant(item.EventId) != null);
        }
    }

    internal string IntegrationStimulus(BrainReceipt item, int limit)
    {
        lock (writer.Sync)
        {
            var history =
                writer.Brain.BrainInbox.IntegrationStimulus(item.ConversationId, limit)
                    .Select(row => new { message = row.Message, reply = row.Reply });
            return Stimulus(item, RecentTurns(history), []);
        }
    }

    internal (string, BrainEvidence[]) RecallStimulus(
        BrainReceipt item,
        string query,
        DocumentMatches matches,
        BrainSettings settings,
        string? consult = null,
        bool retain = true,
        string evidenceOrder = "",
        bool retrieve = false,
        bool dialogue = false,
        GraphMode mode = GraphMode.Direct)
    {
        lock (writer.Sync)
        {
            if (retrieve)
                matches = GraphDocuments(matches, settings.RecallLimit, mode);
            Candidate[] candidates = RankedEvidence(query, matches, settings.RecallLimit);
            if (dialogue && settings.HistoryLimit > 0)
                candidates =
                [
                    .. candidates,
                    .. DialogueMatches(item, query, settings.RecallLimit, mode),
                ];
            Candidate[] selected = SelectEvidence(
                candidates,
                settings.RecallLimit,
                evidenceOrder);
            BrainEvidence[] sources = selected.Select(c => c.Source).ToArray();
            object? other = consult == null ? null : ContextHistory(consult);
            string stimulus = Stimulus(
                item,
                retrieve ? null : Attention(item, settings.HistoryLimit),
                selected,
                other,
                matches.SemanticComplete);
            if (item.RunId != null && !retrieve)
                writer.Write(
                    () => writer.Conversation.FocusPins.UpdateRecallStimulus(
                              retain ? item.RunId : null,
                              item.EventId));
            RecordLearningReads(item, selected.Select(c => c.Content).OfType<StoredDocument>());
            return (WithDialogue(stimulus, selected, mode == GraphMode.Expand), sources);
        }
    }

    private OperatorMemory[] Recall(string text, int limit)
    {
        if (limit == 0)
            return [];
        string[] terms = Regex.Matches(text, @"[\p{L}\p{N}]+")
            .Select(match => match.Value.ToLowerInvariant())
            .Where(term => term.Length is >= 3 and <= 64)
            .Distinct().Take(12).ToArray();
        IEnumerable<OperatorMemory> exact = terms.Where(term => term.Length == 32)
            .SelectMany(term => SearchMemories("local", "", term, 0).Items);
        IEnumerable<OperatorMemory> matches = terms
            .SelectMany(term => SearchMemories("local", term, null, 0).Items)
            .GroupBy(item => item.RunId)
            .OrderByDescending(group => group.Count())
            .Select(group => group.First());
        return exact.Concat(matches).DistinctBy(item => item.RunId).Take(limit).ToArray();
    }

    private void AttachActivation(Submission input, string run)
    {
        if (input.BrainEvent is string id && IsDiscovery(id))
        {
            ClaimDiscovery(input, run);
            if (!accounting.AdmitOperating(run))
                throw new ApiError(409, "brain_changed");
            return;
        }
        BrainConfig config = RequireBrain();
        if (!config.Enabled || config.Active.SessionId != input.SessionId
            || writer.Brain.BrainInbox.UpdateAttachActivation(run, input.BrainEvent) != 1)
            throw new ApiError(409, "brain_changed");
        if (input.GrantId is { } grant)
        {
            string thread = (string)writer.Brain.BrainInbox.GetThreadByEvent(input.BrainEvent)!;
            CheckBrainGrant(grant, thread, config, reserve: false);
        }
        // Deferral replaces the inbox run. Accepted work retains its original event.
        writer.Brain.BrainOrigins.InsertAttachActivation(run, input.BrainEvent);
        if (Limits.Weekly is { Operating: true } && NeedsInference(input.Version, [])
            && !accounting.AdmitOperating(run))
            throw new ApiError(409, "brain_changed");
    }
}
