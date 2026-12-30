using static Orux.Application.Recall.ReminderSelection;
using static Orux.Application.Learning.EffortComparison;
using Orux.Core;

namespace Orux.Application.Recall;

internal sealed class ReminderPresentation(
    IDocumentStore documentData)
{
    internal List<Reminder> Present(
        List<Reminder> matches,
        string run,
        int limit,
        int allowance,
        int available,
        Func<Reminder, ExperienceSummary?> history)
    {
        (int count, int spent) =
            documentData.Present(run)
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
            documentData.Present(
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
