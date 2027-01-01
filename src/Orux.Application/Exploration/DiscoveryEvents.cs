using System.Globalization;

namespace Orux.Application.Exploration;

/// <summary>Identifies discovery events and their source activations.</summary>
public static class DiscoveryEvents
{
    /// <summary>Selects native graph navigation on a dedicated installation.</summary>
    public static bool Navigation =>
        Environment.GetEnvironmentVariable("ORUX_MEMORY_GRAPH") == "1";

    /// <summary>Uses the model budget for immediate graph history.</summary>
    public static bool Immediate =>
        Navigation && Environment.GetEnvironmentVariable("ORUX_GRAPH_CONTEXT") == "1";

    /// <summary>Enables local graph storage and retrieval.</summary>
    public static bool Unified => Navigation || ExperienceWindows.IndexPolicy == "unified";

    /// <summary>Enables the experimental retrieval maintenance policy.</summary>
    public static bool Maintenance =>
        ExperienceWindows.IndexPolicy == "maintenance" || Progressive || Unified;

    /// <summary>Enables progressive memory navigation for the experiment.</summary>
    public static bool Progressive => ExperienceWindows.IndexPolicy == "progressive" || LocalIndex;

    /// <summary>Enables reference navigation with or without descriptive labels.</summary>
    public static bool LocalIndex =>
        ExperienceWindows.IndexPolicy is "descriptive" or "pointers" || Lineage;

    internal static bool Lineage => ExperienceWindows.IndexPolicy == "lineage" || Direct;

    /// <summary>Leaves relationship traversal to the foreground reader.</summary>
    public static bool Direct => ExperienceWindows.IndexPolicy is "direct" or "preview";

    /// <summary>Returns short search cards until the reader opens a document.</summary>
    public static bool Preview => ExperienceWindows.IndexPolicy == "preview";

    internal static int Interval
    {
        get
        {
            string? raw = Environment.GetEnvironmentVariable("ORUX_EXPERIMENT_FLUSH_SECONDS");
            return Maintenance && int.TryParse(raw, out int n) && n > 0 ? n : 0;
        }
    }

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
