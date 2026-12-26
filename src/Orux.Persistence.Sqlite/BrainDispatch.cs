using Orux.Core;
using static Orux.Persistence.Sqlite.DiscoveryCommands;

namespace Orux.Persistence.Sqlite;

internal sealed class BrainDispatch(
    Catalog Catalog,
    DiscoveryCommands Discovery,
    Func<Settlement> getSettlement,
    Func<BrainCycle> getBrainCycle)
{
    private Settlement Settlement => getSettlement();
    private BrainCycle BrainCycle => getBrainCycle();

    internal void AdvanceBrain(Action<Submission> admit)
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
                Discovery.FailDiscovery(id, error.Message);
            else
                Settlement.RejectBrainEvent(input?.BrainEvent, error.Message);
        }
    }
}
