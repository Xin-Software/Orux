using static Orux.Application.Conversations.FocusSelection;
using static Orux.Application.Recall.EvidenceSelection;
using System.Text.Json;
using static Orux.Application.Learning.BeliefRevision;
using static Orux.Application.Brain.BrainInbox;
using static Orux.Application.Runs.RunFacts;

namespace Orux.Application.Brain;

internal sealed class BrainStimulusReader(
    IRunMetadataReader metadata,
    IWorkflowStateReader workflowData,
    IPromiseReader promiseData,
    ConversationAttentionReader attentionReader,
    BeliefRevisionReader beliefRevisionReader)
{
    internal CurrentWorkflow? CurrentWork(BrainReceipt item)
    {
        if (!item.EventId.StartsWith(WorkflowPrefix, StringComparison.Ordinal))
            return null;
        using JsonDocument data = JsonDocument.Parse(item.Text);
        string run = data.RootElement.GetProperty("runId").GetString()!;
        return metadata.CurrentWork(
                   run,
                   data.RootElement.GetProperty("interactionId").GetString())
                       .Select(row => new CurrentWorkflow(run, row.State, row.Pending))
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
                    attentionReader.Origin(WorkKey(next.EventId, next.Text), next.ConversationId),
                    JsonSerializerOptions.Web),
                obligation = IsReview(next.EventId)
                    ? new PromisesReader(promiseData)
                        .Read(new(ReviewId(next.EventId), 0, 100)).Single()
                    : null,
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
                experiences = beliefRevisionReader.Experiences(next.EventId),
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
                        links = DiscoveryEvents.Progressive
                            ? (object)JsonSerializer.SerializeToElement(
                                d.Links,
                                JsonSerializerOptions.Web)
                            : d.Links,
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
    internal OutstandingWork OutstandingWork(string thread) => new(
        promiseData.OutstandingObligations(thread, 8),
        workflowData.OutstandingWork(thread)
            .Select(row => new DelegatedWorkflow(row.Id, row.State)).ToList());
}
