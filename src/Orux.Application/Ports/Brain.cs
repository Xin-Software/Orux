namespace Orux.Application.Ports;

/// <summary>Defines the contract for brain guidance.</summary>
public interface IBrainGuidance
{
    /// <summary>Finds the applicable instructions.</summary>
    string? InstructionsFor(string run);
    /// <summary>Finds the applicable shell.</summary>
    IRegisteredTool? ShellFor(string run);
    /// <summary>Finds the configured reasoning effort.</summary>
    string? EffortFor(string run);
    /// <summary>Checks whether the tool budget is exhausted.</summary>
    bool ToolBudgetSpent(string run);
    /// <summary>Requires tool capacity.</summary>
    void RequireToolCapacity(string run, int count);
    /// <summary>Checks whether the integration is restricted.</summary>
    bool RestrictedIntegration(string run);
    /// <summary>Checks whether guidance permits delegation.</summary>
    bool AllowsDelegation(string run);
}

/// <summary>Carries brain profile data.</summary>
public sealed record BrainProfile(
    string Profile,
    bool Available,
    string Account,
    string Directory,
    string Network,
    string[] Tools,
    string Reason,
    string Revision);

/// <summary>Defines the contract for brain commands.</summary>
public interface IBrainCommands
{
    /// <summary>Returns the brain profile.</summary>
    BrainProfile Describe(string profile);
    /// <summary>Returns the registered shell.</summary>
    IRegisteredTool Shell(string profile);
}

/// <summary>Defines the contract for command requests.</summary>
public interface ICommandRequests
{
    /// <summary>Checks whether the run can connect.</summary>
    bool CanConnect(string run);
    /// <summary>Handles a shell request.</summary>
    object Request(ShellCaller caller, IShellRequest request);
}
