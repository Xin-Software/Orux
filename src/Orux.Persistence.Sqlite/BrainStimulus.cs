using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.AttentionCommands;
using static Orux.Persistence.Sqlite.BeliefCommands;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.DiscoveryCommands;
using static Orux.Persistence.Sqlite.MemoryQueries;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed class BrainStimulus(
    SqliteWriteContext writer,
    AttentionCommands Attention,
    WorkflowCalls Calls,
    DocumentQueries Documents,
    MemoryQueries Memory,
    Func<Commitments> getCommitments,
    BeliefCommands Beliefs,
    PersonalLearning Personal)
{
    private Commitments Commitments => getCommitments();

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
            if (IsOperatorEvent(item.EventId) && !Attention.HasExplicitRoute(item.EventId))
                Attention.PinSelection(
                    item,
                    contextId ?? throw new ApiError(422, "context_required"),
                    objective);
            if (writer.Conversation.FocusPins.UpdateAttend(
                    retain ? item.RunId : null,
                    item.EventId) == 0)
                throw new ApiError(409, "context_changed");
            if (!retain && IsOperatorEvent(item.EventId))
                writer.Conversation.DialogueExclusions.InsertAttend(item.EventId);
            return Attention.Attention(item, limit);
        });

    internal string Stimulus(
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
                    Attention.Origin(WorkKey(next.EventId, next.Text), next.ConversationId),
                    JsonSerializerOptions.Web),
                obligation = Commitments.ReviewDetails(next.EventId),
                currentWork = CurrentWork(next),
                outstanding = IsOperatorEvent(next.EventId)
                    ? Calls.OutstandingWork(next.ConversationId) : null,
                beliefs = evidence.OfType<Belief>().Select(
                    b => new
                    {
                        topic = b.Topic,
                        run = b.Run,
                        belief = b.Text,
                        id = b.Id,
                    }),
                experiences = Beliefs.Experiences(next.EventId),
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
                matches = Documents.GraphDocuments(matches, settings.RecallLimit, mode);
            Candidate[] candidates = Memory.RankedEvidence(query, matches, settings.RecallLimit);
            if (dialogue && settings.HistoryLimit > 0)
                candidates =
                [
                    .. candidates,
                    .. Attention.DialogueMatches(item, query, settings.RecallLimit, mode),
                ];
            Candidate[] selected = SelectEvidence(
                candidates,
                settings.RecallLimit,
                evidenceOrder);
            BrainEvidence[] sources = selected.Select(c => c.Source).ToArray();
            object? other = consult == null ? null : Attention.ContextHistory(consult);
            string stimulus = Stimulus(
                item,
                retrieve ? null : Attention.Attention(item, settings.HistoryLimit),
                selected,
                other,
                matches.SemanticComplete);
            if (item.RunId != null && !retrieve)
                writer.Write(
                    () => writer.Conversation.FocusPins.UpdateRecallStimulus(
                              retain ? item.RunId : null,
                              item.EventId));
            Personal.RecordLearningReads(
                item,
                selected.Select(c => c.Content).OfType<StoredDocument>());
            return (Attention.WithDialogue(stimulus, selected, mode == GraphMode.Expand), sources);
        }
    }
}
