using static Orux.Application.Brain.BrainInbox;
using static Orux.Application.Learning.ReflectionEvidence;

namespace Orux.Application.Resources.Queries;

/// <summary>Requests budget progress data.</summary>
public sealed record BudgetProgressQuery(BrainReceipt Item)
    : IQuery<object?>;

internal sealed class BudgetProgressHandler(
    ReflectionEvidence evidence,
    IBrainReader brainReader)
    : ISyncQueryHandler<BudgetProgressQuery, object?>
{
    /// <inheritdoc />
    public Result<object?> Handle(BudgetProgressQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        if (!IsOperatorEvent(item.EventId))
            return Result<object?>.Success(null);
        if (brainReader.ReadBudgetProgress(item.EventId, item.RunId)
            is not string run)
            return Result<object?>.Success(null);
        return Result<object?>.Success(evidence.RunEvidence(
            item.EventId,
            run,
            Math.Min(4096, EvidenceBudget)));
    }
}
