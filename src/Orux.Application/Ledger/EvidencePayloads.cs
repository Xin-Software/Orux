using System.Security.Cryptography;
using System.Text;

namespace Orux.Application.Ledger;

public sealed partial class LedgerExecutionRecords
{
    private const int SharedEvidenceBytes = 1024;

    // Only captured, redacted bodies enter this lookup. The digest narrows the search.
    internal long? EvidencePayload(string visit, string? body)
    {
        if (body == null || Encoding.UTF8.GetByteCount(body) < SharedEvidenceBytes)
            return null;
        string run =
            writer.Execution.GetRunByVisit(visit)
                ?? throw new InvalidDataException("Unknown evidence visit.");
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(body));
        return writer.Execution.StoreEvidence(run, digest, body);
    }
}
