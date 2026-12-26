using System.Text.Json;

namespace Orux.Core;

internal sealed record ShellCaller(string Run, string Call);
internal sealed record ActivityCaller(string Run);
internal sealed record GrantCaller(string Grant);

internal interface IShellRequest;
internal interface IShellQuery : IShellRequest;
internal interface IShellCommand : IShellRequest;

internal sealed record GetDocument(string Id, long? Revision = null) : IShellQuery;
internal sealed record ListPromises(long Offset, string? Id = null) : IShellQuery;
internal sealed record SearchEvidence(string Text, long Offset) : IShellQuery;
internal sealed record ListWork(long Offset, string? Parent, string? Key) : IShellQuery;
internal sealed record ListInteractions(long Offset) : IShellQuery;
internal sealed record ListWorkflows(long Offset) : IShellQuery;
internal sealed record PredictAction(JsonElement Proposal) : IShellCommand;
internal sealed record ReportEffect(string Id, long ExitCode) : IShellCommand;
internal sealed record DelegateTask(string Key, JsonElement Proposal) : IShellCommand;

internal sealed record FindMemories(string Text, string? Run, long Offset);
