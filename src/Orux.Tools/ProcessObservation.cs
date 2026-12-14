using System.Text.Json;
using Orux.Core;

namespace Orux.Tools;

internal sealed record ProcessObservation(
    int ExitCode,
    string Stdout,
    string Stderr,
    long DurationMs
)
{
    internal static JsonElement Schema =>
        JsonSerializer.SerializeToElement(
            new
            {
                type = "object",
                required = new[]
                {
                    "exitCode",
                    "stdout",
                    "stderr",
                    "durationMs",
                    "truncated",
                    "artifact",
                },
                additionalProperties = false,
                properties = new
                {
                    exitCode = new { type = "integer" },
                    stdout = new { type = "string" },
                    stderr = new { type = "string" },
                    durationMs = new { type = "integer" },
                    truncated = new { type = "boolean" },
                    artifact = new { type = new[] { "string", "null" } },
                },
            }
        );

    internal string Result(IToolOperations ledger, string run, string call)
    {
        bool truncated = Stdout.Length + Stderr.Length > 1024;
        string Preview(string text) => truncated ? text[..Math.Min(512, text.Length)] : text;
        string? artifact = truncated
            ? ledger.StoreToolArtifact(run, call, Stdout + "\n[stderr]\n" + Stderr)
            : null;
        return JsonSerializer.Serialize(
            new
            {
                ExitCode,
                stdout = Preview(Stdout),
                stderr = Preview(Stderr),
                DurationMs,
                truncated,
                artifact,
            },
            JsonSerializerOptions.Web
        );
    }
}
