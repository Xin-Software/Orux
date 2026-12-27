namespace Orux.Core.Storage;

/// <summary>Defines storage operations for local calls.</summary>
public abstract class LocalCallsMap
{
    /// <summary>Projects tool evidence data from local calls.</summary>
    public sealed class ToolEvidenceRow
    {
        /// <summary>Gets the result.</summary>
        public string? Result { get; init; }
        /// <summary>Gets the evidence availability.</summary>
        public string EvidenceAvailability { get; init; } = null!;
    }

    /// <summary>Projects recent commands data from local calls.</summary>
    public sealed class RecentCommandsRow
    {
        /// <summary>Gets the settled.</summary>
        public string? Settled { get; init; }
        /// <summary>Gets the exit code.</summary>
        public int? ExitCode { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the status.</summary>
        public string Status { get; init; } = null!;
        /// <summary>Gets the started.</summary>
        public string Started { get; init; } = null!;
    }

    /// <summary>Projects transcript data from local calls.</summary>
    public sealed class TranscriptRow
    {
        /// <summary>Gets the result.</summary>
        public string? Result { get; init; }
        /// <summary>Gets the reason.</summary>
        public string? Reason { get; init; }
        /// <summary>Gets the revision.</summary>
        public long? Revision { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the prompt.</summary>
        public string Prompt { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
        /// <summary>Gets the tools.</summary>
        public string Tools { get; init; } = null!;
        /// <summary>Indicates whether omitted applies.</summary>
        public bool Omitted { get; init; }
        /// <summary>Gets the invocations.</summary>
        public string Invocations { get; init; } = null!;
    }

    /// <summary>Reads local calls data for direct usage.</summary>
    public abstract object? ReadDirectUsage(string run);
    /// <summary>Reads local calls data for execution pressure.</summary>
    public abstract object? ReadExecutionPressure(string run);
    /// <summary>Requests the read has operation.</summary>
    public abstract long? ReadHasCommand(string? runId, bool failedOnly);
    /// <summary>Reads local calls data for operation uncertain.</summary>
    public abstract long? ReadOperationUncertain(string run, string visit);
    /// <summary>Reads local calls data for request.</summary>
    public abstract long? ReadRequest(string run, string call, string sessionId);
    /// <summary>Reads local calls data for settle process.</summary>
    public abstract long? ReadSettleProcess(string run, string call);
    /// <summary>Reads local calls data for snapshot.</summary>
    public abstract object? ReadSnapshot(string run);
    /// <summary>Returns recent commands for local calls.</summary>
    public abstract List<RecentCommandsRow> RecentCommands(string run);
    /// <summary>Returns tool evidence for local calls.</summary>
    public abstract List<ToolEvidenceRow> ToolEvidence(string run, string invocation);
    /// <summary>Returns transcript for local calls.</summary>
    public abstract List<TranscriptRow> Transcript(string id, string owner, string? shell);
    /// <summary>Inserts local calls data for admit local call.</summary>
    public abstract int InsertAdmitLocalCall(
        string id,
        string run,
        string? visit,
        string? tool,
        string started);
    /// <summary>Updates local calls data for dispatch local call.</summary>
    public abstract int UpdateDispatchLocalCall(string run, string call);
    /// <summary>Updates local calls data for end local call.</summary>
    public abstract int UpdateEndLocalCall(
        string run,
        string call,
        bool completed,
        string now,
        string? body,
        string availability);
    /// <summary>Updates local calls data for expire evidence.</summary>
    public abstract int UpdateExpireEvidence(string run);
    /// <summary>Updates local calls data for invoke service name.</summary>
    public abstract int UpdateInvokeServiceName(string call, string settled);
    /// <summary>Requests the insert begin operation.</summary>
    public abstract void InsertBeginCommand(string call, string digest);
}
