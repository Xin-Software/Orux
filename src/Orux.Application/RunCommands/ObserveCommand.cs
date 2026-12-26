using System.Text.Json;
using Orux.Core;

namespace Orux.Application.RunCommands;

internal sealed record ObserveCommand(
    Run Run,
    string State,
    JsonElement? Result)
    : ICommand<int>;

internal sealed class ObserveHandler(
    ExecutionTables executionTables,
    Catalog catalog,
    LedgerToolOperations tools,
    WorkflowCalls calls,
    ExecutionLifecycle ledger)
    : ICommandHandler<ObserveCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ObserveCommand message, CancellationToken cancellation)
    {
        Run run = message.Run;
        string state = message.State;
        JsonElement? result = message.Result;
        if ((string?)executionTables.Runs.GetStateById(run.RunId) != run.State)
            return Result<int>.Success(0);
        if (state == "completed")
            (state, result) = ledger.CompleteRun(run, result);
        string? json = result is { } value
            ? JsonSerializer.Serialize(catalog.Secrets.Redact(value)) : null;
        ledger.Change(run.RunId, state, json);
        if (state is "uncertain" or "failed" or "interrupted")
            ledger.CloseInteraction(run.RunId, "invalidated");
        // Manual reconciliation has no dispatcher to release the checkout.
        if (run.State is "uncertain" or "interrupted")
            tools.ReleaseIfIdle(calls.TraceParent(run.RunId).Root);
        return Result<int>.Success(0);
    }
}
