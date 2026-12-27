namespace Orux.Core.Storage;

/// <summary>Defines storage operations for memory terms.</summary>
public abstract class MemoryTermsMap
{
    /// <summary>Projects associated data from memory terms.</summary>
    public sealed class AssociatedRow
    {
        /// <summary>Gets the expectation.</summary>
        public string? Expectation { get; init; }
        /// <summary>Gets the reconsider when.</summary>
        public string? ReconsiderWhen { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the title.</summary>
        public string Title { get; init; } = null!;
        /// <summary>Gets the content.</summary>
        public string Content { get; init; } = null!;
    }

    /// <summary>Returns associated for memory terms.</summary>
    public abstract List<AssociatedRow> Associated(
        string terms,
        string phrase,
        string profile,
        string procedureMemory,
        string run);
    /// <summary>Reads memory terms data for reminders.</summary>
    public abstract long? ReadReminders();
    /// <summary>Inserts memory terms data for index associations.</summary>
    public abstract int InsertIndexAssociations(string word, string phrase, string documentId);
}
