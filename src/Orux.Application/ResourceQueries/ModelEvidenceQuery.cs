namespace Orux.Application.ResourceQueries;

internal sealed record ModelEvidenceQuery(
    string Owner,
    string Run,
    string Attempt,
    string Direction) : IQuery<ModelValueEvidence>;

internal sealed class ModelEvidenceHandler(
    LedgerExecutionRecords ledger) : ISyncQueryHandler<ModelEvidenceQuery, ModelValueEvidence>
{
    /// <inheritdoc />
    public Result<ModelValueEvidence> Handle(
        ModelEvidenceQuery request,
        CancellationToken cancellation) =>
        Result<ModelValueEvidence>.Success(
            ledger.HasModelEvidence(
                request.Owner,
                request.Run,
                request.Attempt,
                request.Direction));
}
