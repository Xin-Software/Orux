using Microsoft.Extensions.Configuration;

namespace Orux.Tools;

/// <summary>Defines resource ceilings for registered process tools.</summary>
/// <param name="MemoryMiB">The memory limit in mebibytes.</param>
/// <param name="CpuSeconds">The CPU time limit in seconds.</param>
/// <param name="Processes">The process count limit.</param>
/// <param name="TemporaryMiB">The temporary storage limit in mebibytes.</param>
public sealed record SandboxLimits(
    int MemoryMiB = 256,
    int CpuSeconds = 5,
    int Processes = 64,
    int TemporaryMiB = 4
)
{
    /// <summary>Reads and validates configured sandbox limits.</summary>
    public static SandboxLimits From(IConfiguration config)
    {
        int Limit(string key, int fallback, int min, int max)
        {
            if (config[key] == null)
                return fallback;
            if (int.TryParse(config[key], out int n) && n >= min && n <= max)
                return n;
            throw new InvalidDataException($"{key} must be between {min} and {max}.");
        }
        return new(
            Limit("Sandbox:MemoryMiB", 256, 32, 2048),
            Limit("Sandbox:CpuSeconds", 5, 1, 30),
            Limit("Sandbox:Processes", 64, 4, 128),
            Limit("Sandbox:TemporaryMiB", 4, 1, 32)
        );
    }
}
