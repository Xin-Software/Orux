using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Orux.Core;

/// <summary>Provides the tracing and metrics instruments for Orux runs.</summary>
public static class Observability
{
    /// <summary>The instrumentation name used for tracing and metrics.</summary>
    public const string Name = "orux";

    /// <summary>The source for Orux activity traces.</summary>
    public static readonly ActivitySource Source = new(Name);

    /// <summary>The meter that owns the Orux metrics instruments.</summary>
    public static readonly Meter Meter = new(Name);

    /// <summary>Counts run transitions.</summary>
    public static readonly Counter<long> Transitions = Meter.CreateCounter<long>(
        "orux.run.transitions"
    );
    /// <summary>Counts rejected values by capacity domain.</summary>
    public static readonly Counter<long> CapacityRejections = Meter.CreateCounter<long>(
        "orux.capacity.rejections"
    );
    /// <summary>Measures inference request sizes in bytes.</summary>
    public static readonly Histogram<int> RequestBytes = Meter.CreateHistogram<int>(
        "orux.inference.request.size",
        "By"
    );

    /// <summary>Records activity durations in milliseconds.</summary>
    public static readonly Histogram<double> Durations =
        Meter.CreateHistogram<double>("orux.activity.duration", "ms");
}
