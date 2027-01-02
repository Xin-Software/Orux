using System.Text.Json;

namespace Orux.Application.Conversations.Commands;

/// <summary>Records one completed call for later turns.</summary>
public sealed record RecordConversationCallCommand(
    string Run,
    string Visit,
    int Round,
    int Position,
    JsonElement Body) : ICommand<bool>;

internal sealed class RecordConversationCallHandler(
    IConversationStore store,
    Catalog catalog,
    EvidencePolicy policy)
    : ISyncCommandHandler<RecordConversationCallCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(
        RecordConversationCallCommand message,
        CancellationToken cancellation)
    {
        if (!policy.Capture)
            return Result<bool>.Success(false);
        string body = JsonSerializer.Serialize(catalog.Secrets.Redact(message.Body));
        store.RecordCall(message.Run, message.Visit, message.Round, message.Position, body);
        return Result<bool>.Success(true);
    }
}
