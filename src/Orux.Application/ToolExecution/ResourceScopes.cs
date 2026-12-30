namespace Orux.Application.ToolExecution;

internal sealed partial class ToolOperations
{
    /// <summary>Checks that the run's active scopes permit access to the resource.</summary>
    public void DemandResource(string run, string type, string id) =>
        _ = queries.Get<DemandResourceQuery, Unit>(
            new(run, type, id)).Require();

    internal static InvalidOperationException Denied() =>
        new("resource_grant_denied") { Data = { ["orux.diagnostic"] = "permission" } };

    /// <summary>Routes a value and intersects the grants from contributing scopes.</summary>
    public void RouteInput(
        string run,
        string source,
        string target,
        string value,
        string[]? grants,
        bool persistValue = true) => _ = commands.Send<RouteInputCommand, int>(
            new RouteInputCommand(run, source, target, value, grants, persistValue)).Require();
}
