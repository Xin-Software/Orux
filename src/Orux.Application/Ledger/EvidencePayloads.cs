using System.Security.Cryptography;
using System.Text;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerExecutionRecords
{
    private const int SharedEvidenceBytes = 1024;

    // Only captured, redacted bodies enter this lookup. The digest narrows the search.
    internal long? EvidencePayload(string visit, string? body)
    {
        if (body == null || Encoding.UTF8.GetByteCount(body) < SharedEvidenceBytes)
            return null;
        string run =
            writer.Execution.ActivityOccurrences.GetRunByVisit(visit) as string
                ?? throw new InvalidDataException("Unknown evidence visit.");
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(body));
        if (writer.Execution.EvidencePayloads.ReadEvidencePayloadId(run, digest, body) is long id)
            return id;
        return (long)writer.Execution.EvidencePayloads.ReadEvidencePayload(run, digest, body)!;
    }
}
