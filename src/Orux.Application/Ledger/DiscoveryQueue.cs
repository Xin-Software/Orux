namespace Orux.Application.Ledger;

/// <summary>Provides discovery cycle operations.</summary>
public sealed partial class DiscoveryCycle
{
    internal const string DiscoveryPrefix = " discovery ";

    /// <summary>Checks whether the discovery cycle is discovery.</summary>
    public static bool IsDiscovery(string id) =>
        id.StartsWith(DiscoveryPrefix, StringComparison.Ordinal);

    internal static long DiscoveryTime => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    internal sealed record Opportunity(
        string Origin,
        string Reason,
        string Reference = "",
        long Revision = 0,
        string? Parent = null,
        string? Interest = null);
}
