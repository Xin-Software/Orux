using System.Text.Json;

namespace Orux.Contracts;

/// <summary>Carries shell caller data.</summary>
public sealed record ShellCaller(string Run, string Call);
/// <summary>Carries activity caller data.</summary>
public sealed record ActivityCaller(string Run);
/// <summary>Carries grant caller data.</summary>
public sealed record GrantCaller(string Grant);

/// <summary>Defines the contract for shell request.</summary>
public interface IShellRequest;
/// <summary>Requests ishell data.</summary>
public interface IShellQuery : IShellRequest;
internal interface IShellCommand : IShellRequest;

/// <summary>Carries get document data.</summary>
public sealed record GetDocument(string Id, long? Revision = null) : IShellQuery;
/// <summary>Carries list promises data.</summary>
public sealed record ListPromises(long Offset, string? Id = null) : IShellQuery;
/// <summary>Carries search evidence data.</summary>
public sealed record SearchEvidence(string Text, long Offset) : IShellQuery;
/// <summary>Carries list work data.</summary>
public sealed record ListWork(long Offset, string? Parent, string? Key) : IShellQuery;
/// <summary>Carries list interactions data.</summary>
public sealed record ListInteractions(long Offset) : IShellQuery;
/// <summary>Carries list workflows data.</summary>
public sealed record ListWorkflows(long Offset) : IShellQuery;
/// <summary>Carries predict action data.</summary>
public sealed record PredictAction(JsonElement Proposal) : IShellCommand;
/// <summary>Carries report effect data.</summary>
public sealed record ReportEffect(string Id, long ExitCode) : IShellCommand;
/// <summary>Carries delegate task data.</summary>
public sealed record DelegateTask(string Key, JsonElement Proposal) : IShellCommand;

/// <summary>Carries find memories data.</summary>
public sealed record FindMemories(string Text, string? Run, long Offset);
