using Orux.Core;

namespace Orux.Application.ToolExecution;

internal sealed partial class ToolOperations
{
    /// <summary>Records the process outcome for a local call.</summary>
    public void SettleProcess(
        string run,
        string call,
        EnvironmentAccess access,
        int? exitCode,
        string? error) =>
        _ = commands.Send<SettleProcessCommand, int>(
            new SettleProcessCommand(run, call, access, exitCode, error)).Require();

    /// <summary>Lists the tool contracts available to the run.</summary>
    public object AssignedContracts(string run) =>
        queries.Get<AssignedContractsQuery, object>(
            new AssignedContractsQuery(run)).Require();

    /// <summary>Resolves the environment and access for a run.</summary>
    public EnvironmentAccess SelectedEnvironment(string run) =>
        commands.Send<SelectEnvironmentCommand, EnvironmentAccess>(
            new SelectEnvironmentCommand(run)).Require();

    internal static string AccessMode(EnvironmentAccess access)
    {
        if (access.Environment is ":host" or ":sandbox")
            return "write";
        if (access.Workspace == null)
            return "none";
        return access.Write ? "write" : "read";
    }
}
