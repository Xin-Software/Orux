using System.Text.Json;

namespace Orux.Application.MemoryCommands;

internal sealed record RecordRecallCommand(
    BrainReceipt Item,
    string Result,
    BrainEvidence[] Sources,
    (string Run, string Block, string Visit) Block)
    : ICommand<bool>;

internal sealed class RecordRecallHandler(
    IBrainStore brainStore,
    IUsageStore usageStore)
    : ICommandHandler<RecordRecallCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(RecordRecallCommand message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        usageStore.InsertRecordRecall(
            item.RunId ?? throw new InvalidOperationException("missing_run"),
            message.Block.Run,
            message.Block.Visit,
            LedgerAccounting.RecallDigest(message.Result),
            JsonSerializer.Serialize(message.Sources));
        // Keep the legacy inbox projection ordered and distinct across refinements.
        if (brainStore.ReadRecordRecall(item.RunId) is string prior)
        {
            BrainEvidence[] seen = JsonSerializer.Deserialize<BrainEvidence[]>(prior)!;
            brainStore.UpdateRecordRecall(
                item.RunId ?? throw new InvalidOperationException("missing_run"),
                JsonSerializer.Serialize(seen.Union(message.Sources)));
        }
        return Result<bool>.Success(true);
    }
}
