using static Orux.Application.Learning.BeliefRevision;
using Orux.Core;
using static Orux.Application.RunManagement.RunDispatch;

namespace Orux.Application.LearningCommands;

internal sealed record ConsolidateCommand(
    string Topic,
    string Events,
    string[] Ids)
    : ICommand<object>;

internal sealed class ConsolidateHandler(
    BeliefsReader beliefsReader,
    IBrainStore brainStore,
    IConversationStore conversationStore,
    ICommitActions commit,
    RunSignals runSignals,
    BeliefRevision ledger)
    : ISyncCommandHandler<ConsolidateCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ConsolidateCommand message, CancellationToken cancellation)
    {
        string topic = message.Topic;
        string events = message.Events;
        if (!brainStore.RequireBrain().Enabled)
            throw new ApiError(409, "brain_disabled");
        if (conversationStore.ReadConsolidate(events)
            is not long count || count != message.Ids.Length)
            throw new ApiError(422, "invalid_evidence");
        ledger.RequireNewEvidence(topic, events);
        string id = LearningPrefix + Guid.NewGuid().ToString("N");
        brainStore.QueueConsolidation(id, topic, Now());
        conversationStore.RecordBelief(id, topic, events);
        commit.AfterCommit(runSignals.Wake);
        return Result<object>.Success(beliefsReader.Read(new BeliefsQuery(topic, 0))[0]);
    }
}
