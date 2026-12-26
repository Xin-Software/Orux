using Orux.Application;
using static Orux.Persistence.Sqlite.ConversationAttention;
using Orux.Core;
using Orux.Persistence.Sqlite;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class HistoryRecords(
    IQueryBus queries,
    PromiseLedger commitments,
    DocumentRequests documents)
{
    internal async Task<string> History(
        BrainReceipt item,
        JsonObject request,
        BrainSettings settings,
        CancellationToken cancellation)
    {
        if (request["reflect"] is not { } id)
            return "";
        ConversationAttention.HistoryPage page = queries.Get<ContextHistoryQuery, HistoryPage>(
            new ContextHistoryQuery(
                id.GetValue<string>(),
                PendingOnly: true,
                Current: item,
                After: 0,
                Archive: false)).Value;
        object? current = queries.Get<CurrentExperienceQuery, object?>(
            new CurrentExperienceQuery(item, page)).Value;
        DocumentMatches memories = settings.RecallLimit == 0 ? new([], false)
            : await documents.RecallPersonal(RecordJson.Query(page.Objective), cancellation);
        return RecordJson.Encode(
            new
            {
                stage = "reflection",
                source = "reflection",
                message = page.Objective,
                context = page,
                current,
                observations =
                    queries.Get<ReflectionEvidenceQuery, object>(
                        new ReflectionEvidenceQuery(page, current == null ? null : item)).Value,
                comparison = queries.Get<RelatedExperiencesQuery, object?>(
                    new RelatedExperiencesQuery(item, request)).Value,
                review = current == null ? null : commitments.ReviewDetails(item.EventId),
                evaluation = current == null ? null : (string?)request["evaluation"],
                explanation = current == null ? null : (string?)request["reply"],
                memories = memories.Items.Take(settings.RecallLimit),
                obligations = queries.Get<OutstandingObligationsQuery, object>(
                    new OutstandingObligationsQuery(Thread: null, Limit: 32)).Value,
            });
    }
}
