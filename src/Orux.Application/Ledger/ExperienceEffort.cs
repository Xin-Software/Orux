using static Orux.Application.Ledger.BrainInbox;
using static Orux.Application.Ledger.DiscoveryCycle;

namespace Orux.Application.Ledger;

public sealed partial class EffortHistory
{
    // Follow only the selected event's execution trees. A retry, review or investigation
    // may still be running. The post-failure count is a subset, not an additional charge.
    internal sealed record Effort
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public bool WorkComplete { get; init; }
        public long Requests { get; init; }
        public long Commands { get; init; }
        public long NonzeroExits { get; init; }
        public long Unsettled { get; init; }
        public long InputTokens { get; init; }
        public long OutputTokens { get; init; }
        public long AfterFirstFailureTokens { get; init; }
        public long ReviewTokens { get; init; }
        public long DiscoveryTokens { get; init; }
        public double ElapsedSeconds { get; init; }
        public double ExecutionSpanSeconds { get; init; }
        public long Stimuli { get; init; }
    }

    internal Effort ExperienceEffort(string? origin, string? task = null) =>
        writer.Task.ExperienceEffort(origin, ReviewPrefix, ReconsiderPrefix, task)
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
            && writer.Brain.CanCompareEffort(item.RunId, item.EventId);

    Effort IEffortHistoryProjection.ExperienceEffort(string? origin, string? task) =>
        ExperienceEffort(origin, task);

    bool IEffortHistoryProjection.CanCompareEffort(BrainReceipt item) =>
        CanCompareEffort(item);
}
