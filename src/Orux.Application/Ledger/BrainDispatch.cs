using Orux.Core;
using static Orux.Application.Ledger.DiscoveryCycle;

namespace Orux.Application.Ledger;

/// <summary>Provides brain dispatch operations.</summary>
public sealed class BrainDispatch
{
    private readonly Catalog Catalog;
    private readonly DiscoveryCycle Discovery;
    private readonly LedgerSession writer;
    private readonly BrainCycle BrainCycle;

    internal BrainDispatch(
        Catalog Catalog,
        DiscoveryCycle Discovery,
        LedgerSession writer,
        BrainCycle BrainCycle)
    {
        this.Catalog = Catalog;
        this.Discovery = Discovery;
        this.writer = writer;
        this.BrainCycle = BrainCycle;
    }

    /// <summary>Advances the current brain activation.</summary>
    public void AdvanceBrain(Action<Submission> admit)
    {
        Submission? input = null;
        try
        {
            if (Catalog.Activities.ContainsKey("Managed Agent"))
                input = BrainCycle.Next() ?? Discovery.NextDiscovery();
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
                _ = writer.Commands.Send<FailDiscoveryCommand, int>(
                    new FailDiscoveryCommand(id, error.Message)).Require();
            else
                _ = writer.Commands.Send<RejectBrainEventCommand, int>(
                    new RejectBrainEventCommand(
                        input?.BrainEvent,
                        error.Message,
                        Retry: true)).Require();
        }
    }
}
