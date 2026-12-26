using Orux.Application;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.DiscoveryCycle;
using static Orux.Persistence.Sqlite.MemoryRecallIndex;

namespace Orux.Persistence.Sqlite;

internal sealed partial class EffortHistory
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

    internal bool CanCompareEffort(BrainReceipt item) =>
        (IsOperatorEvent(item.EventId) || IsDiscovery(item.EventId))
            && writer.Brain.BrainInbox.ReadCanCompareEffort(item.RunId, item.EventId) != null;
}

internal sealed record ProcedureEffortQuery(BrainReceipt Item)
    : IQuery<object[]>;

internal sealed class ProcedureEffortHandler(
    SqliteWriteContext writer,
    EffortHistory ledger)
    : QueryHandler<ProcedureEffortQuery, object[]>
{
    /// <inheritdoc />
    protected override object[] Execute(ProcedureEffortQuery message)
    {
        BrainReceipt item = message.Item;
        lock (writer.Sync)
        {
            if (item.RunId is not string run || !ledger.CanCompareEffort(item))
                return [];
            string? profile = IsDiscovery(item.EventId)
                ? ledger.Memory.OriginProfile(run) : ledger.Profiles.CommandProfile(run) ?? "none";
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
                                       effort = ledger.ExperienceEffort(x.Event),
                                   }).ToArray();
        }
    }
}
