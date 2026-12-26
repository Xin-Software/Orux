using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.SqliteToolOperations;

namespace Orux.Persistence.Sqlite;

internal sealed partial class WorkflowCalls
{
    private void StartTask(string parent, string child, TaskPermit permit)
    {
        SubscribeInitiator(parent, child);
        string? id = permit.Environment == ":inherit"
            ? ":" + Profiles.CurrentProfile(writer.Brain.RequireBrain().Active)
                : permit.Environment;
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

    internal JsonElement AdmitTask(string run, WorkflowCall request, TaskPermit permit)
    {
        Invocation receipt =
            writer.Commands.Send<AdmitCallsCommand, List<Invocation>>(
                new AdmitCallsCommand(
                    run,
                    "command",
                    request.Key,
                    [request],
                    true,
                    permit)).Value.Single();
        return JsonSerializer.Deserialize<JsonElement>(AdmissionReceipt(receipt).Output!);
    }
}
