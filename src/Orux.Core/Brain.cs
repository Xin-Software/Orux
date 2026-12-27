using System.Text.Json.Serialization;

namespace Orux.Core;

/// <summary>Operator settings for the persistent coordinator.</summary>
public sealed record BrainSettings(
    string Identity,
    string Instructions,
    string Model,
    string? Provider,
    int HistoryLimit,
    int RecallLimit);

/// <summary>Identifies the approved coordinator and its protected coordination session.</summary>
public sealed record BrainRevision(string Workflow, string Version, string SessionId);

/// <summary>Identifies a message independently of its delivery attempts.</summary>
public sealed record BrainMessage(
    string EventId,
    string ConversationId,
    string Text,
    bool Remember);

/// <summary>Identifies a dialogue exchange, note, document or belief by source.</summary>
public sealed record BrainEvidence(
    string RunId,
    long Revision,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? DocumentId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? BeliefId = null)
{
    /// <summary>Gets the originating event for a historical conversation exchange.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EventId { get; init; }
}

/// <summary>Reports an inbox receipt and its confirmed local outcome.</summary>
public sealed record BrainReceipt(
    string EventId,
    string ConversationId,
    string Text,
    string State,
    string? RunId,
    string? Reply,
    string? Reason,
    BrainEvidence[] Sources);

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
