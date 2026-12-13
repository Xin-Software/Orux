using System.Text.Json;

namespace Orux.Core;

public sealed record Metric(string Name, double Value, long Sequence);
