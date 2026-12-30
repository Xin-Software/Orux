namespace Orux.Contracts;

/// <summary>Summarizes the usage and completeness of an execution record.</summary>
/// <param name="RecordRevision">The revision of the execution record.</param>
/// <param name="Incomplete">Whether the evidence is incomplete.</param>
/// <param name="Usage">The usage recorded for the execution.</param>
/// <param name="RemainingCalls">The number of calls remaining.</param>
/// <param name="ToolFailures">The number of recorded tool failures.</param>
public sealed record Evidence(
    long RecordRevision,
    bool Incomplete,
    Usage Usage,
    long RemainingCalls,
    long ToolFailures);

/// <summary>Records a note made by an identified actor.</summary>
/// <param name="Sequence">The annotation's sequence number.</param>
/// <param name="Actor">The actor that recorded the note.</param>
/// <param name="Note">The note text.</param>
public sealed record Annotation(long Sequence, string Actor, string Note);
