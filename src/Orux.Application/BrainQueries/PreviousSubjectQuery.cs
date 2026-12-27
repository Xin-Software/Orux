namespace Orux.Application.BrainQueries;

/// <summary>Requests previous subject data.</summary>
public sealed record PreviousSubjectQuery(string Thread)
    : IQuery<string?>;

internal sealed class PreviousSubjectHandler(
    IConversationReader conversationReader,
    ILedgerReader ledgerReader)
    : IQueryHandler<PreviousSubjectQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(PreviousSubjectQuery message, CancellationToken cancellation)
    {
        string thread = message.Thread;
        lock (ledgerReader.Sync)
            return Result<string?>.Success(
                conversationReader.ReadPreviousSubject(thread) as string);
    }
}
