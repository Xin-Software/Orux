namespace Orux.Application.Ledger;

internal sealed class ExecutionEvidence(
    IQueryBus queries)
{
    /// <summary>Gets captured input or output evidence for an activity visit.</summary>
    internal ValueEvidence EvidenceValue(
        string owner,
        string run,
        string occurrence,
        string direction,
        string port) =>
        queries.Get<EvidenceValueQuery, ValueEvidence>(
            new EvidenceValueQuery(owner, run, occurrence, direction, port)).Require();
}
