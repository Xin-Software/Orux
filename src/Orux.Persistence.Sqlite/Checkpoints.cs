using Orux.Application;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteBlockState
{
    void ICheckpoints.Complete(string run, string visit, string body) =>
        _ = writer.Commands.Send<CompleteCommand, bool>(
            new CompleteCommand(run, visit, body)).Value;

    string? ICheckpoints.Receipt(string run, string visit) =>
        writer.Checkpoint.Receipt(run, visit);

    string? ICheckpoints.Read(string run) => writer.Checkpoint.Read(run);

    void ICheckpoints.Save(string run, long expected, string body, bool observed) =>
        writer.Checkpoint.Save(run, expected, body, observed);
}

internal sealed record CompleteCommand(
    string Run,
    string Visit,
    string Body)
    : ICommand<bool>;

internal sealed class CompleteHandler(
    SqliteWriteContext writer,
    SqliteBlockState ledger)
    : CommandHandler<CompleteCommand, bool>
{
    /// <inheritdoc />
    protected override bool Execute(CompleteCommand message)
    {
        string run = message.Run;
        bool inserted = writer.Checkpoint.RecordReceipt(run, message.Visit, message.Body);
        if (inserted && writer.Execution.Runs.GetStateById(run) is "suspended")
            ledger.Runs.Change(run, "resuming");
        return inserted;
    }
}
