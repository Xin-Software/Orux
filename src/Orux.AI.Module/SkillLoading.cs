using System.Text.Json;
using Elsa.Workflows;
using Microsoft.Extensions.AI;
using Orux.Core;

namespace Orux.AI;

internal static class SkillLoading
{
    internal const string ToolName = "read_skill";

    internal static void Inherit(
        ActivityExecutionContext context,
        WorkflowRow row,
        List<SkillDefinition> assigned,
        Dictionary<string, string> files
    )
    {
        var paths = new Dictionary<string, string>();
        foreach ((string path, string content) in files)
        {
            SkillDefinition skill = LoadSkill.Parse(content);
            if (row.Skills?.Contains(skill.Name) == true)
                continue;
            if (row.SkillLoading != "alwaysInclude" && !paths.TryAdd(skill.Name, path))
                throw ValueSchema.Error(
                    "skills",
                    "Supply unique names and nonempty skill fields."
                );
            assigned.Add(skill);
        }
        context.SetProperty("skillPaths", JsonSerializer.Serialize(paths));
    }

    internal static SkillDefinition[] FromContext(JsonElement context) =>
        context.TryGetProperty("skills", out JsonElement skills)
            ? skills.Deserialize<SkillDefinition[]>(WorkflowDesign.Json)!
            : [];

    internal static SkillDefinition[] Prepare(
        WorkflowRow row,
        List<ChatMessage> messages,
        SkillDefinition[] skills
    )
    {
        Validate(skills, row.Kind == "Managed Agent" && row.SkillLoading != "alwaysInclude");
        if (row.Kind is "Custom Agent" or "Managed Agent" && row.SkillLoading != "alwaysInclude")
            return skills;
        messages.InsertRange(
            0,
            skills.Select(s => new ChatMessage(ChatRole.System, s.Instructions))
        );
        return [];
    }

    internal static void Validate(SkillDefinition[] skills, bool headers = false)
    {
        if (skills.Length > 64 || skills.Select(s => s.Name).Distinct().Count() != skills.Length
            || skills.Any(
                s => string.IsNullOrWhiteSpace(s.Name)
                    || string.IsNullOrWhiteSpace(s.Description)
                    || (!headers && string.IsNullOrWhiteSpace(s.Instructions))
            )
            || skills.Any(s => s.Name.Length > 64 || s.Description.Length > 1024))
            throw ValueSchema.Error("skills", "Supply unique names and nonempty skill fields.");
    }

    internal static string Read(SkillDefinition[] skills, string? name) =>
        skills.SingleOrDefault(s => s.Name == name)?.Instructions
            ?? throw ValueSchema.Error("name", "Choose an available skill.");

    internal static void AddTool(
        List<AITool> tools,
        SkillDefinition[] available,
        ActivityExecutionContext? context = null
    )
    {
        if (available.Length == 0)
            return;
        if (tools.Any(t => t.Name == ToolName))
            throw ValueSchema.Error("tools", "The skill reader already uses read_skill.");
        string list = string.Join("\n", available.Select(s => s.Name + ": " + s.Description));
        async Task<string> ReadSkill(string name)
        {
            if (context?.GetProperty<string>("skillPaths") is { } source
                && JsonSerializer.Deserialize<Dictionary<string, string>>(source)!
                    .TryGetValue(name, out string? path))
            {
                Dictionary<string, string> files = await LoadText.ReadFiles(
                    context,
                    JsonSerializer.Serialize(path)
                );
                if (!files.TryGetValue(path, out string? content))
                    throw ValueSchema.Error("name", "The requested skill changed.");
                SkillDefinition skill = LoadSkill.Parse(content);
                if (skill.Name != name)
                    throw ValueSchema.Error("name", "The requested skill changed.");
                return skill.Instructions;
            }
            return Read(available, name);
        }
        tools.Add(
            AIFunctionFactory.Create(
                ReadSkill,
                ToolName,
                "Read the instructions for a skill by name. Available skills:\n" + list
            )
        );
    }
}
