namespace Orux.Core.Storage;

internal abstract class ProcedureDecisionsMap
{
    internal sealed class CommitProcedureRow
    {
        internal string Run { get; init; } = null!;
        internal string Decision { get; init; } = null!;
    }

    internal abstract List<CommitProcedureRow> CommitProcedure(
        string fileId,
        string version);
    internal abstract object? GetFingerprintByRun(string run);
    internal abstract long? ReadProcedureCommitted(string run);
    internal abstract long? ReadPublishingProcedure(string run);
    internal abstract object? ReadStageProcedure(
        string run,
        string fileId,
        string grant,
        string version);
    internal abstract int InsertPrepareProcedure(
        string run,
        string workflow,
        string grantId,
        string fingerprint,
        string decision);
    internal abstract int UpdateCommitProcedure(string run);
}
