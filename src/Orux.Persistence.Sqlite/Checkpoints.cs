using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore : ICheckpoints
{
    void ICheckpoints.Complete(string run, string visit, string body) =>
        writer.Write(
            () =>
        {
            bool inserted = writer.Checkpoint.RecordReceipt(run, visit, body);
            if (inserted && writer.Execution.Runs.GetStateById(run) is "suspended")
                Change(run, "resuming");
            return inserted;
        });

    string? ICheckpoints.Receipt(string run, string visit) =>
        writer.Checkpoint.Receipt(run, visit);

    string? ICheckpoints.Read(string run) => writer.Checkpoint.Read(run);

    void ICheckpoints.Save(string run, long expected, string body, bool observed) =>
        writer.Checkpoint.Save(run, expected, body, observed);
}
