using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class HistoryRecords(
    AttentionCommands focus,
    WorkflowCalls calls,
    Commitments commitments,
    EffortQueries effortQueries,
    EvidenceQueries evidence,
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
        AttentionCommands.HistoryPage page = focus.ContextHistory(
            id.GetValue<string>(),
            pendingOnly: true,
            current: item);
        object? current = focus.CurrentExperience(item, page);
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
                    evidence.ReflectionEvidence(page, current == null ? null : item),
                comparison = effortQueries.RelatedExperiences(item, request),
                review = current == null ? null : commitments.ReviewDetails(item.EventId),
                evaluation = current == null ? null : (string?)request["evaluation"],
                explanation = current == null ? null : (string?)request["reply"],
                memories = memories.Items.Take(settings.RecallLimit),
                obligations = calls.OutstandingObligations(),
            });
    }
}
