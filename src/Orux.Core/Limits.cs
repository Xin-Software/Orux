using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orux.Core;

/// <summary>Sets the budgets and deadlines for workflow execution.</summary>
/// <param name="Calls">The maximum number of provider calls.</param>
/// <param name="CumulativeInput">The maximum cumulative provider input.</param>
/// <param name="CumulativeOutput">The maximum cumulative provider output.</param>
/// <param name="Activities">The maximum number of activities.</param>
/// <param name="Tools">The maximum number of tool calls.</param>
/// <param name="RunAgeSeconds">The maximum run age in seconds.</param>
/// <param name="ProviderSeconds">The provider request timeout in seconds.</param>
/// <param name="ReuseSettledReservations">Whether settled reservations can be reused.</param>
public sealed record ExecutionLimits(
    int Calls = 12,
    int CumulativeInput = 65536,
    int CumulativeOutput = 4096,
    int Activities = 128,
    int Tools = 8,
    int RunAgeSeconds = 3600,
    int ProviderSeconds = 30,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        bool ReuseSettledReservations = true
)
{
    /// <summary>The maximum serialized context size in bytes.</summary>
    public const int MaximumContextBytes = Capacity.MaxRequest;

    /// <summary>Loads execution limits or uses defaults when no file is supplied.</summary>
    public static ExecutionLimits Load(string? file)
    {
        ExecutionLimits limits = file == null
            ? new ExecutionLimits()
            : JsonSerializer.Deserialize<ExecutionLimits>(
                Skills.ReadFile(file, 4096),
                new JsonSerializerOptions(JsonSerializerDefaults.Web)
                {
                    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
                }
            ) ?? throw new InvalidDataException("Missing limits");
        return Validate(limits);
    }

    /// <summary>Checks that the execution limits are within the supported bounds.</summary>
    public static ExecutionLimits Validate(ExecutionLimits limits)
    {
        bool invalidBudget = limits.Calls is < 1 or > 64
            || limits.CumulativeInput is < 1 or > 1048576
            || limits.CumulativeOutput is < 1 or > 16384;
        bool invalidExecution = limits.Activities is < 1 or > 512 || limits.Tools is < 1 or > 64
            || limits.RunAgeSeconds is < 1 or > 86400 || limits.ProviderSeconds is < 1 or > 120;
        if (invalidBudget || invalidExecution)
            throw new InvalidDataException("Limits are outside supported bounds");
        return limits;
    }
}
