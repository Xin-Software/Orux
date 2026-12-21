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
    int? CumulativeInput = null,
    int? CumulativeOutput = null,
    int Activities = 128,
    int Tools = 64,
    int RunAgeSeconds = 3600,
    int ProviderSeconds = 30,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        bool ReuseSettledReservations = true
)
{
    /// <summary>Optional shared weekly inference budget.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WeeklyBudget? Weekly { get; init; }

    /// <summary>The maximum serialized context size in bytes.</summary>
    public const int MaximumContextBytes = Capacity.MaxRequest;

    /// <summary>Loads execution limits or uses defaults when no file is supplied.</summary>
    public static ExecutionLimits Load(string? file)
    {
        if (file == null)
            return new();
        using var document = JsonDocument.Parse(
            Skills.ReadFile(file, 65536),
            new JsonDocumentOptions { AllowDuplicateProperties = false }
        );
        ExecutionLimits limits = document.RootElement.Deserialize<ExecutionLimits>(
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            }
        ) ?? throw new InvalidDataException("Missing limits");
        var keys = document.RootElement.EnumerateObject().Select(p => p.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (keys.Count != document.RootElement.GetPropertyCount())
            throw new InvalidDataException("Duplicate execution limit");
        return Validate(limits, keys.Contains);
    }

    /// <summary>Applies weekly defaults only to omitted counts.</summary>
    public static ExecutionLimits Validate(ExecutionLimits limits, Func<string, bool> supplied)
    {
        if (limits.Weekly != null)
            limits = limits with
            {
                Calls = supplied(nameof(Calls)) ? limits.Calls : 4096,
                Tools = supplied(nameof(Tools)) ? limits.Tools : 4096,
                Activities = supplied(nameof(Activities)) ? limits.Activities : 65536,
            };
        return Validate(limits);
    }

    /// <summary>Checks that the execution limits are within the supported bounds.</summary>
    public static ExecutionLimits Validate(ExecutionLimits limits)
    {
        limits.Weekly?.Validate();
        ValidateCounts(limits);
        if (limits.CumulativeInput is < 1 || limits.CumulativeOutput is < 1
            || limits.RunAgeSeconds is < 1 or > 86400 || limits.ProviderSeconds is < 1 or > 120)
            throw new InvalidDataException("Limits are outside supported bounds");
        return limits;
    }

    private static void ValidateCounts(ExecutionLimits limits)
    {
        int requests = limits.Weekly == null ? 64 : 4096;
        int activities = limits.Weekly == null ? 512 : 65536;
        if (limits.Activities < 1 || limits.Activities > activities)
            throw new InvalidDataException("Activity limit is outside supported bounds");
        if (limits.Tools < 1 || limits.Tools > requests
            || limits.Calls < 1 || limits.Calls > requests)
            throw new InvalidDataException("Limits are outside supported bounds");
    }
}
