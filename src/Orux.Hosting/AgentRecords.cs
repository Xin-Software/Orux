using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;

namespace Orux.Hosting;

/// <summary>Accesses durable records under the authority of the current activation.</summary>
public sealed partial class AgentRecords : ModuleActivity<string, string>
{
    /// <summary>Gets or sets the operation pinned by the workflow author.</summary>
    [Input]
    public Input<string> Method { get; set; } = default!;

    /// <summary>Gets or sets the ordered categories for interleaved evidence selection.</summary>
    [Input]
    public Input<string> EvidenceOrder { get; set; } = default!;

    internal static BlockDescriptor Descriptor()
    {
        JsonElement text = JsonSerializer.SerializeToElement(new { type = "string" });
        var method = new ActivityField(
            "method",
            "String",
            JsonSerializer.SerializeToElement("catalogue"),
            1,
            48);
        var order = new ActivityField(
            "evidenceOrder",
            "String",
            JsonSerializer.SerializeToElement(""),
            0,
            32)
        { OmitWhenUnset = true };
        return new(
            "Agent records",
            [],
            ["done"],
            ["request"],
            ["result"],
            Configuration: [method, order],
            InputSchema: text,
            OutputSchema: text)
        { SupportsIsolation = true };
    }

    /// <inheritdoc/>
    protected override async ValueTask<(string Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        string input)
    {
        string result = await context.GetRequiredService<RecordOperations>().Execute(
            context.ExecutionRunId(),
            Method.Get(context)!,
            EvidenceOrder?.Get(context) ?? "",
            input,
            OperationTokens.Token(context));
        return (result, "done");
    }
}
