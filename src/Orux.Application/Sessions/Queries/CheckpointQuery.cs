using static Orux.Application.Sessions.SessionOperations;
using System.Text.Json;

namespace Orux.Application.Sessions.Queries;

internal sealed record CheckpointQuery(
    string Run,
    string Activity,
    string Binding)
    : IQuery<string?>;

internal sealed class CheckpointHandler(SessionCheckpointReader reader)
    : ISyncQueryHandler<CheckpointQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(CheckpointQuery message, CancellationToken cancellation)
        => Result<string?>.Success(reader.Read(message));
}

internal sealed class SessionCheckpointReader(
    IContextReader contexts, SessionsReader ledger)
{
    internal string? Read(CheckpointQuery message)
    {
        if (contexts.ReadContext(
            ledger.ContextId(message.Run),
            ledger.CheckpointKey(message.Run, message.Activity)) is not { } value)
            return null;
        AgentCheckpoint checkpoint = JsonSerializer.Deserialize<AgentCheckpoint>(value)!;
        if (checkpoint.Binding != message.Binding)
            throw new InvalidDataException("model_profile_changed");
        return checkpoint.Value;
    }
}
