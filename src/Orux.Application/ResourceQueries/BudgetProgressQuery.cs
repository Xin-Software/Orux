using Orux.Core;
using static Orux.Application.Ledger.BrainInbox;
using static Orux.Application.Ledger.ReflectionEvidence;

namespace Orux.Application.ResourceQueries;

/// <summary>Requests budget progress data.</summary>
public sealed record BudgetProgressQuery(BrainReceipt Item)
    : IQuery<object?>;

internal sealed class BudgetProgressHandler(
    BrainTables brainTables,
    LedgerStorage writer,
    LedgerToolOperations ledger)
    : IQueryHandler<BudgetProgressQuery, object?>
{
    /// <inheritdoc />
    public Result<object?> Handle(BudgetProgressQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        lock (writer.Sync)
        {
            if (!IsOperatorEvent(item.EventId))
                return Result<object?>.Success(null);
            if (brainTables.BrainOrigins.ReadBudgetProgress(item.EventId, item.RunId)
                is not string run)
                return Result<object?>.Success(null);
            return Result<object?>.Success(ledger.ReflectionEvidence.RunEvidence(
                item.EventId,
                run,
                Math.Min(4096, EvidenceBudget)));
        }
    }
}
