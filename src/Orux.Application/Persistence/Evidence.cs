namespace Orux.Application.Persistence;

/// <summary>Reads evidence projections.</summary>
public interface IEvidenceReader
{
    /// <summary>Returns evidence value for occurrence evidence.</summary>
    List<EvidenceValueProjection> EvidenceValue(
        string occurrence,
        string direction,
        string port,
        string run);
}

/// <summary>Persists evidence changes in the command transaction.</summary>
public interface IEvidenceStore : IEvidenceReader
{
    /// <summary>Write evidence.</summary>
    int WriteEvidence(
        string visit,
        string direction,
        string port,
        string availability,
        string? value,
        string resultCase,
        long? payloadId);
    /// <summary>Expire evidence.</summary>
    void ExpireEvidence(string run);
    /// <summary>Reuses an identical payload within one run or persists it once.</summary>
    long StoreEvidence(string run, byte[] digest, string body);
}
