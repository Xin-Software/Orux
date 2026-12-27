using static Orux.Application.Ledger.DelegatedTasks;
using System.Text.Json;
using Orux.Core;

namespace Orux.Application.RunCommands;

/// <summary>Requests the permit task operation.</summary>
public sealed record PermitTaskCommand(JsonElement Data)
    : ICommand<object>;

internal sealed class PermitTaskHandler(
    BrainStore brainStore,
    GrantAuthority grants,
    DelegatedTasks ledger)
    : ICommandHandler<PermitTaskCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(PermitTaskCommand message, CancellationToken cancellation)
    {
        JsonElement data = message.Data;
        string brain = brainStore.RequireBrain().Active.Version;
        string workflow = Argument(data, "workflow");
        string version = Argument(data, "version");
        string? environment = Fields.Text(data, "environment", 64);
        long? expires = data.TryGetProperty("expiresAt", out _)
            ? Fields.Number(data, "expiresAt", 0) : null;
        if (!data.TryGetProperty("enabled", out JsonElement enabled)
            || enabled.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new ApiError(422, "invalid_enabled");
        if (enabled.GetBoolean())
        {
            if (expires <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                throw new ApiError(422, "invalid_expiry");
            ledger.TaskTarget(workflow, version);
            brainStore.BrainPermits.InsertPermitTask(
                brain,
                workflow,
                version,
                environment,
                ledger.TaskRevision(environment),
                expires);
        }
        else
            brainStore.BrainPermits.DeletePermitTask(brain, workflow, version);
        grants.Audit(null, "brain/permit", version);
        return Result<object>.Success(new
        {
            brain,
            workflow,
            version,
            environment,
            expiresAt = expires,
            enabled = enabled.GetBoolean(),
        });
    }
}
