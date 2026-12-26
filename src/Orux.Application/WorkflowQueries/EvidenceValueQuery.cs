using Orux.Core;

namespace Orux.Application.WorkflowQueries;

internal sealed record EvidenceValueQuery(
    string Owner,
    string Run,
    string Occurrence,
    string Direction,
    string Port) : IQuery<ValueEvidence>;

internal sealed class EvidenceValueHandler(
    LedgerBlockState ledger) : IQueryHandler<EvidenceValueQuery, ValueEvidence>
{
    /// <inheritdoc />
    public Result<ValueEvidence> Handle(
        EvidenceValueQuery request,
        CancellationToken cancellation) =>
        Result<ValueEvidence>.Success(ledger.ReadEvidenceValue(
            request.Owner,
            request.Run,
            request.Occurrence,
            request.Direction,
            request.Port));
}
