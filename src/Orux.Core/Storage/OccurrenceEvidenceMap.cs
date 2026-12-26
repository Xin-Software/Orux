namespace Orux.Core.Storage;

internal abstract class OccurrenceEvidenceMap
{
    internal sealed class EvidenceValueRow
    {
        internal string? Value { get; init; }
        internal string Availability { get; init; } = null!;
        internal string ResultCase { get; init; } = null!;
    }

    internal abstract List<EvidenceValueRow> EvidenceValue(
        string occurrence,
        string direction,
        string port,
        string run);
    internal abstract int InsertWriteEvidence(
        string visit,
        string direction,
        string port,
        string availability,
        string? value,
        string resultCase,
        long? payloadId);
    internal abstract int UpdateExpireEvidence(string run);
}
