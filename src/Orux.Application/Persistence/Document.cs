using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Persistence;

/// <summary>Reads document projections.</summary>
public interface IDocumentReader
{
    /// <summary>Reads document types data for add type.</summary>
    object? ReadAddType(string owner, string name);
    /// <summary>Reads document types data for document type.</summary>
    DocumentDefinition? ReadDocumentType(string owner, string name, long version);
    /// <summary>Reads document types data for ensure personal type.</summary>
    object? ReadEnsurePersonalType(string name);
    /// <summary>Returns match documents for documents.</summary>
    List<string> MatchDocuments(
        string owner,
        bool personal,
        string? name,
        string terms);
    /// <summary>Returns match documents identifier for documents.</summary>
    List<string> MatchDocumentsId(
        string owner,
        bool personal,
        string? name,
        string query);
    /// <summary>Returns next embedding for documents.</summary>
    List<NextEmbeddingProjection> NextEmbedding(string owner, string model);
    /// <summary>Returns pending discoveries for documents.</summary>
    List<PendingDiscoveriesProjection> PendingDiscoveries(
        string findingType,
        int pageLimit);
    /// <summary>Reads documents data for check forecast procedure.</summary>
    long? ReadCheckForecastProcedure(
        string procedureMemory,
        string procedureId,
        long revision,
        string run,
        string profile);
    /// <summary>Reads documents data for current document.</summary>
    object? ReadCurrentDocument(
        string owner,
        bool personal,
        string? name,
        string id);
    /// <summary>Reads documents data for document.</summary>
    StoredDocument? ReadDocument(string owner, string id, long? revision);
    /// <summary>Returns cited history for learned documents.</summary>
    List<CitedHistoryProjection> CitedHistory(
        string cueId,
        long revision,
        string? origin,
        string profile);
    /// <summary>Returns replay learning for learned documents.</summary>
    List<ReplayLearningProjection> ReplayLearning(
        string activation,
        string operation);
    /// <summary>Reads learning receipts data for replay learning.</summary>
    object? ReadReplayLearning(string activation, string operation);
    /// <summary>Reads learning reads data for revision.</summary>
    long? ReadRevision(string? runId, string documentId, long revision);
    /// <summary>Checks for matching name records in learned types.</summary>
    long? HasName(string name);
    /// <summary>Returns discovery view for memory presentations.</summary>
    List<MemoryPresentationsDiscoveryViewProjection> DiscoveryView(string run);
    /// <summary>Returns present for memory presentations.</summary>
    List<PresentProjection> Present(string run);
    /// <summary>Returns procedure effort for memory presentations.</summary>
    List<ProcedureEffortProjection> ProcedureEffort(
        string run,
        string procedureMemory,
        string profile);
    /// <summary>Returns associated for memory terms.</summary>
    List<AssociatedProjection> Associated(
        string terms,
        string phrase,
        string profile,
        string procedureMemory,
        string run);
    /// <summary>Reads memory terms data for reminders.</summary>
    long? ReadReminders();
    /// <summary>Reads document embeddings data for rank documents.</summary>
    object? ReadRankDocuments();
    /// <summary>Reads document embeddings data for vectors.</summary>
    List<VectorsProjection> ReadVectors(
        string owner,
        bool personal,
        string? name,
        string model,
        long cursor,
        long last);
    /// <summary>Returns count for approved references.</summary>
    long Count();
    /// <summary>Returns explore for approved references.</summary>
    List<ExploreProjection> Explore(
        string terms,
        int offset,
        string marker);
    /// <summary>Reads approved references data for research.</summary>
    long? ReadResearch();
    /// <summary>Returns references for approved references.</summary>
    List<ReferencesProjection> References();
    /// <summary>Returns research sources for approved references.</summary>
    List<ResearchSourcesProjection> ResearchSources(
        string run,
        string root);
    /// <summary>Counts run.</summary>
    object? CountRun(string run);
    /// <summary>Reads reference reads data for citation.</summary>
    List<CitationProjection> ReadCitation(string root, string reference);
}

/// <summary>Persists document changes in the command transaction.</summary>
public interface IDocumentStore : IDocumentReader
{
    /// <summary>Inserts learned documents data for learn document.</summary>
    int InsertLearnDocument(
        string documentId,
        long revision,
        string activation,
        string evidence,
        string batch);
    /// <summary>Inserts learning receipts data for replay learning.</summary>
    int InsertReplayLearning(string activation, string operation, string digest);
    /// <summary>Inserts learning reads data for record learning reads.</summary>
    int InsertRecordLearningReads(string run, string documentId, long revision);
    /// <summary>Inserts learned types data for learn type.</summary>
    int InsertLearnType(string name, string origin);
    /// <summary>Inserts memory presentations data for present.</summary>
    int InsertPresent(string run, string matchId, long revision, int bytes);
    /// <summary>Inserts memory terms data for index associations.</summary>
    int IndexTerm(string word, string phrase, string documentId);
    /// <summary>Inserts memory challenges data for index associations.</summary>
    int IndexChallenge(string target, string source);
    /// <summary>Updates document embeddings data for finish embedding.</summary>
    int UpdateFinishEmbedding(
        string jobId,
        long revision,
        string hash,
        string model,
        string? vector);
    /// <summary>Deletes approved references data for approve reference.</summary>
    int DeleteApproveReference(string id, long revision);
    /// <summary>Deletes approved references data for check collection size.</summary>
    int DeleteCheckCollectionSize();
    /// <summary>Inserts approved references data for approve reference.</summary>
    int InsertApproveReference(string id, long revision);
    /// <summary>Inserts reference reads data for register read.</summary>
    int InsertRegisterRead(
        string run,
        string root,
        string sourceId,
        long revision,
        string retrieved);
    /// <summary>Updates reference reads data for research.</summary>
    int UpdateResearch(string run);
    /// <summary>Inserts reference citations data for cite.</summary>
    int InsertCite(string resultId, long revision, string citations);

    /// <summary>Persists the validated definition.</summary>
    void SaveDefinition(string owner, DocumentDefinition definition);

    /// <summary>Reconstitutes the latest visible revision.</summary>
    Document? Load(string owner, string id);

    /// <summary>Writes one revision and updates the search indexes together.</summary>
    void Save(
        string owner,
        Document document,
        JsonElement payload,
        DocumentLink[] links,
        DocumentIndex? index,
        string? model);

    /// <summary>Removes the document and its search entry.</summary>
    bool Forget(Document document);
}
