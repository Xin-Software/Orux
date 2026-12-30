namespace Orux.Application.Resources.Commands;

internal sealed record SetReasonCommand(string Run, string Reason)
    : ICommand<int>;

internal sealed class SetReasonHandler(
    IRunMetadataStore metadata,
    IExecutionChanges changes)
    : ISyncCommandHandler<SetReasonCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(SetReasonCommand message, CancellationToken cancellation)
    {
        int inserted = metadata.TrySetReason(message.Run, message.Reason);
        if (inserted != 0)
            changes.Changed(message.Run);
        return Result<int>.Success(inserted);
    }
}

/// <summary>Dispatches SetReason requests.</summary>
public static class SetReasonCommandExtensions
{
    /// <summary>Executes the SetReason operation.</summary>
    public static void SetReason(
        this ICommandBus commands,
        string run,
        string reason) =>
        _ = commands.Send<SetReasonCommand, int>(
            new SetReasonCommand(run, reason)).Require();
}
