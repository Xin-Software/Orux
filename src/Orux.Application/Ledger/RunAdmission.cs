namespace Orux.Application.Ledger;

public sealed partial class LedgerRunLifecycle
{
    /// <summary>Indicates whether the run still matches the current execution policy.</summary>
    public bool PolicyCurrent(Run run) =>
        writer.Queries.Get<PolicyCurrentQuery, bool>(
            new PolicyCurrentQuery(run)).Require();

    /// <inheritdoc />
    public Run? Prior(string owner, string key, string fingerprint) =>
        writer.Queries.Get<FindPriorRunQuery, Run?>(
            new FindPriorRunQuery(owner, key, fingerprint)).Require();

    /// <inheritdoc />
    public Run Get(string owner, string id) => writer.Queries.Get<GetRunQuery, Run>(
        new GetRunQuery(owner, id)).Require();

    /// <summary>Lists runs for the owner.</summary>
    public List<Run> List(string owner) =>
        writer.Queries.Get<ListRunsQuery, List<Run>>(
            new ListRunsQuery(owner)).Require();

    /// <summary>Requests cancellation of a run owned by the caller.</summary>
    public Run Cancel(string owner, string id) => writer.Commands.Send<CancelRunCommand, Run>(
            new CancelRunCommand(owner, id)).Require();
}
