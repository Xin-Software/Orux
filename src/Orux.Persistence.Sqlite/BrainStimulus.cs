using Orux.Application;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.ConversationAttention;
using static Orux.Persistence.Sqlite.BeliefRevision;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.MemoryRecallIndex;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed class BrainStimulus(
    SqliteWriteContext writer,
    ConversationAttention Attention,
    WorkflowCalls Calls,
    DocumentLibrary Documents,
    MemoryRecallIndex Memory,
    Func<PromiseLedger> getCommitments,
    BeliefRevision Beliefs,
    PersonalLearning Personal)
{
    private PromiseLedger PromiseLedger => getCommitments();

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
                obligation = PromiseLedger.ReviewDetails(next.EventId),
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
            object? other = consult
                == null ? null : writer.Queries.Get<ContextHistoryQuery, HistoryPage>(
                    new ContextHistoryQuery(
                        consult,
                        After: 0,
                        Archive: false,
                        PendingOnly: false,
                        Current: null)).Value;
            string stimulus = Stimulus(
                item,
                retrieve ? null : writer.Queries.Get<AttentionQuery, object?>(
                    new AttentionQuery(item, settings.HistoryLimit)).Value,
                selected,
                other,
                matches.SemanticComplete);
            if (item.RunId != null && !retrieve)
                _ = writer.Commands.Send<RecallStimulusCommand, int>(
            new RecallStimulusCommand(item, retain)).Value;
            Personal.RecordLearningReads(
                item,
                selected.Select(c => c.Content).OfType<StoredDocument>());
            return (Attention.WithDialogue(stimulus, selected, mode == GraphMode.Expand), sources);
        }
    }
}

internal sealed record ActivationViewQuery(BrainReceipt Item)
    : IQuery<string>;

internal sealed class ActivationViewHandler(
    SqliteWriteContext writer,
    BrainStimulus ledger)
    : QueryHandler<ActivationViewQuery, string>
{
    /// <inheritdoc />
    protected override string Execute(ActivationViewQuery message)
    {
        BrainReceipt item = message.Item;
        lock (writer.Sync)
            return ledger.Stimulus(item, null, []);
    }
}

internal sealed record AttendCommand(
    BrainReceipt Item,
    int Limit,
    bool Retain,
    string? ContextId,
    string? Objective)
    : ICommand<object?>;

internal sealed class AttendHandler(
    ConversationAttention Attention,
    SqliteWriteContext writer)
    : CommandHandler<AttendCommand, object?>
{
    /// <inheritdoc />
    protected override object? Execute(AttendCommand message)
    {
        BrainReceipt item = message.Item;
        if (IsOperatorEvent(item.EventId) && !writer.Queries.Get<HasExplicitRouteQuery, bool>(
            new HasExplicitRouteQuery(item.EventId)).Value)
            Attention.PinSelection(
                item,
                message.ContextId ?? throw new ApiError(422, "context_required"),
                message.Objective);
        if (writer.Conversation.FocusPins.UpdateAttend(
                message.Retain ? item.RunId : null,
                item.EventId) == 0)
            throw new ApiError(409, "context_changed");
        if (!message.Retain && IsOperatorEvent(item.EventId))
            writer.Conversation.DialogueExclusions.InsertAttend(item.EventId);
        return writer.Queries.Get<AttentionQuery, object?>(
            new AttentionQuery(item, message.Limit)).Value;
    }
}

internal sealed record IntegrationStimulusQuery(
    BrainReceipt Item,
    int Limit)
    : IQuery<string>;

internal sealed class IntegrationStimulusHandler(
    SqliteWriteContext writer,
    BrainStimulus ledger)
    : QueryHandler<IntegrationStimulusQuery, string>
{
    /// <inheritdoc />
    protected override string Execute(IntegrationStimulusQuery message)
    {
        lock (writer.Sync)
        {
            var history =
                writer.Brain.BrainInbox.IntegrationStimulus(
                    message.Item.ConversationId,
                    message.Limit)
                    .Select(row => new { message = row.Message, reply = row.Reply });
            return ledger.Stimulus(message.Item, RecentTurns(history), []);
        }
    }
}

internal sealed record RecallStimulusCommand(
    BrainReceipt Item,
    bool Retain)
    : ICommand<int>;

internal sealed class RecallStimulusHandler(SqliteWriteContext writer)
    : CommandHandler<RecallStimulusCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(RecallStimulusCommand message)
    {
        return writer.Conversation.FocusPins.UpdateRecallStimulus(
                          message.Retain ? message.Item.RunId : null,
                          message.Item.EventId);
    }
}
