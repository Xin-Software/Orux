namespace Orux.Application.Resources.Commands;

internal sealed record RefreshStimuliCommand(bool Hold)
    : ICommand<int>;

internal sealed class RefreshStimuliHandler(IBrainStore brainStore)
    : ISyncCommandHandler<RefreshStimuliCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RefreshStimuliCommand message, CancellationToken cancellation)
    {
        bool hold = message.Hold;
        return Result<int>.Success(brainStore.RefreshStimuli(hold));
    }
}
