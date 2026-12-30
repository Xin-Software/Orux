using Orux.Core;
using System.Security.Cryptography;
using System.Text.Json;

namespace Orux.Application.Accounting;

internal sealed class PromptHistory(
    ICommitActions commits,
    IUsageStore usageData)
{
    private sealed record Part(string Section, int Bytes, byte[] Digest);

    private sealed record Snapshot(
        string Id,
        string Run,
        string? Provider,
        string? Model,
        Part[] Parts);

    // Keep only the last committed sample. Never persist the fingerprints.
    private Snapshot? previousPrompt;

    private static Part Measure(PromptPart part)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(part);
        string section = part.Role switch
        {
            "tool definition" => "tools",
            "instructions" or "system" or "developer" => "identity",
            "user" => "input",
            "tool" or "assistant" => "execution",
            _ => "other",
        };
        return new(section, bytes.Length, SHA256.HashData(bytes));
    }

    internal void ComparePrompt(
        string id,
        string run,
        string? provider,
        string? model,
        IReadOnlyList<PromptPart>? prompt)
    {
        if (prompt == null)
            return;
        Part[] parts = prompt.OrderBy(p => p.Role != "tool definition").Select(Measure).ToArray();
        var sample = new Snapshot(id, run, provider, model, parts);
        commits.AfterCommit(() => previousPrompt = sample);
        if (previousPrompt is not { } last || last.Run != run
            || last.Provider != provider || last.Model != model)
            return;
        int index = 0;
        long bytes = 0;
        while (index < parts.Length && index < last.Parts.Length
            && parts[index].Digest.AsSpan().SequenceEqual(last.Parts[index].Digest))
        {
            bytes += parts[index].Bytes;
            index++;
        }
        string change = index == last.Parts.Length ? "same" : "shorter";
        if (index < parts.Length)
            change = parts[index].Section;
        // Revoking the last tool exposes the next instruction at the old tool boundary.
        if (index < last.Parts.Length && last.Parts[index].Section == "tools")
            change = "tools";
        usageData.RecordPromptChange(id, last.Id, change, bytes);
    }
}
