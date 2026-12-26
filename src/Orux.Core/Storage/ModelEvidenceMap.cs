namespace Orux.Core.Storage;

internal abstract class ModelEvidenceMap
{
    internal sealed class ModelEvidenceRow
    {
        internal string? Parts { get; init; }
        internal string Availability { get; init; } = null!;
    }

    internal abstract List<ModelEvidenceRow> ModelEvidence(
        string attempt,
        string direction);
    internal abstract int InsertCaptureModelEvidence(
        string attempt,
        string direction,
        string availability,
        string? body);
    internal abstract int UpdateExpireEvidence(string run);
}
