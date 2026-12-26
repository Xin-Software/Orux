using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.BrainInbox;
using static Orux.Application.Ledger.LedgerToolOperations;

namespace Orux.Application.LearningCommands;

internal sealed record ForecastCommand(
    string Run,
    string? Call,
    PredictAction Command)
    : ICommand<object>;

internal sealed class ForecastHandler(
    Catalog catalog,
    ActivationReader activationReader,
    ExecutionTables executionTables,
    PromiseTables promiseTables,
    PromiseLedger ledger)
    : ICommandHandler<ForecastCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ForecastCommand message, CancellationToken cancellation)
    {
        string? call = message.Call;
        JsonElement data = message.Command.Proposal;
        BrainReceipt source =
            activationReader.Read(new ActivationQuery(message.Run)).Item;
        if (!IsOperatorEvent(source.EventId))
            throw Denied();
        string id = Fields.Key(Fields.Text(data, "id", 128));
        string? key = Fields.Text(data, "key", 128);
        if (key != null)
        {
            catalog.Secrets.Reject(Fields.Key(key));
            if (executionTables.Invocations.ReadForecast(message.Run, key) != null)
                throw new ApiError(409, "already_admitted");
        }
        BrainPromise promise = BrainPromise.Forecast(data, call, key);
        bool inserted = ledger.InsertPromise(source, id, promise);
        ledger.RecordIntention(id, promise, data, inserted);
        promiseTables.ForecastLinks.InsertForecast(id, call);
        if (promise.Intention != null || promise.DesiredOutcome != null)
            return Result<object>.Success((object)new
            {
                id,
                callId = call,
                key,
                intention = promise.Intention,
                prediction = promise.Prediction,
                desiredOutcome = promise.DesiredOutcome,
            });
        return Result<object>.Success(
            new { id, callId = call, key, prediction = promise.Prediction });
    }
}
