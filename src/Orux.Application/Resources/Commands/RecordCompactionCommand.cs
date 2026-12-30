using System.Text.Json;

namespace Orux.Application.Resources.Commands;

internal sealed record RecordCompactionCommand(
    string Run,
    int OmittedMessages,
    int BeforeBytes,
    int AfterBytes)
    : ICommand<int>;

internal sealed class RecordCompactionHandler(
    Catalog catalog,
    IActivityStore activities,
    IExecutionChanges changes)
    : ISyncCommandHandler<RecordCompactionCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RecordCompactionCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        int omittedMessages = message.OmittedMessages;
        int beforeBytes = message.BeforeBytes;
        int afterBytes = message.AfterBytes;
        (string Run, string Block, string Visit)? occurrence = catalog.CurrentBlock.Value;
        if (occurrence?.Run == run)
            activities.RecordCompaction(
                run,
                occurrence.Value.Visit,
                JsonSerializer.Serialize(
                    new { omittedMessages, beforeBytes, afterBytes }));
        changes.Changed(run);
        return Result<int>.Success(0);
    }
}

/// <summary>Dispatches RecordCompaction requests.</summary>
public static class RecordCompactionCommandExtensions
{
    /// <summary>Executes the RecordCompaction operation.</summary>
    public static void RecordCompaction(
        this ICommandBus commands,
        string run,
        int omittedMessages,
        int beforeBytes,
        int afterBytes) => _ = commands.Send<RecordCompactionCommand, int>(
            new RecordCompactionCommand(run, omittedMessages, beforeBytes, afterBytes)).Require();
}
