namespace Orux.Application.BrainCommands;

internal sealed record RecallStimulusCommand(
    BrainReceipt Item,
    bool Retain)
    : ICommand<int>;

internal sealed class RecallStimulusHandler(IConversationStore conversationStore)
    : ICommandHandler<RecallStimulusCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RecallStimulusCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(conversationStore.UpdateRecallStimulus(
                          message.Retain ? message.Item.RunId : null,
                          message.Item.EventId));
    }
}
