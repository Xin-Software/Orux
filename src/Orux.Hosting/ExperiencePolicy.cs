using Orux.Application;

namespace Orux.Hosting;

internal static class ExperiencePolicy
{
    internal static object? Read(
        IQueryBus queries,
        BrainReceipt item,
        BrainSettings settings,
        string? search = null,
        IReadOnlyDictionary<string, long>? selected = null)
    {
        int bytes = HistoryBytes(settings);
        bool worker = DiscoveryEvents.Maintenance && DiscoveryEvents.IsDiscovery(item.EventId);
        if (bytes == 0 || (!worker && !BrainInbox.IsOperatorEvent(item.EventId)))
            return null;
        return queries.Get<ExperienceQuery, object?>(
            new ExperienceQuery(item, bytes, search, selected)).Require();
    }

    private static int HistoryBytes(BrainSettings settings)
    {
        if (settings.HistoryLimit == 0 || settings.RecallLimit == 0)
            return 0;
        string? raw = Environment.GetEnvironmentVariable("ORUX_EXPERIMENT_EXPERIENCE_BYTES");
        if (!int.TryParse(raw, out int bytes) || bytes < 512)
            return 0;
        int ceiling = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes);
        return Math.Min(bytes, ceiling / 3);
    }
}
