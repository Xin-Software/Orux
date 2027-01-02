namespace Orux.Application.Brain.Queries;

internal static class FocusLookup
{
    internal static (string Id, string Objective) Focus(
        this IConversationReader reader,
        BrainReceipt item) =>
        reader.RouteFocus(item.EventId).Select(r => (r.Focus, r.Objective)).Single();
}
