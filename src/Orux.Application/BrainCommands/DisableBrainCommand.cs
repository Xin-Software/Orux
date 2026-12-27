namespace Orux.Application.BrainCommands;

/// <summary>Requests the disable brain operation.</summary>
public sealed record DisableBrainCommand()
    : ICommand<int>;

internal sealed class DisableBrainHandler(BrainStore brainStore)
    : ICommandHandler<DisableBrainCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(DisableBrainCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(
            brainStore.StoreBrain(brainStore.RequireBrain() with { Enabled = false }));
    }
}
