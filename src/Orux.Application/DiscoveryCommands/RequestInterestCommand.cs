using static Orux.Application.Exploration.DiscoveryEvents;
using Orux.Core;

namespace Orux.Application.DiscoveryCommands;

internal sealed record RequestInterestCommand(
    BrainReceipt Item,
    string Text)
    : ICommand<object>;

internal sealed class RequestInterestHandler(
    IBrainStore brainStore,
    IDiscoveryStore discoveryStore,
    DiscoveryQueue discoveryQueue,
    DiscoveryEvidence discoveryEvidence)
    : ISyncCommandHandler<RequestInterestCommand, object>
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
            origin = discoveryStore.ReadRequestInterest(
                        parent,
                        item.RunId)
                            ?? throw new ApiError(409, "discovery_inactive");
            discoveryEvidence.CheckTangent(origin, parent, text);
        }
        else if (!brainStore.IsRunningEvent(origin, item.RunId))
            throw new ApiError(409, "brain_changed");
        string id = discoveryQueue.OfferDiscovery(
            new(origin, "interest", parent ?? "", Parent: parent, Interest: text))
                ?? throw new ApiError(409, "discovery_unavailable");
        if ((string?)discoveryStore.GetInterestById(id) != text)
            throw new ApiError(409, "interest_conflict");
        if (parent != null)
            discoveryStore.RequestInterest(id, parent);
        else if (discoveryQueue.AgentIntake())
            discoveryEvidence.AttachOpportunities(id, item.RunId!);
        return Result<object>.Success(new { itemId = id });
    }
}
