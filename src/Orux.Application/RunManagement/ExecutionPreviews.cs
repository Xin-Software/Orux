using System.Collections.Concurrent;

namespace Orux.Application.RunManagement;

/// <summary>Stores one replaceable output preview per active execution.</summary>
/// <remarks>Final outcomes remain in the execution records.</remarks>
/// <param name="secrets">Protects secret values in preview text.</param>
public sealed class ExecutionPreviews(ProtectedValues secrets)
{
    private readonly ConcurrentDictionary<string, Preview> current = new();

    /// <summary>Represents the current output preview for an execution attempt.</summary>
    /// <param name="Attempt">The execution attempt identifier.</param>
    /// <param name="Version">The preview version.</param>
    /// <param name="Text">The preview text with secrets protected.</param>
    /// <param name="Kind">The type of output being previewed.</param>
    public sealed record Preview(string Attempt, long Version, string Text, string Kind);

    /// <summary>Replaces the preview for a run with the latest output.</summary>
    public void Update(string run, string attempt, long version, string text, bool process = false)
    {
        if (text.Length > 8192)
            throw new InvalidDataException("stream_output_limit");
        current[run] = new(
            attempt,
            version,
            secrets.Preview(text),
            process ? "process.preview" : "assistant.preview");
    }

    /// <summary>Returns the current preview for a run, if one exists.</summary>
    public Preview? Read(string run) => current.GetValueOrDefault(run);

    /// <summary>Removes the preview if it still belongs to the given attempt.</summary>
    public void Clear(string run, string attempt)
    {
        if (current.TryGetValue(run, out Preview? value) && value.Attempt == attempt)
            current.TryRemove(new KeyValuePair<string, Preview>(run, value));
    }
}
