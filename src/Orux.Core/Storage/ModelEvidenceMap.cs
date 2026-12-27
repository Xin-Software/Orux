namespace Orux.Core.Storage;

/// <summary>Defines storage operations for model evidence.</summary>
public abstract class ModelEvidenceMap
{
    /// <summary>Projects model evidence data from model evidence.</summary>
    public sealed class ModelEvidenceRow
    {
        /// <summary>Gets the parts.</summary>
        public string? Parts { get; init; }
        /// <summary>Gets the availability.</summary>
        public string Availability { get; init; } = null!;
    }

    /// <summary>Returns model evidence for model evidence.</summary>
    public abstract List<ModelEvidenceRow> ModelEvidence(
        string attempt,
        string direction);
    /// <summary>Inserts model evidence data for capture model evidence.</summary>
    public abstract int InsertCaptureModelEvidence(
        string attempt,
        string direction,
        string availability,
        string? body);
    /// <summary>Updates model evidence data for expire evidence.</summary>
    public abstract int UpdateExpireEvidence(string run);
}
