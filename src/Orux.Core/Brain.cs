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

/// <summary>Reports an inbox receipt and its confirmed local outcome.</summary>
public sealed record BrainReceipt(
    string EventId,
    string ConversationId,
    string Text,
    string State,
    string? RunId,
    string? Reply,
    string? Reason,
    MemoryRevision[] Sources
);

internal interface IBrainGuidance
{
    string? InstructionsFor(string run);
    bool AllowsDelegation(string run);
}
