using static Orux.Application.Exploration.DiscoveryEvents;
using Orux.Core;

namespace Orux.Application.Brain;

/// <summary>Provides brain dispatch operations.</summary>
public sealed class BrainDispatch
{
    private readonly ICommandBus commands;
    private readonly Catalog Catalog;
    private readonly BrainCycle BrainCycle;
    private readonly DiscoveryDelivery discoveryDelivery;

    internal BrainDispatch(
        ICommandBus commands,
        Catalog Catalog,
        BrainCycle BrainCycle,
        DiscoveryDelivery discoveryDelivery)
    {
        this.commands = commands;
        this.Catalog = Catalog;
        this.BrainCycle = BrainCycle;
        this.discoveryDelivery = discoveryDelivery;
    }

    /// <summary>Advances the current brain activation.</summary>
    public void AdvanceBrain(Action<Submission> admit)
    {
        Submission? input = null;
        try
        {
            if (Catalog.Activities.ContainsKey("Managed Agent"))
                input = BrainCycle.Next() ?? discoveryDelivery.NextDiscovery();
            if (input != null)
                admit(input);
        }
        catch (ApiError error) when (error.Message is "brain_changed" or "capacity")
        {
            // The next poll rechecks the current configuration and available capacity.
        }
        catch (ApiError error)
        {
            if (input?.BrainEvent is string id && IsDiscovery(id))
                _ = commands.Send<FailDiscoveryCommand, int>(
                    new FailDiscoveryCommand(id, error.Message)).Require();
            else
                _ = commands.Send<RejectBrainEventCommand, int>(
                    new RejectBrainEventCommand(
                        input?.BrainEvent,
                        error.Message,
                        Retry: true)).Require();
        }
    }
}
