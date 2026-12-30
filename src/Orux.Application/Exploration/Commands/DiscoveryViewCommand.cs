namespace Orux.Application.Exploration.Commands;

/// <summary>Records learning evidence and returns discovery view data.</summary>
public sealed record DiscoveryViewCommand(BrainReceipt Item) : ICommand<object>;

internal sealed class DiscoveryViewHandler(
    DiscoveryEvidence discoveryEvidence,
    ReflectionEvidence evidence)
    : ISyncCommandHandler<DiscoveryViewCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(DiscoveryViewCommand request, CancellationToken cancellation) =>
        Result<object>.Success(discoveryEvidence.DiscoveryView(request.Item, evidence));
}
