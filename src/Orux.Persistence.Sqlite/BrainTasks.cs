using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.ToolCommands;

namespace Orux.Persistence.Sqlite;

internal sealed partial class WorkflowCalls
{
    private void StartTask(string parent, string child, TaskPermit permit)
    {
        SubscribeInitiator(parent, child);
        string? id = permit.Environment == ":inherit"
            ? ":" + Brain.CurrentProfile(Brain.RequireBrain().Active) : permit.Environment;
        bool special = id is ":host" or ":sandbox";
        writer.Execution.Invocations.UpdateStartTask(child);
        Sessions.DelegateSession(
            "local",
            parent,
            child,
            child,
            new("task-" + child, special ? null : id, Delegate: true),
            special ? id![1..] : null);
        if (permit.Expired)
            throw Denied();
        writer.AfterCommit(Runs.Wake);
    }

    internal bool ApprovedTaskSession(string run, string session) =>
        writer.Execution.Invocations.ReadApprovedTaskSession(run, session) != null;

    internal object PermitTask(JsonElement data) =>
        services.DelegatedTasks.PermitTask(data);

    internal object PermittedTasks(long offset = 0) =>
        services.DelegatedTasks.PermittedTasks(offset);

    internal JsonElement AdmitTask(string run, WorkflowCall request, TaskPermit permit)
    {
        Invocation receipt =
            AdmitCalls(run, "command", request.Key, [request], true, permit).Single();
        return JsonSerializer.Deserialize<JsonElement>(AdmissionReceipt(receipt).Output!);
    }
}
