namespace Orux.Application.Runs.Commands;

internal sealed record AttemptTaskCommand(
    string Call,
    string Run,
    string Key)
    : ICommand<int>;

internal sealed class AttemptTaskHandler(IPromiseStore promiseStore)
    : ISyncCommandHandler<AttemptTaskCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(AttemptTaskCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(promiseStore.BindForecast(
            message.Run,
            message.Key,
            null,
            message.Call));
    }
}
