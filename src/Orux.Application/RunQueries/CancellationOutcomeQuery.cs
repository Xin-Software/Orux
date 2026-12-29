namespace Orux.Application.RunQueries;

internal sealed record CancellationOutcomeQuery(string Run)
    : IQuery<string>;

internal sealed class CancellationOutcomeHandler(
    AmbiguityReader ambiguity,
    IExecutionReader executionReader)
    : ISyncQueryHandler<CancellationOutcomeQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(CancellationOutcomeQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (executionReader.HasExternalFailures(run))
            return Result<string>.Success("failed");

        if (executionReader.HasRemoteCancellations(run))
            return Result<string>.Success("cancelled");

        return Result<string>.Success(ambiguity.Ambiguous(run) ? "uncertain" : "cancelled");
    }
}
