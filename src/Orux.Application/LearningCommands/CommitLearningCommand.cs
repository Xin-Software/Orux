using System.Security.Cryptography;
using System.Text.Json;
using Orux.Core;

namespace Orux.Application.LearningCommands;

/// <summary>Requests the commit learning operation.</summary>
public sealed record CommitLearningCommand(
    BrainReceipt Item,
    Discovery[] Changes,
    Replacement? Replacement,
    string? Model,
    string? Operation)
    : ICommand<StoredDocument[]>, IRecoverableCommand;

internal sealed class CommitLearningHandler(
    ActivationReader activationReader,
    ConversationAttention Attention,
    LearningChanges ledger)
    : ISyncCommandHandler<CommitLearningCommand, StoredDocument[]>
{
    /// <inheritdoc />
    public Result<StoredDocument[]> Handle(
        CommitLearningCommand message,
        CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        Discovery[] changes = message.Changes;
        Replacement? replacement = message.Replacement;
        string? operation = message.Operation;
        if (activationReader.Read(new ActivationQuery(item.RunId!)).External)
            throw new ApiError(403, "forbidden");
        if (changes.Length > 8 || (replacement?.Events.Length == 0 && changes.Length > 0))
            throw new ApiError(422, "invalid_learning");
        string batch = Convert.ToHexString(
            SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { changes, replacement })));
        operation ??= replacement == null ? "save:" + batch :
            $"replace:{replacement.ContextId}:{replacement.ExpectedRevision}";
        if (ledger.ReplayLearning(item.EventId, operation, batch) is { } saved)
            return Result<StoredDocument[]>.Success(saved);
        if (replacement != null)
            Attention.ReplaceFocus(replacement, item);
        string[] events = replacement?.Events ?? [item.EventId];
        return Result<StoredDocument[]>.Success(changes.Select(
            change => ledger.LearnDocument(
                item,
                change,
                events,
                operation,
                message.Model)).ToArray());
    }
}
