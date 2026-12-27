namespace Orux.Core.Storage;

/// <summary>Defines storage operations for occurrence evidence.</summary>
public abstract class OccurrenceEvidenceMap
{
    /// <summary>Projects evidence value data from occurrence evidence.</summary>
    public sealed class EvidenceValueRow
    {
        /// <summary>Gets the value.</summary>
        public string? Value { get; init; }
        /// <summary>Gets the availability.</summary>
        public string Availability { get; init; } = null!;
        /// <summary>Gets the result case.</summary>
        public string ResultCase { get; init; } = null!;
    }

    /// <summary>Returns evidence value for occurrence evidence.</summary>
    public abstract List<EvidenceValueRow> EvidenceValue(
        string occurrence,
        string direction,
        string port,
        string run);
    /// <summary>Inserts occurrence evidence data for write evidence.</summary>
    public abstract int InsertWriteEvidence(
        string visit,
        string direction,
        string port,
        string availability,
        string? value,
        string resultCase,
        long? payloadId);
    /// <summary>Updates occurrence evidence data for expire evidence.</summary>
    public abstract int UpdateExpireEvidence(string run);
}
