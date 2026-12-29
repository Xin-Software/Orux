namespace Orux.Application.DiscoveryCommands;

/// <summary>Records learning evidence and returns discovery view data.</summary>
public sealed record DiscoveryViewCommand(BrainReceipt Item) : ICommand<object>;

internal sealed class DiscoveryViewHandler(
    DiscoveryCycle ledger,
    ReflectionEvidence evidence)
    : ISyncCommandHandler<DiscoveryViewCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(DiscoveryViewCommand request, CancellationToken cancellation) =>
        Result<object>.Success(ledger.DiscoveryView(request.Item, evidence));
}
