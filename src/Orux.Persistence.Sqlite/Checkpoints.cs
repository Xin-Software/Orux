using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class BlockCommands
{
    void ICheckpoints.Complete(string run, string visit, string body) =>
        writer.Write(
            () =>
        {
            bool inserted = writer.Checkpoint.RecordReceipt(run, visit, body);
            if (inserted && writer.Execution.Runs.GetStateById(run) is "suspended")
                Runs.Change(run, "resuming");
            return inserted;
        });

    string? ICheckpoints.Receipt(string run, string visit) =>
        writer.Checkpoint.Receipt(run, visit);

    string? ICheckpoints.Read(string run) => writer.Checkpoint.Read(run);

    void ICheckpoints.Save(string run, long expected, string body, bool observed) =>
        writer.Checkpoint.Save(run, expected, body, observed);
}
