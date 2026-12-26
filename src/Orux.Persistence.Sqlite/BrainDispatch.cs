using Orux.Core;
using static Orux.Persistence.Sqlite.DiscoveryCycle;

namespace Orux.Persistence.Sqlite;

internal sealed class BrainDispatch(
    Catalog Catalog,
    DiscoveryCycle Discovery,
    SqliteWriteContext writer,
    BrainCycle BrainCycle)
{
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
                _ = writer.Commands.Send<FailDiscoveryCommand, int>(
                    new FailDiscoveryCommand(id, error.Message)).Value;
            else
                _ = writer.Commands.Send<RejectBrainEventCommand, int>(
                    new RejectBrainEventCommand(
                        input?.BrainEvent,
                        error.Message,
                        Retry: true)).Value;
        }
    }
}
