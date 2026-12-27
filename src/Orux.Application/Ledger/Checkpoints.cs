using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerBlockState
{
    void ICheckpoints.Complete(string run, string visit, string body) =>
        _ = writer.Commands.Send<CompleteCommand, bool>(
            new CompleteCommand(run, visit, body)).Require();

    string? ICheckpoints.Receipt(string run, string visit) =>
        writer.Queries.Get<ReceiptQuery, string?>(new ReceiptQuery(run, visit)).Require();

    string? ICheckpoints.Read(string run) =>
        writer.Queries.Get<ReadCheckpointQuery, string?>(new ReadCheckpointQuery(run)).Require();

    void ICheckpoints.Save(string run, long expected, string body, bool observed) =>
        _ = writer.Commands.Send<SaveCommand, int>(
            new SaveCommand(run, expected, body, observed)).Require();
}
