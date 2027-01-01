namespace Orux.Application.Brain.Queries;

/// <summary>Requests activation view data.</summary>
public sealed record ActivationViewQuery(BrainReceipt Item)
    : IQuery<string>;

internal sealed class ActivationViewHandler(
    BrainStimulusReader ledger)
    : ISyncQueryHandler<ActivationViewQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(ActivationViewQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        if (BrainInbox.IsOperatorEvent(item.EventId))
        {
            string view = System.Text.Json.JsonSerializer.Serialize(new
            {
                version = 1,
                source = "operator",
                principal = "local",
                eventId = item.EventId,
                conversationId = item.ConversationId,
                replyTo = item.ConversationId,
                time = RunFacts.Now(),
                outstanding = ledger.OutstandingWork(item.ConversationId),
                message = item.Text,
            });
            return Result<string>.Success(view);
        }
        return Result<string>.Success(ledger.Stimulus(item, null, []));
    }
}
