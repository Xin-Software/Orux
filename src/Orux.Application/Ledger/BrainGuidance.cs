using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed class BrainGuidance(
    LedgerSession writer,
    WorkflowCalls Calls,
    ExecutionLimits Limits) : IBrainGuidance
{
    bool IBrainGuidance.ToolBudgetSpent(string run) =>
        writer.Queries.Get<ToolBudgetSpentQuery, bool>(
            new ToolBudgetSpentQuery(run)).Value;

    // Custom Agent dispatches calls serially. Reject an oversized proposal before
    // executing its first effect. Admission still checks every individual call.
    void IBrainGuidance.RequireToolCapacity(string run, int count)
    {
        lock (writer.Sync)
        {
            long remaining = Math.Max(0, Limits.Tools - Calls.TreeToolAdmissions(run));
            if (count <= remaining)
                return;
            _ = writer.Commands.Send<RecordRefusalCommand, int>(
                new RecordRefusalCommand(
                    run,
                    "tool_limit",
                    Limits.Tools,
                    count,
                    "tools",
                    remaining)).Value;
            throw new InvalidOperationException("tool_limit");
        }
    }

    bool IBrainGuidance.RestrictedIntegration(string run) =>
        writer.Queries.Get<RestrictedIntegrationQuery, bool>(
            new RestrictedIntegrationQuery(run)).Value;

    bool IBrainGuidance.AllowsDelegation(string run) =>
        writer.Queries.Get<AllowsDelegationQuery, bool>(
            new AllowsDelegationQuery(run)).Value;

    string? IBrainGuidance.InstructionsFor(string run) =>
        writer.Queries.Get<InstructionsForQuery, string?>(
            new InstructionsForQuery(run)).Value;

    IRegisteredTool? IBrainGuidance.ShellFor(string run) =>
        writer.Queries.Get<ShellForQuery, IRegisteredTool?>(
            new ShellForQuery(run)).Value;

    // Only Discovery receives routine updates. Foreground work can request Progress.
    string? IBrainGuidance.EffortFor(string run) =>
        writer.Queries.Get<EffortForQuery, string?>(
            new EffortForQuery(run)).Value;
}
