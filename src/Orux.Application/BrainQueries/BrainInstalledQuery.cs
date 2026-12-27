namespace Orux.Application.BrainQueries;

/// <summary>Requests brain installed data.</summary>
public sealed record BrainInstalledQuery()
    : IQuery<bool>;

internal sealed class BrainInstalledHandler(
    IBrainReader brainReader,
    ILedgerReader ledgerReader)
    : IQueryHandler<BrainInstalledQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(BrainInstalledQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<bool>.Success(brainReader.Config() != null);
    }
}
