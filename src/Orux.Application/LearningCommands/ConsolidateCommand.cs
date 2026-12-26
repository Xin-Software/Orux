using static Orux.Application.Ledger.BeliefRevision;
using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.LearningCommands;

internal sealed record ConsolidateCommand(
    string Topic,
    string Events,
    string[] Ids)
    : ICommand<object>;

internal sealed class ConsolidateHandler(
    BeliefsReader beliefsReader,
    BrainStore brainStore,
    ConversationTables conversationTables,
    LedgerStorage writer,
    LedgerRunLifecycle Runs,
    BeliefRevision ledger)
    : ICommandHandler<ConsolidateCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ConsolidateCommand message, CancellationToken cancellation)
    {
        string topic = message.Topic;
        string events = message.Events;
        if (!brainStore.RequireBrain().Enabled)
            throw new ApiError(409, "brain_disabled");
        if (conversationTables.FocusEpisodes.ReadConsolidate(events)
            is not long count || count != message.Ids.Length)
            throw new ApiError(422, "invalid_evidence");
        ledger.RequireNewEvidence(topic, events);
        string id = LearningPrefix + Guid.NewGuid().ToString("N");
        brainStore.BrainInbox.InsertConsolidate(id, topic, Now());
        conversationTables.BrainBeliefs.InsertConsolidate(id, topic, events);
        writer.AfterCommit(Runs.Wake);
        return Result<object>.Success(beliefsReader.Read(new BeliefsQuery(topic, 0))[0]);
    }
}
