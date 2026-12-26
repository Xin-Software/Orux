using System.Text.Json;
using Orux.Core;

namespace Orux.Application.MemoryCommands;

internal sealed record RecordRecallCommand(
    BrainReceipt Item,
    string Result,
    BrainEvidence[] Sources,
    (string Run, string Block, string Visit) Block)
    : ICommand<bool>;

internal sealed class RecordRecallHandler(
    BrainTables brainTables,
    UsageTables usageTables)
    : ICommandHandler<RecordRecallCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(RecordRecallCommand message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        usageTables.RecallReceipts.InsertRecordRecall(
            item.RunId ?? throw new InvalidOperationException("missing_run"),
            message.Block.Run,
            message.Block.Visit,
            LedgerAccounting.RecallDigest(message.Result),
            JsonSerializer.Serialize(message.Sources));
        // Keep the legacy inbox projection ordered and distinct across refinements.
        if (brainTables.BrainInbox.ReadRecordRecall(item.RunId) is string prior)
        {
            BrainEvidence[] seen = JsonSerializer.Deserialize<BrainEvidence[]>(prior)!;
            brainTables.BrainInbox.UpdateRecordRecall(
                item.RunId ?? throw new InvalidOperationException("missing_run"),
                JsonSerializer.Serialize(seen.Union(message.Sources)));
        }
        return Result<bool>.Success(true);
    }
}
