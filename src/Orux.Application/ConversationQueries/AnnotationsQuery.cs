using Orux.Core;

namespace Orux.Application.ConversationQueries;

/// <summary>Reads annotations.</summary>
public sealed record AnnotationsQuery(string Owner, string Run)
    : IQuery<List<Annotation>>;

internal sealed class AnnotationsHandler(
    IRunReader runs,
    IExecutionReader executionReader)
    : ISyncQueryHandler<AnnotationsQuery, List<Annotation>>
{
    /// <inheritdoc />
    public Result<List<Annotation>> Handle(AnnotationsQuery message, CancellationToken cancellation)
    {
        runs.RequireRun(message.Owner, message.Run);
        return Result<List<Annotation>>.Success(
            executionReader.Annotations(message.Run)
            .Select(r => new Annotation(r.Seq, r.Actor, r.Note)).ToList());
    }
}
