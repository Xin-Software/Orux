using Orux.Core;

namespace Orux.Application.RunManagement;

internal sealed class RunAdmission(
    ICommandBus commands,
    IQueryBus queries,
    Catalog catalog) : IRunAdmission
{
    Catalog IRunAdmission.Catalog => catalog;
    RunSession IRunAdmission.Session(string owner, string id) =>
        queries.Get<GetSessionQuery, RunSession>(new(owner, id)).Require();
    string? IRunAdmission.Default(string owner) =>
        queries.Get<DefaultQuery, string?>(new(owner)).Require();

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
