namespace Orux.Domain;

/// <summary>Maintains a stable objective across task updates.</summary>
public sealed record TrackedTask(string Id, string? Objective)
{
    /// <summary>Checks the state and bounds on a task estimate.</summary>
    public static bool Valid(string? state, long? tokens, long? minutes, int length) =>
        state is "open" or "completed" or "abandoned" && tokens is not < 0
            && minutes is not < 0 && length <= 1536;

    /// <summary>Requires an initial objective and prevents subsequent replacement.</summary>
    public string? CheckObjective(string? proposed)
    {
        if (Objective == null && string.IsNullOrWhiteSpace(proposed))
            return "objective_required";
        return Objective != null && proposed != null && proposed != Objective
            ? "objective_conflict" : null;
    }
}
