using System.Text.Json;
using Orux.Core;

namespace Orux.Application.WorkflowQueries;

internal sealed record BlockValueQuery(string Run, string Name)
    : IQuery<string?>;

internal sealed class BlockValueHandler(
    IContextReader contextReader,
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    Catalog Catalog,
    LedgerSessions Sessions,
    LedgerBlockState ledger)
    : IQueryHandler<BlockValueQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(BlockValueQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        string name = message.Name;
        lock (ledgerReader.Sync)
        {
            if (name == "input")
            {
                if (Catalog.DesignFor(ledger.BlockVersion(run))?.Callable is not { } callable)
                    return Result<string?>.Success(null);
                string prompt = (string)executionReader.GetPromptById(run)!;
                return Result<string?>.Success(
                    callable.Input.Type == "string" ? JsonSerializer.Serialize(prompt) : prompt);
            }
            if (
                name.StartsWith("vars.session.", StringComparison.Ordinal)
                && contextReader.HasId(run) != null
            )
                return Result<string?>.Success(Sessions.ReadContext(Sessions.ContextId(run), name));
            return Result<string?>.Success(
                executionReader.ReadBlockValue(run, name) as string);
        }
    }
}
