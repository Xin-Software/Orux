namespace Orux.Core.Storage;

/// <summary>Defines storage operations for tool approvals.</summary>
public abstract class ToolApprovalsMap
{
    /// <summary>Projects tool invocation data from tool approvals.</summary>
    public sealed class ToolInvocationRow
    {
        /// <summary>Gets the run state.</summary>
        public string? RunState { get; init; }
        /// <summary>Gets the visit.</summary>
        public string? Visit { get; init; }
        /// <summary>Gets the tool.</summary>
        public string? Tool { get; init; }
        /// <summary>Gets the settled.</summary>
        public string? Settled { get; init; }
        /// <summary>Gets the child.</summary>
        public string? Child { get; init; }
        /// <summary>Gets the call key.</summary>
        public string? CallKey { get; init; }
        /// <summary>Gets the model attempt.</summary>
        public string? ModelAttempt { get; init; }
        /// <summary>Indicates whether intent applies.</summary>
        public bool Intent { get; init; }
        /// <summary>Indicates whether done applies.</summary>
        public bool Done { get; init; }
        /// <summary>Indicates whether approved applies.</summary>
        public bool Approved { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the run.</summary>
        public string Run { get; init; } = null!;
        /// <summary>Gets the status.</summary>
        public string Status { get; init; } = null!;
        /// <summary>Gets the started.</summary>
        public string Started { get; init; } = null!;
        /// <summary>Gets the evidence availability.</summary>
        public string EvidenceAvailability { get; init; } = null!;
        /// <summary>Gets the kind.</summary>
        public string Kind { get; init; } = null!;
        /// <summary>Gets the workspace.</summary>
        public string? Workspace { get; init; }
        /// <summary>Gets the exit code.</summary>
        public long? ExitCode { get; init; }
        /// <summary>Gets the error.</summary>
        public string? Error { get; init; }
        /// <summary>Gets the environment.</summary>
        public string? Environment { get; init; }
        /// <summary>Gets the access.</summary>
        public string Access { get; init; } = null!;
    }

    /// <summary>Reads tool approvals data for tool invocations.</summary>
    public abstract object? ReadToolInvocations(string run, string after);
    /// <summary>Returns tool invocations for tool approvals.</summary>
    public abstract List<ToolInvocationRow> ToolInvocations(
        string run,
        string? after,
        string? start,
        int pageLimit);
    /// <summary>Inserts tool approvals data for stage tool approval.</summary>
    public abstract int InsertStageToolApproval(string visit, string digest);
    /// <summary>Updates tool approvals data for consume tool approval.</summary>
    public abstract int UpdateConsumeToolApproval(
        string call,
        string digest,
        string id,
        string run,
        string expires,
        string visit);
}
