namespace Orux.Core.Storage;

/// <summary>Defines storage operations for brain origins.</summary>
public abstract class BrainOriginsMap
{
    /// <summary>Projects brain resources data from brain origins.</summary>
    public sealed class BrainResourcesRow
    {
        /// <summary>Gets the environment.</summary>
        public string? Environment { get; init; }
        /// <summary>Gets the revision.</summary>
        public string? Revision { get; init; }
        /// <summary>Gets the parent.</summary>
        public string? Parent { get; init; }
        /// <summary>Gets the item.</summary>
        public string? Item { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the workflow.</summary>
        public string Workflow { get; init; } = null!;
        /// <summary>Gets the version.</summary>
        public string Version { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
        /// <summary>Gets the created.</summary>
        public string Created { get; init; } = null!;
        /// <summary>Gets the updated.</summary>
        public string Updated { get; init; } = null!;
        /// <summary>Gets the run.</summary>
        public string Run { get; init; } = null!;
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
        /// <summary>Gets the layer.</summary>
        public string Layer { get; init; } = null!;
    }

    /// <summary>Projects find initiator data from brain origins.</summary>
    public sealed class FindInitiatorRow
    {
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
        /// <summary>Gets the run.</summary>
        public string Run { get; init; } = null!;
    }

    /// <summary>Returns brain resources for brain origins.</summary>
    public abstract List<BrainResourcesRow> BrainResources(
        string? eventArg,
        string? item,
        string? id,
        string? layer,
        string? cursor);
    /// <summary>Finds initiator.</summary>
    public abstract List<FindInitiatorRow> FindInitiator(string run);
    /// <summary>Requests the read begin operation.</summary>
    public abstract long? ReadBeginCommand(string run, string digest);
    /// <summary>Reads brain origins data for budget progress.</summary>
    public abstract object? ReadBudgetProgress(string eventId, string? runId);
    /// <summary>Inserts brain origins data for attach activation.</summary>
    public abstract int InsertAttachActivation(string run, string? eventArg);
    /// <summary>Reads brain origins data for admit operating.</summary>
    public abstract string? ReadAdmitOperating(string root);
    /// <summary>Gets decision by run.</summary>
    public abstract string? GetDecisionByRun(string? runId);
    /// <summary>Reads brain origins data for reject brain event.</summary>
    public abstract long? ReadRejectBrainEvent(string id);
    /// <summary>Deletes brain origins data for commit disposition.</summary>
    public abstract void DeleteCommitDisposition(string runId);
    /// <summary>Inserts brain origins data for save decision.</summary>
    public abstract int InsertSaveDecision(string eventId, string? runId, string decision);
}
