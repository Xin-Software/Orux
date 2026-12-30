using System.Text.Json;
using static Orux.Application.Sessions.SessionOperations;

namespace Orux.Application.Sessions;

internal sealed class SessionsReader(
    IContextReader contextData,
    IRunMetadataReader metadata,
    IInvocationReader invocationData,
    IInteractionReader questions,
    Catalog Catalog,
    ISessionStateReader checkouts)
{
    internal string ContextId(string run, string? block = null)
    {
        block ??=
            Catalog.CurrentBlock.Value is { } current && current.Run == run ? current.Block : null;
        if (Catalog.DesignFor(metadata.GetVersionById(run)!) is not { } graph)
            return run;
        if (block == null)
        {
            if (ControlFlow.For(graph).Forks.Count > 0)
                throw new InvalidDataException("missing_session_activity");
            return run;
        }
        var flow = ControlFlow.For(graph);
        if (!flow.Forward.ContainsKey(block))
            throw new InvalidDataException("unknown_session_activity");
        string id = run + flow.ContextPaths.GetValueOrDefault(block);
        if (
            id != run
            && contextData.HasId(run)
            && !contextData.HasId(id)
        )
            throw new InvalidDataException("missing_branch_context");
        return id;
    }
    // The nearest explicit session owns resource selection. Invocation ancestry,
    // cancellation, scope and accounting always use the original execution tree.
    internal string SessionRun(string run) =>
        invocationData.ReadSessionRun(run)
        ?? invocationData.TraceParent(run).SingleOrDefault()?.Root ?? run;

    internal bool DelegatedReadOnly(string run) =>
        checkouts.IsReadOnly(SessionRun(run));

    internal List<AnsweredQuestion> Answered(string run) =>
        questions.Answered(run)
            .Select(r => new AnsweredQuestion(r.Description, r.Answer)).ToList();

    internal string CheckpointKey(string run, string activity) =>
        JsonSerializer.Serialize(
            new[]
    {
                "agent",
                metadata.GetWorkflowById(run),
                metadata.GetVersionById(run)!,
                activity,
    });
}
