namespace Orux.Domain;

/// <summary>Describes an eligible exchange or the incoming operator request.</summary>
public sealed record ContextMarker(long Received, string? Focus, string? TaskId, string? State);

/// <summary>Identifies the start of the active conversation segment.</summary>
public sealed record ContextBoundary(int Start, string? Reason)
{
    /// <summary>Finds the latest transition without interpreting message content.</summary>
    public static ContextBoundary Latest(IReadOnlyList<ContextMarker> timeline)
    {
        string? task = null;
        string? focus = null;
        ContextBoundary boundary = new(0, null);
        for (int index = 0; index < timeline.Count; index++)
        {
            ContextMarker next = timeline[index];
            if (index > 0 && Transition(timeline[index - 1], next, task, focus) is { } reason)
            {
                boundary = new(index, reason);
                task = null;
                focus = null;
            }
            focus = next.Focus ?? focus;
            task = next.TaskId ?? task;
        }
        return boundary;
    }

    private static string? Transition(
        ContextMarker previous,
        ContextMarker next,
        string? task,
        string? focus)
    {
        if (previous.State is "completed" or "abandoned")
            return previous.State;
        if (focus != null && next.Focus != null && focus != next.Focus)
            return "subject";
        if (task != null && next.TaskId != null && task != next.TaskId)
            return "objective";
        if (next.Received - previous.Received >= 1800)
            return "pause";
        return null;
    }
}
