using static Orux.Persistence.Sqlite.MemoryRecallIndex;
using Orux.Application;
using System.Text.Json.Serialization;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.DiscoveryCycle;
using static Orux.Persistence.Sqlite.EffortHistory;
using static Orux.Persistence.Sqlite.ReflectionEvidence;

namespace Orux.Persistence.Sqlite;

internal sealed partial class MemoryRecallIndex
{
    internal sealed record Reminder(string Id, long Revision, string Scope, string Cue)
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Expectation { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ReconsiderWhen { get; init; }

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
    internal List<Reminder> Reminders(BrainReceipt item, string situation, int available)
    {
        lock (writer.Sync)
        {
            if (available <= 0 || item.RunId == null || string.IsNullOrWhiteSpace(situation))
                return [];
            (BrainReceipt current, BrainSettings settings, bool external) = writer.Queries.Get<
                ActivationQuery,
                (BrainReceipt Item, BrainSettings Settings, bool External)>(
                    new ActivationQuery(item.RunId)).Value;
            if (external || current.EventId != item.EventId || settings.RecallLimit <= 0)
                return [];
            if (!IsOperatorEvent(item.EventId) && !IsDiscovery(item.EventId))
                return [];
            string[] words = Words(situation).Take(128).ToArray();
            if (words.Length == 0 || writer.Document.MemoryTerms.ReadReminders() == null)
                return [];
            string profile = IsDiscovery(item.EventId)
                ? OriginProfile(item.RunId) : Profiles.CommandProfile(item.RunId) ?? "none";
            int allowance = Math.Min(EvidenceBudget / 8, 1024);
            List<Reminder> matches = Associated(words, profile, item.RunId);
            if (matches.Count == 0)
                return [];
            string? origin = IsDiscovery(item.EventId)
                ? Discovery.DiscoveryOrigin(item.EventId) : item.EventId;
            return writer.Commands.Send<RemindersCommand, List<Reminder>>(
            new RemindersCommand(
                item,
                available,
                matches,
                settings,
                allowance,
                origin,
                profile)).Value;
        }
    }

    // Discovery uses the environment of the original event, never its own command authority.
    internal string OriginProfile(string run) =>
        writer.Discovery.DiscoveryItems.ReadOriginProfile(run) as string ?? "none";

    private List<Reminder> Associated(string[] words, string profile, string run) =>
        writer.Document.MemoryTerms.Associated(
                                JsonSerializer.Serialize(words.Distinct()),
                                " " + string.Join(' ', words) + " ",
                                profile,
                                ProcedureMemory,
                                run).Select(r => new Reminder(r.Id, r.Revision, r.Title, r.Content)
                                {
                                    Expectation = r.Expectation,
                                    ReconsiderWhen = r.ReconsiderWhen,
                                }).ToList();

    internal List<Reminder> Present(
        List<Reminder> matches,
        string run,
        int limit,
        int allowance,
        int available,
        Func<Reminder, ExperienceSummary?> history)
    {
        (int count, int spent) =
            writer.Document.MemoryPresentations.Present(run)
                .Select(r => (r.Count, r.Bytes)).Single();
        // Reserve the JSON property, brackets and separators once per response.
        const int overhead = 24;
        int remaining = Math.Min(available, allowance - spent) - overhead;
        List<Reminder> selected = [];
        foreach (Reminder candidate in matches.DistinctBy(
            m => (m.Scope, m.Cue, m.Expectation, m.ReconsiderWhen)))
        {
            if (count + selected.Count >= limit)
                break;
            Reminder enriched = candidate with { CitedExperience = history(candidate) };
            Reminder match = enriched.Fit(remaining - 1);
            int bytes = Capacity.SerializedSize(match);
            if (bytes + 1 > remaining)
                continue;
            writer.Document.MemoryPresentations.InsertPresent(
                run,
                match.Id,
                match.Revision,
                bytes + 1 + (selected.Count == 0 ? overhead : 0));
            remaining -= bytes + 1;
            selected.Add(match);
        }
        return selected;
    }
}

internal sealed record RemindersCommand(
    BrainReceipt Item,
    int Available,
    List<Reminder> Matches,
    BrainSettings Settings,
    int Allowance,
    string? Origin,
    string Profile)
    : ICommand<List<Reminder>>;

internal sealed class RemindersHandler(
    EffortHistory Effort,
    MemoryRecallIndex ledger)
    : CommandHandler<RemindersCommand, List<Reminder>>
{
    /// <inheritdoc />
    protected override List<Reminder> Execute(RemindersCommand message)
    {
        return ledger.Present(
                message.Matches,
                message.Item.RunId ?? throw new InvalidOperationException("missing_run"),
                message.Settings.RecallLimit,
                message.Allowance,
                message.Available,
                cue => Effort.CitedHistory(cue, message.Origin, message.Profile));
    }
}
