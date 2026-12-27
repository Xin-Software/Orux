namespace Orux.Domain;

/// <summary>Controls the intake mode and hourly allowance for background work.</summary>
public sealed record DiscoveryPolicy(long Hourly, string? Intake, bool Paused)
{
    /// <summary>Validates a request. A value of minus one preserves the previous limit.</summary>
    public static string? Error(long hourly, string? intake)
    {
        if (intake is not (null or "agent" or "automatic"))
            return "invalid_intake";
        return hourly is < -1 or > 1000 ? "invalid_discovery_budget" : null;
    }

    /// <summary>Resolves an omitted hourly allowance before storage.</summary>
    public DiscoveryPolicy Resolve(long? previous) =>
        Hourly == -1 ? this with { Hourly = previous ?? 24 } : this;
}
