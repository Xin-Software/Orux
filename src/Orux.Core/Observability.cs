using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Orux.Core;

public static class Observability
{
    public const string Name = "orux";
    public static readonly ActivitySource Source = new(Name);
    public static readonly Meter Meter = new(Name);
    public static readonly Counter<long> Transitions = Meter.CreateCounter<long>("orux.run.transitions");
    public static readonly Histogram<double> Durations = Meter.CreateHistogram<double>("orux.activity.duration", "ms");
}
