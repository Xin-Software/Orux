using System.Text.Json;

namespace Orux.Application.Workflows;

/// <summary>Loads matching files from the session directory.</summary>
/// <param name="Separator">Text between files when loading text.</param>
public sealed record FileSourceSettings(string? Separator = null)
{
    internal string? Validate(string kind)
    {
        if (kind is not ("Load Text" or "Load Skill"))
            return "File input requires Load Text or Load Skill.";
        if (Separator != null && (kind != "Load Text" || Separator.Length > 256))
            return "Load Text separators must fit within 256 characters.";
        return null;
    }
}

/// <summary>Selects the body outcome that supplies the next iteration.</summary>
public sealed record LoopSettings(string RepeatOutcome)
{
    internal bool Accepts(CallableWorkflow body)
    {
        if (body.Outcomes is not { Length: >= 2 } outcomes)
            return false;
        WorkflowOutcome? repeat = outcomes.SingleOrDefault(o => o.Id == RepeatOutcome);
        return repeat != null && ValueSchema.Compile(repeat.Schema).AssignableTo(
            ValueSchema.Compile(JsonSerializer.SerializeToElement(body.Input.Schema())));
    }
}
