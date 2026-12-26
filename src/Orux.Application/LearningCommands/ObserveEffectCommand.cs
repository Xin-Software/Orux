using Orux.Core;

namespace Orux.Application.LearningCommands;

internal sealed record ObserveEffectCommand(
    ShellCaller Caller,
    ReportEffect Report)
    : ICommand<object>;

internal sealed class ObserveEffectHandler(PromiseTables promiseTables)
    : ICommandHandler<ObserveEffectCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ObserveEffectCommand message, CancellationToken cancellation)
    {
        (string run, string call) = message.Caller;
        (string id, long code) = message.Report;
        if (code is < 0 or > 255
            || promiseTables.ForecastLinks.UpdateObserveEffect(id, call, run, code) != 1)
            throw new ApiError(409, "invalid_effect_report");
        return Result<object>.Success(new { id, callId = call, exitCode = code });
    }
}
