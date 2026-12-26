using Orux.Application;
using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;

namespace Orux.Hosting;

internal sealed class CoordinationRequests(
    ICommandBus commands,
    IQueryBus queries,
    BeliefRevision beliefs)
{
    internal object Coordination(string method, JsonElement data)
    {
        switch (method)
        {
            case "brain/consolidate":
                Fields.Object(data, "topic", "events");
                return beliefs.Consolidate(BeliefTopic(data), data);
            case "brain/review-belief":
                Fields.Object(data, "topic", "id", "decision");
                return commands.Send<ReviewBeliefCommand, object>(
                    new ReviewBeliefCommand(
                        BeliefTopic(data),
                        Fields.Key(BrainFields.Required(data, "id", 32)),
                        BrainFields.Required(data, "decision", 16))).Value;
            case "brain/beliefs":
                Fields.Object(data, "topic", "offset");
                return queries.Get<BeliefsQuery, object[]>(
                    new BeliefsQuery(BeliefTopic(data), Fields.Number(data, "offset", 0))).Value;
            case "brain/reconcile":
                Fields.Object(data, "runId");
                return commands.Send<SubscribeWorkflowCommand, object>(
                    new SubscribeWorkflowCommand(
                        Fields.Key(BrainFields.Required(data, "runId", 128)),
                        null)).Value;
            case "brain/subscribe":
                Fields.Object(data, "runId", "conversationId");
                return commands.Send<SubscribeWorkflowCommand, object>(
                    new SubscribeWorkflowCommand(
                        Fields.Key(BrainFields.Required(data, "runId", 128)),
                        Fields.Key(BrainFields.Required(data, "conversationId", 128)))).Value;
            case "brain/subscriptions":
                Fields.Object(data, "conversationId");
                return queries.Get<WorkflowSubscriptionsQuery, object>(
                    new WorkflowSubscriptionsQuery(
                        Fields.Key(BrainFields.Required(data, "conversationId", 128)))).Value;
            case "brain/promises":
                Fields.Object(data, "id", "offset");
                return queries.Get<PromisesQuery, object[]>(new PromisesQuery(
                    Fields.Text(data, "id", 128), Fields.Number(data, "offset", 0), 100)).Value;
            case "brain/promise":
                Fields.Object(data, "id", "promise", "sourceEventId");
                if (!data.TryGetProperty("promise", out JsonElement proposal))
                    throw new ApiError(422, "invalid_promise");
                return commands.Send<RecordPromiseCommand, object>(
                    new RecordPromiseCommand(
                        PromiseId(data),
                        BrainPromise.Read(proposal),
                        Fields.Text(data, "sourceEventId", 128))).Value;
            case "brain/evaluate":
                Fields.Object(data, "id", "outcome");
                return commands.Send<EvaluatePromiseCommand, object>(
                    new EvaluatePromiseCommand(
                        PromiseId(data),
                        BrainFields.Required(data, "outcome", 16))).Value;
            case "brain/release":
                Fields.Object(data, "id");
                return commands.Send<ReleasePromiseCommand, object>(
                    new ReleasePromiseCommand(PromiseId(data))).Value;
            default:
                throw new ApiError(404, "method_not_found");
        }
    }

    private static string BeliefTopic(JsonElement data) =>
        Fields.Key(BrainFields.Required(data, "topic", 64)).ToLowerInvariant();

    private static string PromiseId(JsonElement data) =>
        Fields.Key(BrainFields.Required(data, "id", 128));
}
