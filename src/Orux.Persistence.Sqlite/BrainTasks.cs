using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private void StartTask(string parent, string child, TaskPermit permit)
    {
        SubscribeInitiator(parent, child);
        string? id = permit.Environment == ":inherit"
            ? ":" + CurrentProfile(RequireBrain().Active) : permit.Environment;
        bool special = id is ":host" or ":sandbox";
        writer.Execution.Invocations.UpdateStartTask(child);
        DelegateSession(
            "local",
            parent,
            child,
            child,
            new("task-" + child, special ? null : id, Delegate: true),
            special ? id![1..] : null);
        if (permit.Expired)
            throw Denied();
        writer.AfterCommit(Wake);
    }

    private bool ApprovedTaskSession(string run, string session) =>
        writer.Execution.Invocations.ReadApprovedTaskSession(run, session) != null;

    internal object PermitTask(JsonElement data) =>
        services.DelegatedTasks.PermitTask(data);

    internal object PermittedTasks(long offset = 0) =>
        services.DelegatedTasks.PermittedTasks(offset);

    private JsonElement AdmitTask(string run, WorkflowCall request, TaskPermit permit)
    {
        Invocation receipt =
            AdmitCalls(run, "command", request.Key, [request], true, permit).Single();
        return JsonSerializer.Deserialize<JsonElement>(AdmissionReceipt(receipt).Output!);
    }
}
