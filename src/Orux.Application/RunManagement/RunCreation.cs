using Orux.Core;

namespace Orux.Application.RunManagement;

// Both root and child commands insert a run under their existing command transaction.
internal sealed class RunCreation(IRunStore store, IRunReader reader, IRunSetup setup)
{
    internal Domain.Runs.RunCapacity Capacity => store.Capacity();

    internal Run Insert(string owner, Submission input)
    {
        Domain.Runs.Run run = Domain.Runs.Run.Admit(
            owner,
            new(
                input.Workflow,
                input.Version,
                input.Prompt,
                input.Key,
                input.Fingerprint,
                input.SessionId,
                setup.RefreshPolicy()),
            DateTimeOffset.UtcNow);
        store.Add(run);
        setup.Initialize(owner, input, run.Id);
        return reader.Get(owner, run.Id)
            ?? throw new InvalidOperationException("Missing admitted run.");
    }
}
