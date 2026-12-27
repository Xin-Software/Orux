namespace Orux.Application.BrainQueries;

/// <summary>Requests previous subject data.</summary>
public sealed record PreviousSubjectQuery(string Thread)
    : IQuery<string?>;

internal sealed class PreviousSubjectHandler(
    ConversationTables conversationTables,
    LedgerStorage writer)
    : IQueryHandler<PreviousSubjectQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(PreviousSubjectQuery message, CancellationToken cancellation)
    {
        string thread = message.Thread;
        lock (writer.Sync)
            return Result<string?>.Success(
                conversationTables.FocusEpisodes.ReadPreviousSubject(thread) as string);
    }
}
