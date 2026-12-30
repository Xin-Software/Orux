using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.LedgerToolOperations;

namespace Orux.Application.Ledger;

internal sealed partial class WorkflowCalls
{
    private void StartTask(string parent, string child, TaskPermit permit)
    {
        SubscribeInitiator(parent, child);
        string? id = permit.Environment == ":inherit"
            ? ":" + Profiles.CurrentProfile(brainData.RequireBrain().Active)
                : permit.Environment;
        bool special = id is ":host" or ":sandbox";
        executionData.StartTask(child);
        Sessions.DelegateSession(
            "local",
            parent,
            child,
            child,
            new("task-" + child, special ? null : id, Delegate: true),
            special ? id![1..] : null);
        if (permit.Expired)
            throw Denied();
        commits.AfterCommit(Runs.Wake);
    }

    internal bool ApprovedTaskSession(string run, string session) =>
        executionData.IsTaskSession(run, session);

    internal JsonElement AdmitTask(string run, WorkflowCall request, TaskPermit permit)
    {
        Invocation receipt =
            commands.Send<AdmitCallsCommand, List<Invocation>>(
                new AdmitCallsCommand(
                    run,
                    "command",
                    request.Key,
                    [request],
                    true,
                    permit)).Require().Single();
        return JsonSerializer.Deserialize<JsonElement>(AdmissionReceipt(receipt).Output!);
    }
}
