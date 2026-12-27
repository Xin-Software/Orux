namespace Orux.Application.ExecutionCommands;

internal sealed record CompleteCommand(
    string Run,
    string Visit,
    string Body)
    : ICommand<bool>;

internal sealed class CompleteHandler(
    ICheckpointStore checkpointStore,
    IExecutionStore executionStore,
    LedgerBlockState ledger)
    : ICommandHandler<CompleteCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(CompleteCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        bool inserted = checkpointStore.InsertReceipt(run, message.Visit, message.Body) == 1;
        if (inserted && executionStore.GetStateById(run) is "suspended")
            ledger.Runs.Change(run, "resuming");
        return Result<bool>.Success(inserted);
    }
}
