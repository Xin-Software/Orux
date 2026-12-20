using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private sealed record TaskPermit(
        string Workflow,
        string Version,
        string? Environment,
        string? Revision,
        long? ExpiresAt
    )
    {
        internal string? CommandCall { get; init; }

        internal bool Expired => ExpiresAt <= DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    }

    private static string Argument(JsonElement data, string field) =>
        Fields.Text(data, field, 128) ?? throw new ApiError(422, "missing_" + field);

    internal object PermitTask(JsonElement data) => writer.Write(
        () =>
        {
            string brain = RequireBrain().Active.Version;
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
                TaskTarget(workflow, version);
                writer.Exec(
                    "INSERT OR REPLACE INTO brain_permits VALUES($0,$1,$2,$3,$4,$5)",
                    brain,
                    workflow,
                    version,
                    environment,
                    TaskRevision(environment),
                    expires
                );
            }
            else
                writer.Exec(
                    "DELETE FROM brain_permits WHERE brain=$0 AND workflow=$1 AND version=$2",
                    brain,
                    workflow,
                    version
                );
            Audit(null, "brain/permit", version);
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
    );

    private string? TaskRevision(string? environment)
    {
        if (environment == null)
            return null;
        if (environment == ":inherit")
            environment = ":" + CurrentProfile(RequireBrain().Active);
        if (environment is ":host" or ":sandbox")
            return RequireProfile(environment[1..]).Revision;
        return Catalog.Discover("local").SingleOrDefault(
            r => r.Type == "environment" && r.Id == environment
        )?.Revision ?? throw new ApiError(403, "environment_unavailable");
    }

    private CallableWorkflow TaskTarget(string workflow, string version)
    {
        if (ProtectedWorkflow(workflow))
            throw new ApiError(403, "protected_workflow");
        if (Catalog.ContractForVersion(version) is not { } target
            || workflow != target.Workflow || !Catalog.Available(target)
            || !Catalog.Permits("local", "workflow/" + target.Name))
            throw new ApiError(403, "task_unavailable");
        return target;
    }

    private List<TaskPermit> Permits(string brain, long offset, string? version = null) =>
        writer.Rows(
            """
            SELECT workflow,version,environment,revision,expires FROM brain_permits
            WHERE brain=$0 AND ($1 IS NULL OR version=$1)
            ORDER BY workflow,version LIMIT 8 OFFSET $2
            """,
            r => new TaskPermit(
                r.GetString(0),
                r.GetString(1),
                Text(r, 2),
                Text(r, 3),
                r.IsDBNull(4) ? null : r.GetInt64(4)
            ),
            brain,
            version,
            offset
        );

    internal object PermittedTasks(long offset = 0)
    {
        lock (writer.Sync)
            return Permits(RequireBrain().Active.Version, offset);
    }

    private object DiscoverTasks(string brain, long offset) =>
        EligibleTasks(brain).Skip((int)Math.Min(offset, int.MaxValue)).Take(8).ToList();

    private IEnumerable<object> EligibleTasks(string brain)
    {
        for (long cursor = 0; ; cursor += 8)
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

    private object RequestTask(string run, string call, string brain, JsonElement data)
    {
        Fields.Object(data, "workflow", "version", "key", "input");
        string workflow = Argument(data, "workflow");
        string version = Argument(data, "version");
        string key = Fields.Key(Argument(data, "key"));
        TaskPermit permit = Permits(brain, 0, version).SingleOrDefault() ?? throw Denied();
        if (permit.Workflow != workflow || AvailableTask(permit) is not { } target)
            throw Denied();
        JsonElement input = data.GetProperty("input");
        Fields.Object(input, "value");
        string value = target.Input.Encode(input.GetProperty("value"));
        var request = new WorkflowCall(key, target.Binding, value);
        permit = permit with { CommandCall = call };
        Invocation receipt = AdmitCalls(run, "command", key, [request], true, permit).Single();
        return JsonSerializer.Deserialize<JsonElement>(AdmissionReceipt(receipt).Output!);
    }

    private void StartTask(string parent, string child, TaskPermit permit)
    {
        SubscribeInitiator(parent, child);
        string? id = permit.Environment == ":inherit"
            ? ":" + CurrentProfile(RequireBrain().Active) : permit.Environment;
        bool special = id is ":host" or ":sandbox";
        writer.Exec(
            "UPDATE invocations SET root=child,armed=1,consumed=1 WHERE child=$0",
            child
        );
        DelegateSession(
            "local",
            parent,
            child,
            child,
            new("task-" + child, special ? null : id, Delegate: true),
            special ? id![1..] : null
        );
        if (permit.Expired)
            throw Denied();
        writer.AfterCommit(Wake);
    }

    private bool ApprovedTaskSession(string run, string session) =>
        writer.Scalar(
            """
            SELECT 1 FROM invocations i JOIN runs r ON i.child=r.id
            WHERE i.root=i.child AND i.visit='command' AND i.child=$0 AND r.session=$1
            """,
            run,
            session
        ) != null;
}
