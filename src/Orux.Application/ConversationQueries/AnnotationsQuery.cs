using Orux.Core;

namespace Orux.Application.ConversationQueries;

internal sealed record AnnotationsQuery(string Owner, string Run)
    : IQuery<List<Annotation>>;

internal sealed class AnnotationsHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    LedgerExecutionRecords ledger)
    : ISyncQueryHandler<AnnotationsQuery, List<Annotation>>
{
    /// <inheritdoc />
    public Result<List<Annotation>> Handle(AnnotationsQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return Result<List<Annotation>>.Success(
                executionReader.Annotations(message.Run)
                .Select(r => new Annotation(r.Seq, r.Actor, r.Note)).ToList());
        }
    }
}
