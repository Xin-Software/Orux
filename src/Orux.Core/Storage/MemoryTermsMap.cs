namespace Orux.Core.Storage;

internal abstract class MemoryTermsMap
{
    internal sealed class AssociatedRow
    {
        internal string? Expectation { get; init; }
        internal string? ReconsiderWhen { get; init; }
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Title { get; init; } = null!;
        internal string Content { get; init; } = null!;
    }

    internal abstract List<AssociatedRow> Associated(
        string terms,
        string phrase,
        string profile,
        string procedureMemory,
        string run);
    internal abstract long? ReadReminders();
    internal abstract int InsertIndexAssociations(string word, string phrase, string documentId);
}
