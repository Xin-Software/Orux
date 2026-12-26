namespace Orux.Application.BrainCommands;

internal sealed record FocusConversationCommand(
    string Thread,
    string Id,
    string Objective)
    : ICommand<object>;

internal sealed class FocusConversationHandler(ConversationTables conversationTables)
    : ICommandHandler<FocusConversationCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(FocusConversationCommand message, CancellationToken cancellation)
    {
        string thread = message.Thread;
        string id = message.Id;
        conversationTables.FocusRoutes.InsertFocusConversation(thread, id, message.Objective);
        return Result<object>.Success(new { conversationId = thread, contextId = id });
    }
}
