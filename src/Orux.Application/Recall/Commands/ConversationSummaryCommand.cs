namespace Orux.Application.Recall.Commands;

/// <summary>Loads the current summary or advances it from an expected predecessor.</summary>
public sealed record ConversationSummaryCommand(
    string Run,
    string? Previous = null,
    long[]? Sources = null,
    string? Text = null) : ICommand<ConversationState>;

/// <summary>Supplies the active experience and the latest visible continuity record.</summary>
public sealed record ConversationState(
    string Active,
    int Calls,
    GraphMemory? Summary,
    bool HasSpareCall);

internal sealed class ConversationSummaryHandler(
    IGraphStore graph,
    IConversationReader conversations,
    ActivationReader activations,
    UsageAdmission admission,
    GraphWriter writer) : ISyncCommandHandler<ConversationSummaryCommand, ConversationState>
{
    /// <inheritdoc />
    public Result<ConversationState> Handle(
        ConversationSummaryCommand command,
        CancellationToken cancellation)
    {
        (BrainReceipt item, _, bool external) = activations.Read(new(command.Run));
        if (external || !BrainInbox.IsOperatorEvent(item.EventId)
            || conversations.HasExplicitRoute(item.EventId))
            throw new ApiError(403, "graph_unavailable");
        string thread = item.ConversationId;
        GraphMemory? summary = graph.LatestSummary(thread);
        if (command.Text != null && command.Previous == summary?.Id
            && command.Sources is { Length: > 0 } sources
            && Eligible(thread, summary, sources))
        {
            GraphMemory next = writer.Summarise(command.Text, summary, sources);
            graph.AddSummary(thread, next.Id);
            summary = graph.LatestSummary(thread);
        }
        if (summary != null)
            Expose(command.Run, summary);
        return Result<ConversationState>.Success(new(
            graph.OpenExperience(item.EventId),
            graph.CallCount(command.Run),
            summary,
            admission.HasSpareCall(command.Run)));
    }

    private void Expose(string run, GraphMemory summary)
    {
        graph.Expose(run, summary.Id);
        // A citation in generated text cannot grant access outside the summary's sources.
        HashSet<string> sources = summary.Sources.Select(GraphMemory.Address).ToHashSet();
        string[] cited = System.Text.RegularExpressions.Regex.Matches(
            summary.Body.Content,
            @"\bm[0-9]+\b")
            .Select(match => match.Value).Where(sources.Contains).Distinct().ToArray();
        if (cited.Length != 0)
            graph.ExposeRecent(run, cited);
    }

    private bool Eligible(string thread, GraphMemory? previous, long[] sources)
    {
        if (previous != null && previous.Sources.Intersect(sources).Any())
            return false;
        return conversations
            .ExperienceSequences(thread, sources[0], sources[^1], sources.Length + 1)
            .SequenceEqual(sources);
    }
}
