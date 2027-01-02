using System.Text.Json.Nodes;

namespace Orux.Application.Conversations.Queries;

/// <summary>Projects recent local operator exchanges within the workflow byte budget.</summary>
public sealed record ExperienceQuery(BrainReceipt Item, int Bytes) : IQuery<JsonObject>;

internal sealed class ExperienceHandler(IConversationReader reader)
    : ISyncQueryHandler<ExperienceQuery, JsonObject>
{
    /// <inheritdoc />
    public Result<JsonObject> Handle(ExperienceQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        string? route = reader.ReadRoute(item.EventId);
        IEnumerable<RecentTurnsProjection> turns = reader.RecentTurns(
            item.ConversationId,
            route,
            int.MaxValue);
        return Result<JsonObject>.Success(ImmediateContext.Build(turns, route, message.Bytes));
    }
}
