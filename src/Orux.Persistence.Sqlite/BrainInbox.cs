using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private const string InboxColumns =
        $"""
        SELECT event,thread,message,state,run,reply,
            CASE WHEN state='queued' AND operating_held THEN '{HeldReason}' ELSE reason END,
            sources FROM brain_inbox
        """ + " ";

    private static BrainReceipt Receipt(SqliteDataReader row) =>
        new(
            row.GetString(0),
            row.GetString(1),
            row.GetString(2),
            row.GetString(3),
            Text(row, 4),
            Text(row, 5),
            Text(row, 6),
            JsonSerializer.Deserialize<BrainEvidence[]>(row.GetString(7))!
        );

    private static string? EventGrant(string eventId) =>
        eventId.StartsWith('@') && eventId.IndexOf(' ') is > 0 and var end
            ? eventId[1..end] : null;

    internal bool IsOperatorEvent(string eventId) => !eventId.Contains(' ');

    internal BrainReceipt ReceiveBrainMessage(BrainMessage message, string? grant = null)
    {
        Catalog.Secrets.Reject(message.Text);
        return writer.Write(
            () =>
            {
                BrainReceipt? prior = writer.Rows(
                    InboxColumns + "WHERE event=$0",
                    Receipt,
                    message.EventId
                ).SingleOrDefault();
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
                writer.Exec(
                    """
                    INSERT INTO brain_inbox(event,thread,message,remember,created)
                    VALUES($0,$1,$2,$3,$4)
                    """,
                    message.EventId,
                    message.ConversationId,
                    message.Text,
                    message.Remember,
                    Now()
                );
                if (grant == null)
                    PinFocus(message.EventId, message.ConversationId, message.Text);
                writer.AfterCommit(Wake);
                return writer.Rows(
                    InboxColumns + "WHERE event=$0",
                    Receipt,
                    message.EventId
                ).Single();
            }
        );
    }

    private BrainReceipt CheckRetry(BrainMessage message, BrainReceipt prior)
    {
        if (prior.Text != message.Text || prior.ConversationId != message.ConversationId
            || Remember(prior.EventId) != message.Remember)
            throw new ApiError(409, "idempotency_conflict");
        return prior;
    }

    private bool Remember(string id) => Convert.ToBoolean(
        writer.Scalar("SELECT remember FROM brain_inbox WHERE event=$0", id)
    );

    internal BrainReceipt[] BrainHistory(string thread, string? eventId = null)
    {
        lock (writer.Sync)
            return writer.Rows(
                InboxColumns + """
                WHERE thread=$0 AND (($1 IS NULL AND event NOT LIKE ' reconsider %'
                    AND NOT EXISTS(SELECT 1 FROM discovery_items
                        WHERE reason='prediction' AND reference=brain_inbox.event))
                    OR event=$1) ORDER BY seq DESC LIMIT 32
                """,
                Receipt,
                thread,
                eventId
            ).AsEnumerable().Reverse().ToArray();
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

    internal Submission? NextBrainActivation()
    {
        lock (writer.Sync)
        {
            BrainReceipt? pending = writer.Rows(
                InboxColumns + """
                WHERE state='running' OR (state='deferred' AND reason='capacity_changed'
                    AND wake IS NULL AND run IN (SELECT run FROM brain_decisions))
                ORDER BY state DESC,seq LIMIT 1
                """,
                Receipt
            ).SingleOrDefault();
            if (pending != null && !SettleBrain(pending))
                return null;
            if (Config() is not { Enabled: true } config)
                return null;
            WakeDeferred();
            QueueReviews();
            RefreshStimuli(config);
            BrainReceipt? next = writer.Rows(
                InboxColumns + "WHERE event=(" + NextQueuedEvent + ")",
                Receipt
            ).SingleOrDefault();
            if (next == null)
                return null;
            if (EventGrant(next.EventId) == null && (!IsOperatorEvent(next.EventId)
                || writer.Scalar(
                    "SELECT 1 FROM focus_pins WHERE event=$0",
                    next.EventId
                ) == null))
                writer.Write(
                    () =>
                    {
                        PinFocus(next.EventId, next.ConversationId, next.Text);
                        return true;
                    }
                );
            return PrepareActivation(config, next);
        }
    }

    private Submission PrepareActivation(BrainConfig config, BrainReceipt next)
    {
        BrainRevision active = config.Active;
        string? grant = EventGrant(next.EventId);
        if (grant != null)
            CheckBrainGrant(grant, next.ConversationId, config, reserve: false);
        // Existing installations keep their original stimulus until the operator upgrades.
        bool legacy = config.RequiresRecall(active.Version);
        (string stimulus, BrainEvidence[] evidence) = legacy
            ? LegacyStimulus(next, config.Settings, grant)
            : (Stimulus(next, null, []), []);
        JsonElement request = JsonSerializer.SerializeToElement(
            new
            {
                sessionId = active.SessionId,
                workflow = active.Workflow,
                workflowVersion = active.Version,
                idempotencyKey = Guid.NewGuid().ToString("N"),
                input = new { value = stimulus },
            }
        );
        return Submission.Parse(request, null, null, this, "local") with
        {
            GrantId = grant,
            BrainEvent = next.EventId,
            Evidence = evidence,
        };
    }

    private (string, BrainEvidence[]) LegacyStimulus(
        BrainReceipt item,
        BrainSettings settings,
        string? grant
    )
    {
        if (grant != null)
            return (IntegrationStimulus(item, settings.HistoryLimit), []);
        var matches = new DocumentMatches(
            RecallPersonal("local", item.Text, settings.RecallLimit),
            false
        );
        return RecallStimulus(item, item.Text, matches, settings);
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
                if (writer.Scalar(
                    "SELECT json_extract(proposal,'$.prediction') FROM brain_promises WHERE id=$0",
                    ReviewId(item.EventId)
                ) is string)
                    return "prediction";
        }
        return IsOperatorEvent(item.EventId) ? "operator" : "followup";
    }

    internal bool HasObservation(BrainReceipt item)
    {
        lock (writer.Sync)
        {
            string key = ExperimentReference(item) ?? item.EventId;
            return IsReview(key) && writer.Scalar(
                "SELECT observation FROM brain_promises WHERE id=$0",
                ReviewId(key)
            ) is string;
        }
    }

    private object? CurrentWork(BrainReceipt item)
    {
        if (!item.EventId.StartsWith(WorkflowPrefix, StringComparison.Ordinal))
            return null;
        using JsonDocument data = JsonDocument.Parse(item.Text);
        string run = data.RootElement.GetProperty("runId").GetString()!;
        return writer.Rows(
            """
            SELECT state,EXISTS(
                SELECT 1 FROM block_questions WHERE id=$1 AND state='pending'
            ) FROM runs WHERE id=$0 AND owner='local'
            """,
            row => new { runId = run, state = row.GetString(0), pending = row.GetBoolean(1) },
            run,
            data.RootElement.GetProperty("interactionId").GetString()
        ).SingleOrDefault();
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
        string? objective
    ) => writer.Write(
        () =>
        {
            if (IsOperatorEvent(item.EventId) && !HasExplicitRoute(item.EventId))
                PinSelection(
                    item,
                    contextId ?? throw new ApiError(422, "context_required"),
                    objective
                );
            if (writer.Exec(
                "UPDATE focus_pins SET selected_run=$0 WHERE event=$1 AND archived=0",
                retain ? item.RunId : null,
                item.EventId
            ) == 0)
                throw new ApiError(409, "context_changed");
            if (!retain && IsOperatorEvent(item.EventId))
                writer.Exec(
                    "INSERT OR IGNORE INTO dialogue_exclusions VALUES($0)",
                    item.EventId
                );
            return Attention(item, limit);
        }
    );

    private string Stimulus(
        BrainReceipt next,
        object? history,
        Candidate[] selection,
        object? consultation = null,
        bool semanticComplete = false
    )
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
                    JsonSerializerOptions.Web
                ),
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
                    }
                ),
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
                    JsonSerializerOptions.Web
                ),
                memories = evidence.OfType<OperatorMemory>().Select(
                    m => new { source = m.RunId, evidence = m.Text }
                ),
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
                            JsonSerializerOptions.Web
                        ),
                        revision = d.Revision,
                        evidence = d.Payload,
                    }
                ),
                message = next.Text,
            }
        );
    }

    internal (BrainReceipt Item, BrainSettings Settings, bool External) Activation(string run)
    {
        lock (writer.Sync)
        {
            BrainReceipt item = writer.Rows(
                InboxColumns + """
                WHERE run=coalesce((SELECT root FROM invocations WHERE child=$0),$0)
                AND state IN ('running','discovering')
                """,
                Receipt,
                run
            ).SingleOrDefault() ?? throw new ApiError(403, "activation_required");
            return (item, RequireBrain().Settings, EventGrant(item.EventId) != null);
        }
    }

    internal string IntegrationStimulus(BrainReceipt item, int limit)
    {
        lock (writer.Sync)
        {
            var history = writer.ReadRows(
                """
                SELECT message,reply FROM brain_inbox
                WHERE thread=$0 AND state='handled' ORDER BY seq DESC LIMIT $1
                """,
                row => new { message = row.GetString(0), reply = row.GetString(1) },
                item.ConversationId,
                limit
            );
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
        GraphMode mode = GraphMode.Legacy
    )
    {
        lock (writer.Sync)
        {
            if (mode != GraphMode.Legacy)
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
                evidenceOrder
            );
            BrainEvidence[] sources = selected.Select(c => c.Source).ToArray();
            object? other = consult == null ? null : ContextHistory(consult);
            string stimulus = Stimulus(
                item,
                retrieve ? null : Attention(item, settings.HistoryLimit),
                selected,
                other,
                matches.SemanticComplete
            );
            if (item.RunId != null && !retrieve)
                writer.Write(
                    () => writer.Exec(
                        "UPDATE focus_pins SET selected_run=$0 WHERE event=$1",
                        retain ? item.RunId : null,
                        item.EventId
                    )
                );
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
            || writer.Exec(
                """
                UPDATE brain_inbox SET state='running',run=$0,sources=$1,attempts=attempts+1
                WHERE event=$2 AND state='queued'
                """,
                run,
                JsonSerializer.Serialize(input.Evidence),
                input.BrainEvent
            ) != 1)
            throw new ApiError(409, "brain_changed");
        if (input.GrantId is { } grant)
        {
            string thread = (string)writer.Scalar(
                "SELECT thread FROM brain_inbox WHERE event=$0",
                input.BrainEvent
            )!;
            CheckBrainGrant(grant, thread, config, reserve: false);
        }
        if (config.RequiresRecall(config.Active.Version))
            writer.Exec(
                "UPDATE focus_pins SET selected_run=$0 WHERE event=$1",
                run,
                input.BrainEvent
            );
        // Deferral replaces the inbox run. Accepted work retains its original event.
        writer.Exec("INSERT INTO brain_origins VALUES($0,$1)", run, input.BrainEvent);
        if (Limits.Weekly is { Operating: true } && NeedsInference(input.Version, [])
            && !accounting.AdmitOperating(run))
            throw new ApiError(409, "brain_changed");
    }
}
