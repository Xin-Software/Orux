namespace Orux.Application.Exploration;

/// <summary>Submits changes to the discovery schedule.</summary>
public sealed class DiscoveryAdministration
{
    private readonly ICommandBus commands;
    private readonly IQueryBus queries;
    private readonly RunSignals runSignals;

    internal DiscoveryAdministration(
        ICommandBus commands,
        IQueryBus queries,
        RunSignals runSignals)
    {
        this.commands = commands;
        this.queries = queries;
        this.runSignals = runSignals;
    }

    /// <summary>Installs the discovery configuration.</summary>
    public object InstallDiscovery(
        string workflow,
        string version,
        long hourly,
        string? intake = null)
    {
        _ = commands.Send<InstallDiscoveryCommand, int>(
            new InstallDiscoveryCommand(workflow, version, hourly, intake)).Require();
        runSignals.SignalDiscovery();
        return queries.Get<DiscoveryStatusQuery, object>(
            new DiscoveryStatusQuery(Offset: 0)).Require();
    }

    /// <summary>Changes discovery scheduling.</summary>
    public object ControlDiscovery(string action, string? id, long hourly)
    {
        _ = commands.Send<ControlDiscoveryCommand, int>(
            new ControlDiscoveryCommand(action, id, hourly)).Require();
        return queries.Get<DiscoveryStatusQuery, object>(
            new DiscoveryStatusQuery(Offset: 0)).Require();
    }
}
