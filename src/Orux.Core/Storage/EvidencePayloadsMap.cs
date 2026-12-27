namespace Orux.Core.Storage;

/// <summary>Defines storage operations for evidence payloads.</summary>
public abstract class EvidencePayloadsMap
{
    /// <summary>Reads evidence payloads data for evidence payload.</summary>
    public abstract object? ReadEvidencePayload(string run, byte[] digest, string body);
    /// <summary>Reads evidence payloads data for evidence payload identifier.</summary>
    public abstract object? ReadEvidencePayloadId(string run, byte[] digest, string body);
}
