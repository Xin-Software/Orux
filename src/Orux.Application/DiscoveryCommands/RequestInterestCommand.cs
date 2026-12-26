using static Orux.Application.Ledger.DiscoveryCycle;
using Orux.Core;

namespace Orux.Application.DiscoveryCommands;

internal sealed record RequestInterestCommand(
    BrainReceipt Item,
    string Text)
    : ICommand<object>;

internal sealed class RequestInterestHandler(
    BrainTables brainTables,
    DiscoveryTables discoveryTables,
    DiscoveryCycle ledger)
    : ICommandHandler<RequestInterestCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(RequestInterestCommand message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        string text = message.Text;
        string origin = item.EventId;
        string? parent = null;
        if (IsDiscovery(origin))
        {
            parent = item.Text;
            origin = discoveryTables.DiscoveryItems.ReadRequestInterest(
                        parent,
                        item.RunId) as string
                            ?? throw new ApiError(409, "discovery_inactive");
            ledger.CheckTangent(origin, parent, text);
        }
        else if (brainTables.BrainInbox.ReadRequestInterest(origin, item.RunId) == null)
            throw new ApiError(409, "brain_changed");
        string id = ledger.OfferDiscovery(
            new(origin, "interest", parent ?? "", Parent: parent, Interest: text))
                ?? throw new ApiError(409, "discovery_unavailable");
        if ((string?)discoveryTables.DiscoveryItems.GetInterestById(id) != text)
            throw new ApiError(409, "interest_conflict");
        if (parent != null)
            discoveryTables.DiscoveryItems.UpdateRequestInterest(id, parent);
        else if (ledger.AgentIntake())
            ledger.AttachOpportunities(id, item.RunId!);
        return Result<object>.Success(new { itemId = id });
    }
}
