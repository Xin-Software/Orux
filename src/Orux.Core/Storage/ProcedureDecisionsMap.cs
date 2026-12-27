namespace Orux.Core.Storage;

/// <summary>Defines storage operations for procedure decisions.</summary>
public abstract class ProcedureDecisionsMap
{
    /// <summary>Projects commit procedure data from procedure decisions.</summary>
    public sealed class CommitProcedureRow
    {
        /// <summary>Gets the run.</summary>
        public string Run { get; init; } = null!;
        /// <summary>Gets the decision.</summary>
        public string Decision { get; init; } = null!;
    }

    /// <summary>Returns commit procedure for procedure decisions.</summary>
    public abstract List<CommitProcedureRow> CommitProcedure(
        string fileId,
        string version);
    /// <summary>Gets fingerprint by run.</summary>
    public abstract object? GetFingerprintByRun(string run);
    /// <summary>Reads procedure decisions data for procedure committed.</summary>
    public abstract long? ReadProcedureCommitted(string run);
    /// <summary>Reads procedure decisions data for publishing procedure.</summary>
    public abstract long? ReadPublishingProcedure(string run);
    /// <summary>Reads procedure decisions data for stage procedure.</summary>
    public abstract object? ReadStageProcedure(
        string run,
        string fileId,
        string grant,
        string version);
    /// <summary>Inserts procedure decisions data for prepare procedure.</summary>
    public abstract int InsertPrepareProcedure(
        string run,
        string workflow,
        string grantId,
        string fingerprint,
        string decision);
    /// <summary>Updates procedure decisions data for commit procedure.</summary>
    public abstract int UpdateCommitProcedure(string run);
}
