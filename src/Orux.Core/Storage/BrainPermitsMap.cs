namespace Orux.Core.Storage;

/// <summary>Defines storage operations for brain permits.</summary>
public abstract class BrainPermitsMap
{
    /// <summary>Projects permits data from brain permits.</summary>
    public sealed class PermitsRow
    {
        /// <summary>Gets the environment.</summary>
        public string? Environment { get; init; }
        /// <summary>Gets the revision.</summary>
        public string? Revision { get; init; }
        /// <summary>Gets the expires.</summary>
        public long? Expires { get; init; }
        /// <summary>Gets the workflow.</summary>
        public string Workflow { get; init; } = null!;
        /// <summary>Gets the version.</summary>
        public string Version { get; init; } = null!;
    }

    /// <summary>Checks the recorded permission.</summary>
    public abstract List<PermitsRow> Permits(string brain, string? version, long offset);
    /// <summary>Deletes brain permits data for permit task.</summary>
    public abstract int DeletePermitTask(string brain, string workflow, string version);
    /// <summary>Inserts brain permits data for permit task.</summary>
    public abstract int InsertPermitTask(
        string brain,
        string workflow,
        string version,
        string? environment,
        string? revision,
        long? expires);
}
