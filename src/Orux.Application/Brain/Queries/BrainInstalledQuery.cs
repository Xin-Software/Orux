namespace Orux.Application.Brain.Queries;

/// <summary>Requests brain installed data.</summary>
public sealed record BrainInstalledQuery()
    : IQuery<bool>;

internal sealed class BrainInstalledHandler(
    IBrainReader brainReader)
    : ISyncQueryHandler<BrainInstalledQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(BrainInstalledQuery message, CancellationToken cancellation)
    {
        return Result<bool>.Success(brainReader.Config() != null);
    }
}
