using System.Text.Json.Serialization;

namespace Orux.Core;

/// <summary>Operator settings for the persistent coordinator.</summary>
public sealed record BrainSettings(
    string Identity,
    string Instructions,
    string Model,
    string? Provider,
    int HistoryLimit,
    int RecallLimit
);

/// <summary>Identifies the approved coordinator and its protected coordination session.</summary>
public sealed record BrainRevision(string Workflow, string Version, string SessionId);

/// <summary>Identifies a message independently of its delivery attempts.</summary>
public sealed record BrainMessage(
    string EventId,
    string ConversationId,
    string Text,
    bool Remember
);

/// <summary>Identifies a dialogue exchange, note, document or belief by source.</summary>
public sealed record BrainEvidence(
    string RunId,
    long Revision,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? DocumentId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? BeliefId = null
)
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
    BrainEvidence[] Sources
);

internal interface IBrainGuidance
{
    string? InstructionsFor(string run);
    IRegisteredTool? ShellFor(string run);
    string? EffortFor(string run);
    bool ToolBudgetSpent(string run);
    void RequireToolCapacity(string run, int count);
    bool RestrictedIntegration(string run);
    bool AllowsDelegation(string run);
}

internal sealed record BrainProfile(
    string Profile,
    bool Available,
    string Account,
    string Directory,
    string Network,
    string[] Tools,
    string Reason,
    string Revision
);

internal interface IBrainCommands
{
    BrainProfile Describe(string profile);
    IRegisteredTool Shell(string profile);
}

internal interface ICommandRequests
{
    bool CanConnect(string run);
    object Request(string run, string call, System.Text.Json.JsonElement request);
}
