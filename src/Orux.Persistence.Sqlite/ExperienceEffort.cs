using Orux.Core;
using static Orux.Persistence.Sqlite.BrainOperations;
using static Orux.Persistence.Sqlite.DiscoveryCommands;
using static Orux.Persistence.Sqlite.MemoryQueries;

namespace Orux.Persistence.Sqlite;

internal sealed partial class EffortQueries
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
        writer.Task.TaskEvents.ExperienceEffort(origin, ReviewPrefix, ReconsiderPrefix, task)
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

    // Only compare retained operator experiences cited by current, visible procedures.
    // A citation provides context for comparison. It does not prove procedure use.
    internal object[] ProcedureEffort(BrainReceipt item)
    {
        lock (writer.Sync)
        {
            if (item.RunId is not string run || !CanCompareEffort(item))
                return [];
            string? profile = IsDiscovery(item.EventId)
                ? Memory.OriginProfile(run) : Brain.CommandProfile(run) ?? "none";
            return writer.Document.MemoryPresentations.ProcedureEffort(
                       run,
                       ProcedureMemory,
                       profile)
                           .Select(r => (Id: r.Id, Revision: r.Revision, Event: r.Event))
                               .ToList().Select(
                                   x => (object)new
                                   {
                                       id = x.Id,
                                       revision = x.Revision,
                                       effort = ExperienceEffort(x.Event),
                                   }).ToArray();
        }
    }

    internal bool CanCompareEffort(BrainReceipt item) =>
        (IsOperatorEvent(item.EventId) || IsDiscovery(item.EventId))
            && writer.Brain.BrainInbox.ReadCanCompareEffort(item.RunId, item.EventId) != null;
}
