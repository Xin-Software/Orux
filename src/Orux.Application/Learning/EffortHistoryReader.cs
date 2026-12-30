using static Orux.Application.Learning.EffortComparison;
using static Orux.Application.Exploration.DiscoveryEvents;
using System.Text.Json;
using static Orux.Application.Brain.BrainInbox;

namespace Orux.Application.Learning;

internal sealed class EffortHistoryReader(
    IBrainReader brainData,
    IDispatchReader dispatchData,
    IExecutionReader executionData,
    ITaskReader taskData,
    IUsageReader usageData,
    AccountingReader accountingReader,
    WorkflowPolicyReader workflowReader)
{
    internal ExecutionPressure ExecutionPressure(string run)
    {
        static PressureGauge Gauge(int? limit, long used) =>
            new(limit, used, limit == null ? null : Math.Max(0, limit.Value - used));
        string root = executionData.BudgetRoot(run);
        PinnedLimitsProjection? pinned =
            executionData.ExecutionPressureRuns(root).SingleOrDefault();
        return new(
            root,
            Gauge(pinned?.Calls, accountingReader.UsageForRun(root, true).Calls),
            Gauge(pinned?.Tools, workflowReader.TreeToolAdmissions(root)),
            Gauge(pinned?.Activities, workflowReader.TreeActivityCharges(root)),
            executionData.GetReasonByRun(run),
            executionData.ReadExecutionPressure(run),
            executionData.ExecutionPressureActivityOccurrences(run)
                .Select(r => JsonSerializer.Deserialize<JsonElement?>(r)).SingleOrDefault(),
            usageData.ReadExecutionPressure(run),
            usageData.ExecutionPressure(run).Select(r => new ToolProposalSummary(
                r.Id,
                r.Block,
                JsonSerializer.Deserialize<string[]>(r.Tools),
                r.Count)).SingleOrDefault(),
            dispatchData.ReadExecutionPressure(run));
    }

    internal List<PriorWork> RecentWork(string current, string profile) =>
        brainData.RecentWork(current, profile)
            .Select(r => new PriorWork(r.Event, r.Message)).ToList();

    internal Effort ExperienceEffort(string? origin, string? task = null) =>
        taskData.ExperienceEffort(origin, ReviewPrefix, ReconsiderPrefix, task)
            .Select(row => new Effort
            {
                Commands = row.Commands,
                NonzeroExits = row.NonzeroExits,
                Unsettled = row.Unsettled,
                InputTokens = row.InputTokens,
                OutputTokens = row.OutputTokens,
                AfterFirstFailureTokens = row.AfterFirstFailureTokens,
                ReviewTokens = row.ReviewTokens,
                DiscoveryTokens = row.DiscoveryTokens,
                ElapsedSeconds = row.ElapsedSeconds,
                ExecutionSpanSeconds = row.ExecutionSpanSeconds,
                Stimuli = row.Stimuli,
                Requests = row.Requests,
                WorkComplete = row.WorkComplete,
            }).Single();

    internal bool CanCompareEffort(BrainReceipt item) =>
        (IsOperatorEvent(item.EventId) || IsDiscovery(item.EventId))
            && brainData.CanCompareEffort(item.RunId, item.EventId);
}
