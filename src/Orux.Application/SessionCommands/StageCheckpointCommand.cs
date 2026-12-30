using static Orux.Application.Sessions.SessionOperations;
using System.Text.Json;
using Orux.Core;

namespace Orux.Application.SessionCommands;

internal sealed record StageCheckpointCommand(
    string Run,
    string Activity,
    string Binding,
    string Value)
    : ICommand<int>;

internal sealed class StageCheckpointHandler(
    IContextStore contextStore,
    SessionContexts sessionContexts,
    SessionCheckpointReader reader,
    SessionsReader sessions)
    : ISyncCommandHandler<StageCheckpointCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(StageCheckpointCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (
            !contextStore.CanStageCheckpoint(run)
    )
            return Result<int>.Success(0);
        _ = reader.Read(new(run, message.Activity, message.Binding));
        string serialized = JsonSerializer.Serialize(
            new AgentCheckpoint(message.Binding, message.Value));
        Capacity.Check(
            "checkpoint",
            System.Text.Encoding.UTF8.GetByteCount(message.Value),
            Capacity.Current.ContextBytes);
        sessionContexts.WriteContext(
            sessions.ContextId(run),
            sessions.CheckpointKey(run, message.Activity),
            "checkpoint",
            serialized);
        return Result<int>.Success(1);
    }
}
