namespace Orux.Application.Ledger;

public sealed partial class LedgerRunLifecycle
{
    /// <summary>Indicates whether the run still matches the current execution policy.</summary>
    public bool PolicyCurrent(Run run) =>
        queries.Get<PolicyCurrentQuery, bool>(
            new PolicyCurrentQuery(run)).Require();

    /// <inheritdoc />
    public Run? Prior(string owner, string key, string fingerprint) =>
        queries.Get<FindPriorRunQuery, Run?>(
            new FindPriorRunQuery(owner, key, fingerprint)).Require();

    /// <inheritdoc />
    public Run Get(string owner, string id) => queries.Get<GetRunQuery, Run>(
        new GetRunQuery(owner, id)).Require();

    /// <summary>Lists runs for the owner.</summary>
    public List<Run> List(string owner) =>
        queries.Get<ListRunsQuery, List<Run>>(
            new ListRunsQuery(owner)).Require();

    /// <summary>Requests cancellation of a run owned by the caller.</summary>
    public Run Cancel(string owner, string id) => commands.Send<CancelRunCommand, Run>(
            new CancelRunCommand(owner, id)).Require();
}
