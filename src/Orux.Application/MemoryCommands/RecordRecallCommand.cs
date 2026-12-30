using Orux.Core;
using System.Text.Json;

namespace Orux.Application.MemoryCommands;

/// <summary>Records evidence shown to the active workflow.</summary>
public sealed record RecordRecallCommand(
    BrainReceipt Item,
    string Result,
    BrainEvidence[] Sources)
    : ICommand<bool>;

internal sealed class RecordRecallHandler(
    Catalog catalog,
    IBrainStore brainStore,
    IUsageStore usageStore)
    : ISyncCommandHandler<RecordRecallCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(RecordRecallCommand message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        if (catalog.CurrentBlock.Value is not { } block || item.RunId == null)
            throw new InvalidOperationException("missing_recall_activity");
        usageStore.RecordRecall(
            item.RunId,
            block.Run,
            block.Visit,
            RecallTracking.RecallDigest(message.Result),
            JsonSerializer.Serialize(message.Sources));
        // Keep the legacy inbox projection ordered and distinct across refinements.
        if (brainStore.ReadRecordRecall(item.RunId) is string prior)
        {
            BrainEvidence[] seen = JsonSerializer.Deserialize<BrainEvidence[]>(prior)!;
            brainStore.RecordRecall(
                item.RunId,
                JsonSerializer.Serialize(seen.Union(message.Sources)));
        }
        return Result<bool>.Success(true);
    }
}
