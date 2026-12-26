namespace Orux.Application.ExecutionCommands;

internal sealed record CompleteCommand(
    string Run,
    string Visit,
    string Body)
    : ICommand<bool>;

internal sealed class CompleteHandler(
    CheckpointStore checkpointStore,
    ExecutionTables executionTables,
    LedgerBlockState ledger)
    : ICommandHandler<CompleteCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(CompleteCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        bool inserted = checkpointStore.RecordReceipt(run, message.Visit, message.Body);
        if (inserted && executionTables.Runs.GetStateById(run) is "suspended")
            ledger.Runs.Change(run, "resuming");
        return Result<bool>.Success(inserted);
    }
}
