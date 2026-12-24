using System.Text.Json;
using Elsa.Workflows;
using Orux.Core;
using Orux.Workflows;

namespace Orux.AI;

/// <summary>Loads text from a workflow binding or the session environment.</summary>
[Elsa.Workflows.Attributes.Activity("Orux")]
public sealed class LoadText : DynamicModuleActivity
{
    /// <inheritdoc />
    public override async ValueTask<(string, string)> InvokeAsync(
        ActivityExecutionContext context,
        string input
    )
    {
        WorkflowRow row = Row(context);
        if (row.FileSource == null)
            return (input, "done");
        Dictionary<string, string> files = await ReadFiles(context, input);
        string text = string.Join(row.FileSource.Separator ?? "\n\n", files.Values);
        return (JsonSerializer.Serialize(text), "done");
    }

    internal static Task<Dictionary<string, string>> ReadFiles(
        ActivityExecutionContext context,
        string? input,
        bool headers = false
    ) => context.GetRequiredService<IEnvironmentFiles>().Read(
        context.GetRequiredService<IToolOperations>(),
        context.ExecutionRunId(),
        input == null ? null : JsonSerializer.Deserialize<string>(input),
        headers,
        OperationTokens.Token(context)
    );
}

/// <summary>Loads structured skills for use in a workflow context.</summary>
[Elsa.Workflows.Attributes.Activity("Orux")]
public sealed class LoadSkill : DynamicModuleActivity
{
    /// <inheritdoc />
    public override async ValueTask<(string, string)> InvokeAsync(
        ActivityExecutionContext context,
        string input
    )
    {
        SkillDefinition[] skills = Row(context).FileSource != null
            ? (await LoadText.ReadFiles(context, input)).Values.Select(Parse).ToArray()
            : [JsonSerializer.Deserialize<SkillDefinition>(input, WorkflowDesign.Json)!];
        SkillLoading.Validate(skills);
        return (JsonSerializer.Serialize(skills, WorkflowDesign.Json), "done");
    }

    internal static SkillDefinition Parse(string content)
    {
        string text = content.TrimStart('\uFEFF').ReplaceLineEndings("\n");
        int end = text.IndexOf("\n---\n", StringComparison.Ordinal);
        if (!text.StartsWith("---\n", StringComparison.Ordinal) || end < 4)
            throw ValueSchema.Error("skill", "Expected skill front matter.");
        string[] fields = text[4..end].Split('\n');
        string Field(string key)
        {
            string[] lines = fields.Where(
                line => line.StartsWith(key + ":", StringComparison.Ordinal)
            ).ToArray();
            if (lines.Length != 1)
                throw ValueSchema.Error("skill", $"Expected one {key} field.");
            return lines[0][(key.Length + 1)..].Trim().Trim('"', '\'');
        }
        return new(Field("name"), Field("description"), text[(end + 5)..]);
    }
}
