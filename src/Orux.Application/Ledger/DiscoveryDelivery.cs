using System.Globalization;

namespace Orux.Application.Ledger;

public sealed partial class DiscoveryCycle
{
    internal static string DiscoveryItem(string activation) =>
        activation[DiscoveryPrefix.Length..].Split('/')[0];

    // Queue times use whole seconds. Never run a deferred continuation before its deadline.
    internal static long? DiscoveryWake(string? deadline)
    {
        if (deadline == null)
            return null;
        DateTimeOffset at = DateTimeOffset.Parse(deadline, CultureInfo.InvariantCulture);
        long seconds = at.ToUnixTimeSeconds();
        return at.Ticks % TimeSpan.TicksPerSecond == 0 ? seconds : seconds + 1;
    }
}
