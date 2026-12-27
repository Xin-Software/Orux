using Orux.Core;

namespace Orux.Application.BrainQueries;

internal sealed record ShellForQuery(string Run)
    : IQuery<IRegisteredTool?>;

internal sealed class ShellForHandler(
    ILedgerReader ledgerReader,
    BrainProfiles Profiles,
    Catalog Catalog)
    : ISyncQueryHandler<ShellForQuery, IRegisteredTool?>
{
    /// <inheritdoc />
    public Result<IRegisteredTool?> Handle(ShellForQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
        {
            if (Profiles.CommandProfile(run) is not { } name)
                return Result<IRegisteredTool?>.Success(null);
            Profiles.RequireProfile(name);
            return Result<IRegisteredTool?>.Success(Catalog.Access.BrainCommands!.Shell(name));
        }
    }
}
