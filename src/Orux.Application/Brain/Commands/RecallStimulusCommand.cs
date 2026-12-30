namespace Orux.Application.Brain.Commands;

internal sealed record RecallStimulusCommand(
    BrainReceipt Item,
    bool Retain)
    : ICommand<int>;

internal sealed class RecallStimulusHandler(IConversationStore conversationStore)
    : ISyncCommandHandler<RecallStimulusCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RecallStimulusCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(conversationStore.RecallStimulus(
                          message.Retain ? message.Item.RunId : null,
                          message.Item.EventId));
    }
}
