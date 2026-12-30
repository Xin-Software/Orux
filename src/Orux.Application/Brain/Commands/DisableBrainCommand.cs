namespace Orux.Application.Brain.Commands;

/// <summary>Requests the disable brain operation.</summary>
public sealed record DisableBrainCommand()
    : ICommand<int>;

internal sealed class DisableBrainHandler(IBrainStore brainStore)
    : ISyncCommandHandler<DisableBrainCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(DisableBrainCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(
            brainStore.Save(brainStore.RequireBrain() with { Enabled = false }));
    }
}
