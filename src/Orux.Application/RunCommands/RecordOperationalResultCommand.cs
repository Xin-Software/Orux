using System.Text.Json;
using Orux.Core;

namespace Orux.Application.RunCommands;

internal sealed record RecordOperationalResultCommand(
    string Run,
    string Visit,
    UnsuccessfulCase ResultCase,
    bool Produced,
    OperationalOrigin Origin)
    : ICommand<int>;

internal sealed class RecordOperationalResultHandler(
    Catalog Catalog,
    IExecutionStore executionStore,
    LedgerStorage writer)
    : ICommandHandler<RecordOperationalResultCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(
        RecordOperationalResultCommand message,
        CancellationToken cancellation)
    {
        string kind = message.ResultCase switch
        {
            UnsuccessfulCase.Failure => "failure",
            UnsuccessfulCase.Cancelled => "cancelled",
            _ => throw new ArgumentOutOfRangeException(nameof(message.ResultCase))
        };
        string payload = JsonSerializer.Serialize(
            Catalog.Secrets.Redact(
                JsonSerializer.SerializeToElement(
                    new OriginObservation(message.Origin),
                    JsonSerializerOptions.Web)),
            JsonSerializerOptions.Web);
        int changed = executionStore.UpdateRecordOperationalResult(
                      message.Run,
                      message.Visit,
                      kind,
                      message.Produced ? "produced" : "propagated",
                      payload);
        if (changed > 0)
            writer.Changed(message.Run);
        return Result<int>.Success(changed);
    }
}
