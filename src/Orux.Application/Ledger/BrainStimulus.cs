using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.ConversationAttention;
using static Orux.Application.Ledger.BeliefRevision;
using static Orux.Application.Ledger.BrainInbox;
using static Orux.Application.Ledger.MemoryRecallIndex;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.Ledger;

/// <summary>Provides brain stimulus operations.</summary>
public sealed class BrainStimulus : IBrainStimulusProjection
{
    private readonly LedgerSession writer;
    private readonly ConversationAttention Attention;
    private readonly WorkflowCalls Calls;
    private readonly DocumentLibrary Documents;
    private readonly MemoryRecallIndex Memory;
    private readonly BeliefRevision Beliefs;
    private readonly PersonalLearning Personal;

    internal BrainStimulus(
        LedgerSession writer,
        ConversationAttention Attention,
        WorkflowCalls Calls,
        DocumentLibrary Documents,
        MemoryRecallIndex Memory,
        BeliefRevision Beliefs,
        PersonalLearning Personal)
    {
        this.writer = writer;
        this.Attention = Attention;
        this.Calls = Calls;
        this.Documents = Documents;
        this.Memory = Memory;
        this.Beliefs = Beliefs;
        this.Personal = Personal;
    }


    private object? CurrentWork(BrainReceipt item)
    {
        if (!item.EventId.StartsWith(WorkflowPrefix, StringComparison.Ordinal))
            return null;
        using JsonDocument data = JsonDocument.Parse(item.Text);
        string run = data.RootElement.GetProperty("runId").GetString()!;
        return writer.Execution.CurrentWork(
                   run,
                   data.RootElement.GetProperty("interactionId").GetString())
                       .Select(row => new { runId = run, state = row.State, pending = row.Pending })
                           .SingleOrDefault();
    }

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
                obligation = IsReview(next.EventId)
                    ? new PromisesReader(writer.Promise)
                        .Read(new(ReviewId(next.EventId), 0, 100)).Single()
                    : null,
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

    /// <summary>Retrieves the stimulus.</summary>
    public (string, BrainEvidence[]) RecallStimulus(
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
            object? other = consult
                == null ? null : writer.Queries.Get<ContextHistoryQuery, HistoryPage>(
                    new ContextHistoryQuery(
                        consult,
                        After: 0,
                        Archive: false,
                        PendingOnly: false,
                        Current: null)).Require();
            string stimulus = Stimulus(
                item,
                retrieve ? null : writer.Queries.Get<AttentionQuery, object?>(
                    new AttentionQuery(item, settings.HistoryLimit)).Require(),
                selected,
                other,
                matches.SemanticComplete);
            if (item.RunId != null && !retrieve)
                _ = writer.Commands.Send<RecallStimulusCommand, int>(
            new RecallStimulusCommand(item, retain)).Require();
            Personal.RecordLearningReads(
                item,
                selected.Select(c => c.Content).OfType<StoredDocument>());
            return (Attention.WithDialogue(stimulus, selected, mode == GraphMode.Expand), sources);
        }
    }

    string IBrainStimulusProjection.Stimulus(
        BrainReceipt next,
        object? history,
        Candidate[] selection,
        object? consultation,
        bool semanticComplete) =>
        Stimulus(next, history, selection, consultation, semanticComplete);
}
