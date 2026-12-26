using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class CoordinationRequests(
    BeliefCommands beliefs,
    WorkflowCalls calls,
    Commitments commitments,
    DocumentQueries documentQueries)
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
                return beliefs.ReviewBelief(
                    BeliefTopic(data),
                    Fields.Key(BrainFields.Required(data, "id", 32)),
                    BrainFields.Required(data, "decision", 16));
            case "brain/beliefs":
                Fields.Object(data, "topic", "offset");
                return beliefs.Beliefs(BeliefTopic(data), Fields.Number(data, "offset", 0));
            case "brain/reconcile":
                Fields.Object(data, "runId");
                return calls.SubscribeWorkflow(
                    Fields.Key(BrainFields.Required(data, "runId", 128)),
                    null);
            case "brain/subscribe":
                Fields.Object(data, "runId", "conversationId");
                return calls.SubscribeWorkflow(
                    Fields.Key(BrainFields.Required(data, "runId", 128)),
                    Fields.Key(BrainFields.Required(data, "conversationId", 128)));
            case "brain/subscriptions":
                Fields.Object(data, "conversationId");
                return calls.WorkflowSubscriptions(
                    Fields.Key(BrainFields.Required(data, "conversationId", 128)));
            case "brain/promises":
                Fields.Object(data, "id", "offset");
                return documentQueries.Records.List(
                    new(Protocol.Owner),
                    new(Fields.Number(data, "offset", 0), Fields.Text(data, "id", 128)));
            case "brain/promise":
                Fields.Object(data, "id", "promise", "sourceEventId");
                if (!data.TryGetProperty("promise", out JsonElement proposal))
                    throw new ApiError(422, "invalid_promise");
                return commitments.RecordPromise(
                    PromiseId(data),
                    BrainPromise.Read(proposal),
                    Fields.Text(data, "sourceEventId", 128));
            case "brain/evaluate":
                Fields.Object(data, "id", "outcome");
                return commitments.EvaluatePromise(
                    PromiseId(data),
                    BrainFields.Required(data, "outcome", 16));
            case "brain/release":
                Fields.Object(data, "id");
                return commitments.ReleasePromise(PromiseId(data));
            default:
                throw new ApiError(404, "method_not_found");
        }
    }

    private static string BeliefTopic(JsonElement data) =>
        Fields.Key(BrainFields.Required(data, "topic", 64)).ToLowerInvariant();

    private static string PromiseId(JsonElement data) => Fields.Key(BrainFields.Required(data, "id", 128));
}
