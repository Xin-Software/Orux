using System.Text.Json;
using Orux.Core;

namespace Orux.Application.ResourceCommands;

internal sealed record RecordCompactionCommand(
    string Run,
    int OmittedMessages,
    int BeforeBytes,
    int AfterBytes)
    : ICommand<int>;

internal sealed class RecordCompactionHandler(
    Catalog catalog,
    ExecutionTables executionTables,
    LedgerStorage writer)
    : ICommandHandler<RecordCompactionCommand, int>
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
            executionTables.ActivityOccurrences.UpdateRecordCompaction(
                run,
                occurrence.Value.Visit,
                JsonSerializer.Serialize(
                    new { omittedMessages, beforeBytes, afterBytes }));
        writer.Changed(run);
        return Result<int>.Success(0);
    }
}
