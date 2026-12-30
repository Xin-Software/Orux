using Orux.Core;

namespace Orux.Application.BrainCommands;

/// <summary>Selects the objective for a conversation.</summary>
public sealed record FocusConversationCommand(
    string Thread,
    string Id,
    string Objective)
    : ICommand<object>;

internal sealed class FocusConversationHandler(
    Catalog catalog,
    IConversationStore conversationStore)
    : ISyncCommandHandler<FocusConversationCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(FocusConversationCommand message, CancellationToken cancellation)
    {
        catalog.Secrets.Reject(message.Objective);
        string thread = message.Thread;
        string id = message.Id;
        conversationStore.FocusConversation(thread, id, message.Objective);
        return Result<object>.Success(new { conversationId = thread, contextId = id });
    }
}
