using System.Text.Json;

namespace Orux.Application.Runs.Commands;

internal sealed record ObserveCommand(
    Run Run,
    string State,
    JsonElement? Result)
    : ICommand<int>;

internal sealed class ObserveHandler(
    IRunMetadataReader metadata,
    Catalog catalog,
    SessionCheckouts sessionCheckouts,
    InvocationOriginReader reader,
    ExecutionLifecycle ledger)
    : ISyncCommandHandler<ObserveCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ObserveCommand message, CancellationToken cancellation)
    {
        Run run = message.Run;
        string state = message.State;
        JsonElement? result = message.Result;
        if ((string?)metadata.GetStateById(run.RunId) != run.State)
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
            sessionCheckouts.ReleaseIfIdle(reader.Read(new(run.RunId)).Root);
        return Result<int>.Success(0);
    }
}

/// <summary>Dispatches Observe requests.</summary>
public static class ObserveCommandExtensions
{
    /// <summary>Executes the Observe command.</summary>
    public static void Observe(
        this ICommandBus commands,
        Run run,
        string state,
        JsonElement? result = null) =>
        _ = commands.Send<ObserveCommand, int>(new(run, state, result)).Require();
}
