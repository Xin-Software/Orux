using static Orux.Application.Ledger.PersonalLearning;
using Orux.Core;

namespace Orux.Application.MemoryQueries;

/// <summary>Requests pending discoveries data.</summary>
public sealed record PendingDiscoveriesQuery(BrainReceipt Item)
    : IQuery<object>;

internal sealed class PendingDiscoveriesHandler(
    ActivationReader activationReader,
    IDocumentReader documentReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<PendingDiscoveriesQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(PendingDiscoveriesQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        lock (ledgerReader.Sync)
        {
            (_, BrainSettings settings, bool external) = activationReader.Read(
                new ActivationQuery(item.RunId!));
            if (external)
                throw new ApiError(403, "forbidden");
            return Result<object>.Success(documentReader.PendingDiscoveries(
                       FindingType,
                       Math.Min(4, settings.RecallLimit)).Select(r => new
                       {
                           id = r.Id,
                           revision = r.Revision,
                           scope = r.Content,
                       }).ToList());
        }
    }
}
