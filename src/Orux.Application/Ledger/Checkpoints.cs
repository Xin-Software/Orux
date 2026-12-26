using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerBlockState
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
