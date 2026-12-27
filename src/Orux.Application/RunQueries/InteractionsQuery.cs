using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record InteractionsQuery(
    string Owner,
    string? Id,
    string? Run)
    : IQuery<List<Decision>>;

internal sealed class InteractionsHandler(
    ILedgerReader ledgerReader,
    LedgerBlockState Blocks)
    : IQueryHandler<InteractionsQuery, List<Decision>>
{
    /// <inheritdoc />
    public Result<List<Decision>> Handle(InteractionsQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<List<Decision>>.Success(Blocks.Questions(
                message.Owner,
                message.Id,
                message.Run).OrderByDescending(
                    i => i.State == "pending").ThenBy(
                        i => i.CreatedAt).ToList());
    }
}
