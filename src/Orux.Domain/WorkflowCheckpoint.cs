namespace Orux.Domain;

/// <summary>Identifies the checkpoint that a workflow can replace atomically.</summary>
public sealed record WorkflowCheckpoint(string Run, long Expected, string Body)
{
    /// <summary>Only the first checkpoint can create the state for a run.</summary>
    public bool IsInitial => Expected == 0;
}
