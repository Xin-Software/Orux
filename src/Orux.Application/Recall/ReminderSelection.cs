using static Orux.Application.Learning.EffortComparison;
using static Orux.Application.Exploration.DiscoveryEvents;
using static Orux.Application.Recall.CueIndex;
using Orux.Core;
using System.Text.Json.Serialization;
using System.Text.Json;
using static Orux.Application.Brain.BrainInbox;
using static Orux.Application.Learning.ReflectionEvidence;

namespace Orux.Application.Recall;

/// <summary>Selects relevant reminders for a new stimulus.</summary>
public sealed class ReminderSelection
{
    private readonly ICommandBus commands;
    private readonly IDocumentStore documentData;
    private readonly IQueryBus queries;
    private readonly ILedgerSynchronization synchronization;
    private readonly BrainProfiles Profiles;
    private readonly DiscoveryQueue discoveryQueue;
    private readonly IDiscoveryReader discoveryData;

    internal ReminderSelection(
        ICommandBus commands,
        IDocumentStore documentData,
        IQueryBus queries,
        ILedgerSynchronization synchronization,
        BrainProfiles Profiles,
        DiscoveryQueue discoveryQueue,
        IDiscoveryReader discoveryData)
    {
        this.commands = commands;
        this.documentData = documentData;
        this.queries = queries;
        this.synchronization = synchronization;
        this.Profiles = Profiles;
        this.discoveryQueue = discoveryQueue;
        this.discoveryData = discoveryData;
    }

    /// <summary>Carries reminder data.</summary>
    public sealed record Reminder(string Id, long Revision, string Scope, string Cue)
    {
        /// <summary>Gets the expectation.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Expectation { get; init; }

        /// <summary>Gets the reconsider when.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ReconsiderWhen { get; init; }

        /// <summary>Gets the cited experience.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ExperienceSummary? CitedExperience { get; init; }

        internal Reminder Fit(int bytes)
        {
            if (Capacity.SerializedSize(this) <= bytes)
                return this;
            // Do not truncate a condition or strip a qualification from an expectation.
            Reminder compact = this with { Expectation = null, ReconsiderWhen = null };
            if (Capacity.SerializedSize(compact) <= bytes)
                return compact;
            return compact with { CitedExperience = null };
        }
    }

    // A presentation records selection only. It cannot authorise a revision or prove use.
    /// <summary>Lists reminders.</summary>
    public List<Reminder> Reminders(BrainReceipt item, string situation, int available)
    {
        lock (synchronization.Sync)
        {
            if (available <= 0 || item.RunId == null || string.IsNullOrWhiteSpace(situation))
                return [];
            (BrainReceipt current, BrainSettings settings, bool external) = queries.Get<
                ActivationQuery,
                (BrainReceipt Item, BrainSettings Settings, bool External)>(
                    new ActivationQuery(item.RunId)).Require();
            if (external || current.EventId != item.EventId || settings.RecallLimit <= 0)
                return [];
            if (!IsOperatorEvent(item.EventId) && !IsDiscovery(item.EventId))
                return [];
            string[] words = Words(situation).Take(128).ToArray();
            if (words.Length == 0 || !documentData.HasMemoryTerms())
                return [];
            string profile = IsDiscovery(item.EventId)
                ? OriginProfile(item.RunId) : Profiles.CommandProfile(item.RunId) ?? "none";
            int allowance = Math.Min(EvidenceBudget / 8, 1024);
            List<Reminder> matches = Associated(words, profile, item.RunId);
            if (matches.Count == 0)
                return [];
            string? origin = IsDiscovery(item.EventId)
                ? discoveryQueue.DiscoveryOrigin(item.EventId) : item.EventId;
            return commands.Send<RemindersCommand, List<Reminder>>(
            new RemindersCommand(
                item,
                available,
                matches,
                settings,
                allowance,
                origin,
                profile)).Require();
        }
    }

    // Discovery uses the environment of the original event, never its own command authority.
    internal string OriginProfile(string run) =>
        discoveryData.ReadOriginProfile(run) ?? "none";

    private List<Reminder> Associated(string[] words, string profile, string run) =>
        documentData.Associated(
                                JsonSerializer.Serialize(words.Distinct()),
                                " " + string.Join(' ', words) + " ",
                                profile,
                                ProcedureMemory,
                                run).Select(r => new Reminder(r.Id, r.Revision, r.Title, r.Content)
                                {
                                    Expectation = r.Expectation,
                                    ReconsiderWhen = r.ReconsiderWhen,
                                }).ToList();
}
