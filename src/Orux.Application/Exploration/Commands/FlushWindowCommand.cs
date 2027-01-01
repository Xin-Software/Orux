using static Orux.Application.Exploration.DiscoveryEvents;

namespace Orux.Application.Exploration.Commands;

internal sealed record FlushWindowCommand : ICommand<bool>;

internal sealed class FlushWindowHandler(
    DiscoveryQueue queue,
    IBrainReader brain,
    IDiscoveryReader reader)
    : ISyncCommandHandler<FlushWindowCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(FlushWindowCommand message, CancellationToken cancellation)
    {
        int size = ExperienceWindows.Frequency;
        if (size == 0 || Interval <= 0 || queue.AgentIntake())
            return Result<bool>.Success(false);
        if (brain.RequireBrain().Settings is not { HistoryLimit: > 0, RecallLimit: > 0 }
            || !reader.WindowDue(DiscoveryTime - Interval))
            return Result<bool>.Success(false);
        queue.SealWindow(size, partial: true);
        return Result<bool>.Success(true);
    }
}
