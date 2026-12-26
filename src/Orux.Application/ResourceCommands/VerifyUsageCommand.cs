using Orux.Core;

namespace Orux.Application.ResourceCommands;

internal sealed record VerifyUsageCommand(
    string Attempt,
    long Input,
    long Output)
    : ICommand<object>;

internal sealed class VerifyUsageHandler(UsageTables usageTables)
    : ICommandHandler<VerifyUsageCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(VerifyUsageCommand message, CancellationToken cancellation)
    {
        string attempt = message.Attempt;
        long input = message.Input;
        long output = message.Output;
        if (usageTables.WeeklyCharges.UpdateVerifyUsage(attempt, input, output) != 1)
            throw new ApiError(409, "weekly_verification_conflict");
        return Result<object>.Success(new { attempt, input, output });
    }
}
