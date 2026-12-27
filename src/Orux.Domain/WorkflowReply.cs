namespace Orux.Domain;

/// <summary>Only the original visit can repeat a terminal reply, with the same outcome.</summary>
public sealed record WorkflowReply(string Run, string Visit, string? Outcome)
{
    /// <summary>Checks both the sender and the outcome before accepting a retry.</summary>
    public void ValidateReplay(WorkflowReply prior)
    {
        if (Run != prior.Run || Visit != prior.Visit)
            throw new InvalidDataException("competing_replies");
        if (Outcome != prior.Outcome)
            throw new InvalidDataException("terminal_outcome_conflict");
    }
}
