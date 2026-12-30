using static Orux.Application.Recall.ReminderSelection;
using static Orux.Application.Learning.EffortComparison;
using Orux.Core;
using System.Text.Json;

namespace Orux.Application.Learning;

internal sealed class ExperienceSources(
    IDocumentReader documentData,
    EffortHistoryReader effortReader,
    IConversationReader conversationData)
{
    internal ExperienceSummary? CitedHistory(Reminder cue, string? origin, string profile)
    {
        return SummariseExperience(
            documentData.CitedHistory(cue.Id, cue.Revision, origin, profile)
                .Select(r => r.Event).ToList()
                .Select(id => effortReader.ExperienceEffort(id))
                .Where(HasMeasuredWork)
                .ToArray());
    }

    internal string[] DiscoverySources(
        Discovery change,
        string[] events,
        bool requireCurrent = true)
    {
        if (change.Sources is not { } selection)
            return events;
        if (selection.Length is 0 or > 32 || (requireCurrent && !selection.Intersect(events).Any()))
            throw new ApiError(422, "invalid_evidence");
        string[] prior = selection.Except(events).ToArray();
        if (conversationData.ReadDiscoverySources(
                JsonSerializer.Serialize(prior)) is not long count || count != prior.Length)
            throw new ApiError(422, "invalid_evidence");
        return selection.Distinct().ToArray();
    }
}
