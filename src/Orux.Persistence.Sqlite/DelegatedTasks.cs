using static Orux.Persistence.Sqlite.DelegatedTasks;
using Orux.Application;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.SqliteToolOperations;

namespace Orux.Persistence.Sqlite;

internal sealed record TaskPermit(
    string Workflow,
    string Version,
    string? Environment,
    string? Revision,
    long? ExpiresAt)
{
    internal string? CommandCall { get; init; }

    internal bool Expired => ExpiresAt <= DateTimeOffset.UtcNow.ToUnixTimeSeconds();
}

internal sealed class DelegatedTasks(
    SqliteWriteContext writer,
    Catalog catalog,
    BrainProfiles profiles,
    ProcedureAuthority learning,
    WorkflowCalls calls)
{
    internal static string Argument(JsonElement data, string field) =>
        Fields.Text(data, field, 128) ?? throw new ApiError(422, "missing_" + field);

    internal string? TaskRevision(string? environment)
    {
        if (environment == null)
            return null;
        if (environment == ":inherit")
            environment = ":" + profiles.CurrentProfile(writer.Brain.RequireBrain().Active);
        if (environment is ":host" or ":sandbox")
            return profiles.RequireProfile(environment[1..]).Revision;
        return catalog.Discover("local").SingleOrDefault(
            r => r.Type == "environment"
                && r.Id == environment)?.Revision
                    ?? throw new ApiError(403, "environment_unavailable");
    }

    internal CallableWorkflow TaskTarget(string workflow, string version)
    {
        if (learning.ProtectedWorkflow(workflow))
            throw new ApiError(403, "protected_workflow");
        if (catalog.ContractForVersion(version) is not { } target
            || workflow != target.Workflow || !catalog.Available(target)
            || !catalog.Permits("local", "workflow/" + target.Name))
            throw new ApiError(403, "task_unavailable");
        return target;
    }

    internal List<TaskPermit> Permits(string brain, long offset, string? version = null) =>
        writer.Brain.BrainPermits.Permits(brain, version, offset).Select(r => new TaskPermit(
            r.Workflow,
            r.Version,
            r.Environment,
            r.Revision,
            r.Expires)).ToList();

    internal object DiscoverTasks(string brain, long offset) =>
        EligibleTasks(brain).Skip((int)Math.Min(offset, int.MaxValue)).Take(8).ToList();

    private IEnumerable<object> EligibleTasks(string brain)
    {
        for (long cursor = 0;
            ;
            cursor += 8)
        {
            List<TaskPermit> page = Permits(brain, cursor);
            foreach (TaskPermit permit in page)
            {
                if (AvailableTask(permit) is { } target)
                    yield return new
                    {
                        permit.Workflow,
                        permit.Version,
                        permit.Environment,
                        target.Description,
                        input = target.Input.Schema(),
                    };
            }
            if (page.Count < 8)
                yield break;
        }
    }

    private CallableWorkflow? AvailableTask(TaskPermit permit)
    {
        try
        {
            if (permit.Expired || TaskRevision(permit.Environment) != permit.Revision)
                return null;
            return TaskTarget(permit.Workflow, permit.Version);
        }
        catch (ApiError)
        {
            // Disabled workflows and removed environments cannot receive new work.
            return null;
        }
    }

    private object RequestTask(
        string run,
        string call,
        string brain,
        string key,
        JsonElement data)
    {
        Fields.Object(data, "workflow", "version", "key", "input");
        string workflow = Argument(data, "workflow");
        string version = Argument(data, "version");
        TaskPermit permit = Permits(brain, 0, version).SingleOrDefault() ?? throw Denied();
        if (permit.Workflow != workflow || AvailableTask(permit) is not { } target)
            throw Denied();
        JsonElement input = data.GetProperty("input");
        Fields.Object(input, "value");
        string value = target.Input.Encode(input.GetProperty("value"));
        var request = new WorkflowCall(key, target.Binding, value);
        permit = permit with { CommandCall = call };
        return calls.AdmitTask(run, request, permit);
    }

    // Admission runs under the command channel lock. A rejected attempt closes
    // only its own forecasts before a retry can reuse the logical key.
    internal object AttemptTask(ShellCaller caller, string brain, DelegateTask task)
    {
        (string run, string call) = caller;
        (string key, JsonElement data) = task;
        try
        {
            return RequestTask(run, call, brain, key, data);
        }
        catch (Exception error) when (error is ApiError or InvalidOperationException)
        {
            _ = writer.Commands.Send<AttemptTaskCommand, int>(
            new AttemptTaskCommand(call, run, key)).Value;
            throw;
        }
    }
}

internal sealed record PermitTaskCommand(JsonElement Data)
    : ICommand<object>;

internal sealed class PermitTaskHandler(
    SqliteWriteContext writer,
    GrantAuthority grants,
    DelegatedTasks ledger)
    : CommandHandler<PermitTaskCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(PermitTaskCommand message)
    {
        JsonElement data = message.Data;
        string brain = writer.Brain.RequireBrain().Active.Version;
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
            writer.Brain.BrainPermits.InsertPermitTask(
                brain,
                workflow,
                version,
                environment,
                ledger.TaskRevision(environment),
                expires);
        }
        else
            writer.Brain.BrainPermits.DeletePermitTask(brain, workflow, version);
        grants.Audit(null, "brain/permit", version);
        return new
        {
            brain,
            workflow,
            version,
            environment,
            expiresAt = expires,
            enabled = enabled.GetBoolean(),
        };
    }
}

internal sealed record PermittedTasksQuery(long Offset)
    : IQuery<object>;

internal sealed class PermittedTasksHandler(
    SqliteWriteContext writer,
    DelegatedTasks ledger)
    : QueryHandler<PermittedTasksQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(PermittedTasksQuery message)
    {
        long offset = message.Offset;
        lock (writer.Sync)
            return ledger.Permits(writer.Brain.RequireBrain().Active.Version, offset);
    }
}

internal sealed record AttemptTaskCommand(
    string Call,
    string Run,
    string Key)
    : ICommand<int>;

internal sealed class AttemptTaskHandler(SqliteWriteContext writer)
    : CommandHandler<AttemptTaskCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(AttemptTaskCommand message)
    {
        return writer.Promise.BindForecast(
            message.Run,
            message.Key,
            null,
            message.Call);
    }
}
