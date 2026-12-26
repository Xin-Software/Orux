using Orux.Core;

namespace Orux.Persistence.Sqlite;

/// <summary>Persists workflow runs and their execution state in SQLite.</summary>
internal sealed partial class SqliteRunLifecycle
{
    /// <summary>Returns the remaining execution time under the root run's age limit.</summary>
    public TimeSpan RemainingAge(Run run) =>
        writer.Queries.Get<RemainingAgeQuery, TimeSpan>(new RemainingAgeQuery(run)).Value;

    /// <summary>Checks whether the run is in the cancelling state.</summary>
    public bool IsCancelling(string run) =>
        writer.Queries.Get<IsCancellingQuery, bool>(new IsCancellingQuery(run)).Value;

    /// <summary>Checks for unsettled effects associated with a run operation.</summary>
    public bool OperationUncertain(string run, string visit) =>
        writer.Queries.Get<OperationUncertainQuery, bool>(
            new OperationUncertainQuery(run, visit)).Value;

    /// <summary>Checks whether the run or a descendant has an uncertain outcome.</summary>
    public bool Ambiguous(string run) =>
        writer.Queries.Get<AmbiguousQuery, bool>(new AmbiguousQuery(run)).Value;
}
