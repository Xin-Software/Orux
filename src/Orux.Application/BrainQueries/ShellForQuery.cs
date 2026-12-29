using Orux.Core;

namespace Orux.Application.BrainQueries;

internal sealed record ShellForQuery(string Run)
    : IQuery<IRegisteredTool?>;

internal sealed class ShellForHandler(
    IBrainReader brain,
    Catalog Catalog)
    : ISyncQueryHandler<ShellForQuery, IRegisteredTool?>
{
    /// <inheritdoc />
    public Result<IRegisteredTool?> Handle(ShellForQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (brain.ReadCommandProfile(run) is not { } name)
            return Result<IRegisteredTool?>.Success(null);
        BrainProfiles.RequireProfile(Catalog, name);
        return Result<IRegisteredTool?>.Success(Catalog.Access.BrainCommands!.Shell(name));
    }
}
