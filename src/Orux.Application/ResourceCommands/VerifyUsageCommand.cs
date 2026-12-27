using Orux.Core;

namespace Orux.Application.ResourceCommands;

internal sealed record VerifyUsageCommand(
    string Attempt,
    long Input,
    long Output)
    : ICommand<object>;

internal sealed class VerifyUsageHandler(IUsageStore usageStore)
    : ICommandHandler<VerifyUsageCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(VerifyUsageCommand message, CancellationToken cancellation)
    {
        string attempt = message.Attempt;
        long input = message.Input;
        long output = message.Output;
        if (usageStore.UpdateVerifyUsage(attempt, input, output) != 1)
            throw new ApiError(409, "weekly_verification_conflict");
        return Result<object>.Success(new { attempt, input, output });
    }
}
