using static Orux.Application.Ledger.ConversationAttention;
using Orux.Core;

namespace Orux.Application.ConversationQueries;

/// <summary>Requests current experience data.</summary>
public sealed record CurrentExperienceQuery(
    BrainReceipt Item,
    HistoryPage Page)
    : IQuery<object?>;

internal sealed class CurrentExperienceHandler(
    IBrainReader brain,
    IConversationAttentionProjection ledger)
    : ISyncQueryHandler<CurrentExperienceQuery, object?>
{
    /// <inheritdoc />
    public Result<object?> Handle(CurrentExperienceQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        HistoryPage page = message.Page;
        if (!ledger.SelectedSubject(item, page.Id))
            return Result<object?>.Success(null);
        BrainDisposition? decision = brain.GetDecisionByRun(item.RunId) is string saved
            ? BrainDisposition.Read(saved) : null;
        return Result<object?>.Success(new
        {
            item.EventId,
            item.RunId,
            contextId = page.Id,
            message = item.Text,
            checkpointEligible = decision != null && !page.More && page.Turns.Length < 32,
            proposedReply = decision?.Reply,
            decision,
            item.Sources,
        });
    }
}
