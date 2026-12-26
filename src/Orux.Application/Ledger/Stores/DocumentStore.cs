namespace Orux.Application.Ledger;

internal sealed partial class DocumentStore(LedgerSession writer)
{
    internal DocumentTypesMap DocumentTypes => writer.Storage.Document.DocumentTypes;
    internal DocumentsMap Documents => writer.Storage.Document.Documents;
    internal DocumentVersionsMap DocumentVersions => writer.Storage.Document.DocumentVersions;
    internal LearnedDocumentsMap LearnedDocuments => writer.Storage.Document.LearnedDocuments;
    internal LearningReceiptsMap LearningReceipts => writer.Storage.Document.LearningReceipts;
    internal LearningReadsMap LearningReads => writer.Storage.Document.LearningReads;
    internal LearnedTypesMap LearnedTypes => writer.Storage.Document.LearnedTypes;
    internal DocumentSearchMap DocumentSearch => writer.Storage.Document.DocumentSearch;
    internal DocumentExactMap DocumentExact => writer.Storage.Document.DocumentExact;
    internal MemoryPresentationsMap MemoryPresentations =>
        writer.Storage.Document.MemoryPresentations;
    internal MemoryTermsMap MemoryTerms => writer.Storage.Document.MemoryTerms;
    internal MemoryChallengesMap MemoryChallenges => writer.Storage.Document.MemoryChallenges;
    internal DocumentEmbeddingsMap DocumentEmbeddings => writer.Storage.Document.DocumentEmbeddings;
    internal ApprovedReferencesMap ApprovedReferences => writer.Storage.Document.ApprovedReferences;
    internal ReferenceReadsMap ReferenceReads => writer.Storage.Document.ReferenceReads;
    internal ReferenceCitationsMap ReferenceCitations => writer.Storage.Document.ReferenceCitations;
}
