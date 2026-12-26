namespace Orux.Persistence.Sqlite;

internal sealed class DocumentStore(SqliteWriteContext db)
{
    internal DocumentTypesMap DocumentTypes { get; } = new(db);
    internal DocumentsMap Documents { get; } = new(db);
    internal DocumentVersionsMap DocumentVersions { get; } = new(db);
    internal LearnedDocumentsMap LearnedDocuments { get; } = new(db);
    internal LearningReceiptsMap LearningReceipts { get; } = new(db);
    internal LearningReadsMap LearningReads { get; } = new(db);
    internal LearnedTypesMap LearnedTypes { get; } = new(db);
    internal DocumentSearchMap DocumentSearch { get; } = new(db);
    internal DocumentExactMap DocumentExact { get; } = new(db);
    internal MemoryPresentationsMap MemoryPresentations { get; } = new(db);
    internal MemoryTermsMap MemoryTerms { get; } = new(db);
    internal MemoryChallengesMap MemoryChallenges { get; } = new(db);
    internal DocumentEmbeddingsMap DocumentEmbeddings { get; } = new(db);
    internal ApprovedReferencesMap ApprovedReferences { get; } = new(db);
    internal ReferenceReadsMap ReferenceReads { get; } = new(db);
    internal ReferenceCitationsMap ReferenceCitations { get; } = new(db);
}
