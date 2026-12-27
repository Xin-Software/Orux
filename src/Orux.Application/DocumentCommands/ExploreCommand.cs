using static Orux.Application.Ledger.ReferenceCollection;
using System.Text.Json.Nodes;
using Orux.Core;
using static Orux.Application.Ledger.DocumentLibrary;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.DocumentCommands;

/// <summary>Requests the explore operation.</summary>
public sealed record ExploreCommand(
    string Run,
    BrainReceipt Item,
    JsonObject Request)
    : ICommand<object>;

internal sealed class ExploreHandler(
    DocumentTables documentTables,
    ReferenceCollection ledger)
    : ICommandHandler<ExploreCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ExploreCommand message, CancellationToken cancellation)
    {
        JsonObject request = message.Request;
        RequireResearch(message.Item);
        string topic = (string?)request["topic"] ?? "";
        if (topic.Length is 0 or > 128 || request.ToJsonString().Length > 2048)
            throw new ApiError(422, "invalid_topic");
        string[] words = DocumentWords().Matches(topic)
            .Select(m => m.Value).Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToArray();
        if (words.Length == 0)
            throw new ApiError(422, "invalid_topic");
        // Only topic tokens enter this local lookup. Never forward a context to a source.
        string terms = string.Join(" OR ", words.Select(word => $"\"{word}\""));
        int offset = (int?)request["offset"] ?? 0;
        if (offset is < 0 or >= 64)
            throw new ApiError(422, "invalid_offset");
        string now = Now();
        var claims = documentTables.ApprovedReferences.Explore(
                         terms,
                         offset,
                         Guid.NewGuid().ToString("N")).Select(r => new
                         {
                             reference = Citation(r.Id, r.Revision, r.Version, now),
                             excerpt = r.Excerpt,
                             truncated = r.Truncated,
                         }).ToList();
        foreach (var claim in claims)
            ledger.RegisterRead(message.Run, message.Item.RunId!, claim.reference);
        return Result<object>.Success(new { topic, questions = request["questions"], claims });
    }
}
