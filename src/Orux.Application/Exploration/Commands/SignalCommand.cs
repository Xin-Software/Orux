using static Orux.Application.Exploration.DiscoverySignals;
using System.Text.Json.Nodes;

namespace Orux.Application.Exploration.Commands;

internal sealed record SignalCommand(
    BrainReceipt Item,
    JsonObject Request,
    string Id,
    string Relevance)
    : ICommand<object>;

internal sealed class SignalHandler(
    LearningReads learningReads,
    IDocumentReader documents,
    IDiscoveryStore discoveryStore)
    : ISyncCommandHandler<SignalCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(SignalCommand message, CancellationToken cancellation)
    {
        StoredDocument doc = documents.RequireDocument("local", message.Id, null);
        if (!HasSupport(doc) || !learningReads.ReadRevision(message.Item, doc)
            || doc.Revision != (long?)message.Request["revision"])
            throw new ApiError(409, "evidence_conflict");
        int added = discoveryStore.Signal(
                        message.Item.Text,
                        message.Id,
                        doc.Revision,
                        message.Relevance);
        return Result<object>.Success(new { added });
    }
}
