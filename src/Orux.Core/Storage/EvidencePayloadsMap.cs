namespace Orux.Core.Storage;

internal abstract class EvidencePayloadsMap
{
    internal abstract object? ReadEvidencePayload(string run, byte[] digest, string body);
    internal abstract object? ReadEvidencePayloadId(string run, byte[] digest, string body);
}
