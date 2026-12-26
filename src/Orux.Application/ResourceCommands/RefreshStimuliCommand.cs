namespace Orux.Application.ResourceCommands;

internal sealed record RefreshStimuliCommand(bool Hold)
    : ICommand<int>;

internal sealed class RefreshStimuliHandler(BrainTables brainTables)
    : ICommandHandler<RefreshStimuliCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RefreshStimuliCommand message, CancellationToken cancellation)
    {
        bool hold = message.Hold;
        return Result<int>.Success(brainTables.BrainInbox.UpdateRefreshStimuli(hold));
    }
}
