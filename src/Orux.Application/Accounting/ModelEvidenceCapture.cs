using Orux.Core;
using System.Text.Json;

namespace Orux.Application.Accounting;

internal sealed class ModelEvidenceCapture(
    IUsageStore usageData,
    Catalog catalog,
    EvidencePolicy evidencePolicy)
{
    // A rejected tool call has no admission. Keep only recognised names, never arguments.
    internal void RecordProposals(string attempt, IReadOnlyList<PromptPart> response)
    {
        PromptPart[] calls = response
            .Where(p => p.Text == "Tool call" && p.Data.HasValue).ToArray();
        if (calls.Length == 0)
            return;
        string? version = usageData.ReadRecordProposals(attempt);
        string[] bindings = version == null ? [] : catalog.DesignFor(version)?.Rows
            .SelectMany(r => r.Tools ?? []).Distinct().ToArray() ?? [];
        string[] names = calls.Take(32).Select(
            c => ProposalName(c.Data!.Value, bindings)).ToArray();
        usageData.RecordProposals(
            attempt,
            JsonSerializer.Serialize(names),
            calls.Length);
    }

    private string ProposalName(JsonElement data, string[] bindings)
    {
        if (data.ValueKind != JsonValueKind.Object
            || !data.TryGetProperty("Name", out JsonElement property)
            || property.ValueKind != JsonValueKind.String)
            return "unknown";
        string name = property.GetString()!;
        string prefix = "workflow:" + name + "@";
        if (name == BuiltInTools.Shell || catalog.ToolResource(name) != null
            || bindings.Any(b => b.StartsWith(prefix, StringComparison.Ordinal)))
            return catalog.Secrets.Redact(name);
        return "unknown";
    }

    internal void CaptureModelEvidence(
        string attempt,
        string direction,
        IReadOnlyList<PromptPart>? parts)
    {
        JsonElement? original = evidencePolicy.Capture && parts != null
            ? JsonSerializer.SerializeToElement(parts, JsonSerializerOptions.Web)
            : (JsonElement?)null;
        CapturedEvidence evidence = EvidenceCapture.Capture(
            evidencePolicy.Capture,
            catalog.Secrets,
            original);
        usageData.CaptureModelEvidence(
            attempt,
            direction,
            evidence.Availability,
            evidence.Body);
    }
}
