using static Orux.Application.Ledger.LedgerSessions;
using System.Text.Json;

namespace Orux.Application.SessionQueries;

internal sealed record CheckpointQuery(
    string Run,
    string Activity,
    string Binding)
    : IQuery<string?>;

internal sealed class CheckpointHandler(
    ILedgerReader ledgerReader,
    LedgerSessions ledger)
    : ISyncQueryHandler<CheckpointQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(CheckpointQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            if (ledger.ReadContext(
                ledger.ContextId(message.Run),
                ledger.CheckpointKey(message.Run, message.Activity)) is not { } value)
                return Result<string?>.Success(null);
            AgentCheckpoint checkpoint = JsonSerializer.Deserialize<AgentCheckpoint>(value)!;
            if (checkpoint.Binding != message.Binding)
                throw new InvalidDataException("model_profile_changed");
            return Result<string?>.Success(checkpoint.Value);
        }
    }
}
