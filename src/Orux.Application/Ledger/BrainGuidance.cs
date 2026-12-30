using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed class BrainGuidance(
    ICommandBus commands,
    IQueryBus queries,
    ILedgerSynchronization synchronization,
    ExecutionLimits Limits,
    WorkflowPolicyReader workflowReader) : IBrainGuidance
{
    bool IBrainGuidance.ToolBudgetSpent(string run) =>
        queries.Get<ToolBudgetSpentQuery, bool>(
            new ToolBudgetSpentQuery(run)).Require();

    // Custom Agent dispatches calls serially. Reject an oversized proposal before
    // executing its first effect. Admission still checks every individual call.
    void IBrainGuidance.RequireToolCapacity(string run, int count)
    {
        lock (synchronization.Sync)
        {
            long remaining = Math.Max(0, Limits.Tools - workflowReader.TreeToolAdmissions(run));
            if (count <= remaining)
                return;
            _ = commands.Send<RecordRefusalCommand, int>(
                new RecordRefusalCommand(
                    run,
                    "tool_limit",
                    Limits.Tools,
                    count,
                    "tools",
                    remaining)).Require();
            throw new InvalidOperationException("tool_limit");
        }
    }

    bool IBrainGuidance.RestrictedIntegration(string run) =>
        queries.Get<RestrictedIntegrationQuery, bool>(
            new RestrictedIntegrationQuery(run)).Require();

    bool IBrainGuidance.AllowsDelegation(string run) =>
        queries.Get<AllowsDelegationQuery, bool>(
            new AllowsDelegationQuery(run)).Require();

    string? IBrainGuidance.InstructionsFor(string run) =>
        queries.Get<InstructionsForQuery, string?>(
            new InstructionsForQuery(run)).Require();

    IRegisteredTool? IBrainGuidance.ShellFor(string run) =>
        queries.Get<ShellForQuery, IRegisteredTool?>(
            new ShellForQuery(run)).Require();

    // Only Discovery receives routine updates. Foreground work can request Progress.
    string? IBrainGuidance.EffortFor(string run) =>
        queries.Get<EffortForQuery, string?>(
            new EffortForQuery(run)).Require();
}
