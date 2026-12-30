using Orux.Application.Resources;
using Orux.Application.RunManagement;
using System.Text;
using System.Text.Json;

namespace Orux.Tools;

// Each pipe can split a credential across reads. Protect each prefix before combining them.
internal sealed class ShellPreview : IDisposable
{
    private readonly Lock sync = new();
    private readonly ExecutionPreviews previews;
    private readonly ProtectedValues secrets;
    private readonly string run;
    private readonly string call;
    private readonly string command;
    private ProtectedValues? variables;
    private string stdout = "";
    private string stderr = "";
    private long version;
    private bool closed;

    internal ShellPreview(
        ExecutionPreviews previews,
        ProtectedValues secrets,
        string run,
        string call,
        JsonElement arguments)
    {
        this.previews = previews;
        this.secrets = secrets;
        this.run = run;
        this.call = call;
        string input = arguments.GetProperty("command").GetString()!;
        command = "$ " + (input.Length > 2048 ? input[..2047] + "…" : input);
        Publish();
    }

    internal void Protect(ProtectedValues masking) => variables = masking;

    internal byte[] CapturedPrefix(ReadOnlySpan<byte> bytes)
    {
        // Keep partial UTF-8 sequences and split credentials out of persistent artifacts.
        char[] prefix = new char[bytes.Length];
        int length = Encoding.UTF8.GetDecoder().GetChars(bytes, prefix, false);
        string text = new(prefix, 0, length);
        string safe = secrets.Preview(variables?.Preview(text) ?? text);
        ReadOnlySpan<byte> marker = "\n[stream capture limit reached]"u8;
        byte[] captured = new byte[bytes.Length];
        Encoding.UTF8.GetEncoder().Convert(
            safe,
            captured.AsSpan(0, bytes.Length - marker.Length),
            false,
            out _,
            out int written,
            out _);
        marker.CopyTo(captured.AsSpan(written));
        return captured[..(written + marker.Length)];
    }

    internal void Update(ReadOnlyMemory<byte> bytes, bool error)
    {
        lock (sync)
        {
            if (closed)
                return;
            // Wait for complete UTF-8 characters before checking for split secrets.
            if (!System.Text.Unicode.Utf8.IsValid(bytes.Span))
                return;
            string raw = Encoding.UTF8.GetString(bytes.Span);
            string text = secrets.Preview(variables?.Preview(raw) ?? raw);
            if (error)
                stderr = text;
            else
                stdout = text;
            Publish();
        }
    }

    private void Publish()
    {
        const string separator = "\n[stderr]\n";
        int space = 8192 - command.Length - 1 - separator.Length;
        int errors = Math.Min(stderr.Length, Math.Max(space / 2, space - stdout.Length));
        string text = command + "\n" + Tail(stdout, space - errors);
        if (errors > 0)
            text += separator + Tail(stderr, errors);
        previews.Update(run, call, ++version, text, true);
    }

    private static string Tail(string text, int limit) =>
        text.Length <= limit ? text : "…" + text[^(limit - 1)..];

    /// <summary>Stops late pipe reads from replacing the next invocation's preview.</summary>
    public void Dispose()
    {
        lock (sync)
        {
            closed = true;
            previews.Clear(run, call);
        }
    }
}
