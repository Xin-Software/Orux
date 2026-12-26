using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerRunLifecycle
{
    /// <summary>Indicates whether the run still matches the current execution policy.</summary>
    public bool PolicyCurrent(Run run) =>
        writer.Queries.Get<PolicyCurrentQuery, bool>(
            new PolicyCurrentQuery(run)).Value;

    /// <inheritdoc />
    public Run? Prior(string owner, string key, string fingerprint) =>
        writer.Queries.Get<FindPriorRunQuery, Run?>(
            new FindPriorRunQuery(owner, key, fingerprint)).Value;

    /// <inheritdoc />
    public Run Get(string owner, string id) => writer.Queries.Get<GetRunQuery, Run>(
        new GetRunQuery(owner, id)).Value;

    /// <summary>Lists runs for the owner.</summary>
    public List<Run> List(string owner) =>
        writer.Queries.Get<ListRunsQuery, List<Run>>(
            new ListRunsQuery(owner)).Value;

    /// <summary>Requests cancellation of a run owned by the caller.</summary>
    public Run Cancel(string owner, string id) => writer.Commands.Send<CancelRunCommand, Run>(
            new CancelRunCommand(owner, id)).Value;
}
