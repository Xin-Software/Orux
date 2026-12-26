using Orux.Core;

namespace Orux.Persistence.Sqlite;

/// <summary>Persists workflow runs and their execution state in SQLite.</summary>
internal sealed partial class RunCommands
{
    /// <summary>Returns the remaining execution time under the root run's age limit.</summary>
    public TimeSpan RemainingAge(Run run) =>
        services.ExecutionRecovery.RemainingAge(run);

    /// <summary>Checks whether the run is in the cancelling state.</summary>
    public bool IsCancelling(string run) =>
        services.ExecutionRecovery.IsCancelling(run);

    /// <summary>Checks for unsettled effects associated with a run operation.</summary>
    public bool OperationUncertain(string run, string visit) =>
        services.ExecutionRecovery.OperationUncertain(run, visit);

    /// <summary>Checks whether the run or a descendant has an uncertain outcome.</summary>
    public bool Ambiguous(string run) =>
        services.ExecutionRecovery.Ambiguous(run);
}
