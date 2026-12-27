using Orux.Core;
using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.RunQueries;

/// <summary>Requests activation data.</summary>
public sealed record ActivationQuery(string Run)
    : IQuery<(BrainReceipt Item, BrainSettings Settings, bool External)>;

internal sealed class ActivationHandler(
    ActivationReader reader)
    : ISyncQueryHandler<ActivationQuery,
        (BrainReceipt Item, BrainSettings Settings, bool External)>
{
    /// <inheritdoc />
    public Result<(BrainReceipt Item, BrainSettings Settings, bool External)> Handle(
        ActivationQuery query,
        CancellationToken cancellation) =>
        Result<(BrainReceipt Item, BrainSettings Settings, bool External)>.Success(
            reader.Read(query));
}

internal sealed class ActivationReader(IBrainReader brainReader,
    ILedgerReader ledgerReader)
{
    internal (BrainReceipt Item, BrainSettings Settings, bool External) Read(
        ActivationQuery message)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
        {
            BrainReceipt item =
                brainReader.Activation(run)
                    .SingleOrDefault()
                        ?? throw new ApiError(403, "activation_required");
            return (item, brainReader.RequireBrain().Settings, EventGrant(item.EventId) != null);
        }
    }
}
