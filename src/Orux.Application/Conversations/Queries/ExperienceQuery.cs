using System.Text.Json.Nodes;

namespace Orux.Application.Conversations.Queries;

/// <summary>Projects recent local operator exchanges within the workflow byte budget.</summary>
public sealed record ExperienceQuery(BrainReceipt Item, int Bytes) : IQuery<JsonObject>;

internal sealed class ExperienceHandler(IConversationReader reader, IGraphReader graph)
    : ISyncQueryHandler<ExperienceQuery, JsonObject>
{
    /// <inheritdoc />
    public Result<JsonObject> Handle(ExperienceQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        string? route = reader.ReadRoute(item.EventId);
        GraphMemory? summary = route == null ? graph.LatestSummary(item.ConversationId) : null;
        IEnumerable<RecentTurnsProjection> turns = reader.RecentTurns(
            item.ConversationId,
            route,
            summary?.Sources ?? []);
        JsonObject result = ImmediateContext.Build(turns, route, message.Bytes);
        return Result<JsonObject>.Success(result);
    }
}
