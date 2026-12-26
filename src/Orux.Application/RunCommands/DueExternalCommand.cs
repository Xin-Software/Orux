using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.RunCommands;

internal sealed record DueExternalCommand()
    : ICommand<(Run, string, string)?>;

internal sealed class DueExternalHandler(
    DispatchTables dispatchTables,
    ExecutionTables executionTables,
    EventIngressStore ledger)
    : ICommandHandler<DueExternalCommand, (Run, string, string)?>
{
    /// <inheritdoc />
    public Result<(Run, string, string)?> Handle(
        DueExternalCommand message,
        CancellationToken cancellation)
    {
        (Run Run, string Id, string Revision, int Polls) work =
            executionTables.Runs.DueExternal(Now()).Select(r => (
                Run: ReadRun(r),
                Id: r.ExternalId,
                Revision: r.ExternalRevision,
                Polls: r.ExternalPolls
)).SingleOrDefault();

        if (work.Run == null)
            return Result<(Run, string, string)?>.Success(null);

        if (work.Polls >= 120
            || DateTimeOffset.Parse(work.Run.CreatedAt)
                < DateTimeOffset.UtcNow.AddHours(-1))
        {
            ledger.Runs.Change(work.Run.RunId, "uncertain");
            return Result<(Run, string, string)?>.Success(null);
        }

        double delay = Math.Min(30, 1 + work.Polls) + Random.Shared.NextDouble();
        dispatchTables.External.UpdateDueExternal(
            work.Run.RunId,
            DateTimeOffset.UtcNow.AddSeconds(delay).ToString("O"));
        return Result<(Run, string, string)?>.Success((work.Run, work.Id, work.Revision));
    }
}
