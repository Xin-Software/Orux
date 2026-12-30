using Orux.Core;

namespace Orux.Application.WorkflowExecution;

internal sealed partial class BlockState
{
    void ICheckpoints.Complete(string run, string visit, string body) =>
        _ = commands.Send<CompleteCommand, bool>(
            new CompleteCommand(run, visit, body)).Require();

    string? ICheckpoints.Receipt(string run, string visit) =>
        queries.Get<ReceiptQuery, string?>(new ReceiptQuery(run, visit)).Require();

    string? ICheckpoints.Read(string run) =>
        queries.Get<ReadCheckpointQuery, string?>(new ReadCheckpointQuery(run)).Require();

    void ICheckpoints.Save(string run, long expected, string body, bool observed) =>
        _ = commands.Send<SaveCommand, int>(
            new SaveCommand(run, expected, body, observed)).Require();
}
