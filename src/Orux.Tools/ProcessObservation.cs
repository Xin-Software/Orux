using System.Text;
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
    // Preserve lossy display previews, but never repair invalid JSON bytes silently.
    internal bool StdoutValidUtf8 { get; private init; } = true;

    internal static ProcessObservation Decode(
        int exitCode,
        ReadOnlyMemory<byte> stdout,
        ReadOnlyMemory<byte> stderr,
        long duration
    ) => new(
        exitCode,
        Encoding.UTF8.GetString(stdout.Span),
        Encoding.UTF8.GetString(stderr.Span),
        duration
    )
    {
        StdoutValidUtf8 = System.Text.Unicode.Utf8.IsValid(stdout.Span),
    };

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
