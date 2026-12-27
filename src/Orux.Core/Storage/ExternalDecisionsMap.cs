namespace Orux.Core.Storage;

/// <summary>Defines storage operations for external decisions.</summary>
public abstract class ExternalDecisionsMap
{
    /// <summary>Projects external decision data from external decisions.</summary>
    public sealed class ExternalDecisionRow
    {
        /// <summary>Gets the checkpoint.</summary>
        public string Checkpoint { get; init; } = null!;
        /// <summary>Gets the digest.</summary>
        public string Digest { get; init; } = null!;
        /// <summary>Gets the outcome.</summary>
        public string Outcome { get; init; } = null!;
    }

    /// <summary>Counts run.</summary>
    public abstract object? CountRun(string run);
    /// <summary>Returns external decision for external decisions.</summary>
    public abstract List<ExternalDecisionRow> ExternalDecision(
        string run,
        string key);
    /// <summary>Inserts external decisions data for external decision intent.</summary>
    public abstract int InsertExternalDecisionIntent(
        string run,
        string key,
        string checkpoint,
        string digest,
        string operation);
    /// <summary>Updates external decisions data for external decision outcome.</summary>
    public abstract int UpdateExternalDecisionOutcome(string run, string key, string outcome);
}
