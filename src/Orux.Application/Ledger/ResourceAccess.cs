namespace Orux.Application.Ledger;

internal sealed class ResourceAccess(
    IQueryBus queries)
{
    /// <summary>Returns the selected workspace after checking access and revision.</summary>
    internal string SelectedWorkspace(string run, bool write) =>
        queries.Get<SelectedWorkspaceQuery, string>(
            new SelectedWorkspaceQuery(run, write)).Require();

    /// <summary>Checks that the run's active scopes permit access to the resource.</summary>
    internal void DemandResource(string run, string type, string id) =>
        _ = queries.Get<DemandResourceQuery, Unit>(
            new DemandResourceQuery(run, type, id)).Require();
}
