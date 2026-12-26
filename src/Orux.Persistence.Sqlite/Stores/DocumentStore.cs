namespace Orux.Persistence.Sqlite;

internal sealed partial class DocumentStore(SqliteWriteContext writer)
{
    internal Orux.Application.IQueryBus Queries => writer.Queries;

    internal DocumentTypesMap DocumentTypes { get; } = new(writer);
    internal DocumentsMap Documents { get; } = new(writer);
    internal DocumentVersionsMap DocumentVersions { get; } = new(writer);
    internal LearnedDocumentsMap LearnedDocuments { get; } = new(writer);
    internal LearningReceiptsMap LearningReceipts { get; } = new(writer);
    internal LearningReadsMap LearningReads { get; } = new(writer);
    internal LearnedTypesMap LearnedTypes { get; } = new(writer);
    internal DocumentSearchMap DocumentSearch { get; } = new(writer);
    internal DocumentExactMap DocumentExact { get; } = new(writer);
    internal MemoryPresentationsMap MemoryPresentations { get; } = new(writer);
    internal MemoryTermsMap MemoryTerms { get; } = new(writer);
    internal MemoryChallengesMap MemoryChallenges { get; } = new(writer);
    internal DocumentEmbeddingsMap DocumentEmbeddings { get; } = new(writer);
    internal ApprovedReferencesMap ApprovedReferences { get; } = new(writer);
    internal ReferenceReadsMap ReferenceReads { get; } = new(writer);
    internal ReferenceCitationsMap ReferenceCitations { get; } = new(writer);

    internal void Initialize() => writer.Execute(
        """
        CREATE TABLE IF NOT EXISTS document_types(
            owner TEXT, name TEXT, version INTEGER, definition TEXT NOT NULL,
            PRIMARY KEY(owner,name,version)
        );
        CREATE TABLE IF NOT EXISTS documents(
            rowid INTEGER PRIMARY KEY, id TEXT UNIQUE, owner TEXT NOT NULL,
            run TEXT NOT NULL REFERENCES runs(id),
            name TEXT NOT NULL, revision INTEGER NOT NULL, hash TEXT NOT NULL,
            personal INTEGER NOT NULL
        );
        CREATE INDEX IF NOT EXISTS document_sources ON documents(owner,run);
        CREATE TABLE IF NOT EXISTS document_versions(
            id TEXT REFERENCES documents(id) ON DELETE CASCADE, revision INTEGER,
            version INTEGER NOT NULL, payload TEXT NOT NULL, links TEXT NOT NULL,
            created TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, PRIMARY KEY(id,revision)
        );
        CREATE TABLE IF NOT EXISTS learned_documents(
            id TEXT,revision INTEGER,activation TEXT REFERENCES brain_inbox(event),
            evidence TEXT NOT NULL,batch TEXT NOT NULL,PRIMARY KEY(id,revision),
            FOREIGN KEY(id,revision) REFERENCES document_versions(id,revision) ON DELETE CASCADE
        );
        CREATE INDEX IF NOT EXISTS learned_batches ON learned_documents(activation,batch);
        CREATE TABLE IF NOT EXISTS learning_receipts(
            activation TEXT REFERENCES brain_inbox(event), operation TEXT NOT NULL,
            digest TEXT NOT NULL,PRIMARY KEY(activation,operation)
        );
        CREATE TABLE IF NOT EXISTS learning_reads(
            run TEXT REFERENCES runs(id),id TEXT,revision INTEGER,PRIMARY KEY(run,id,revision),
            FOREIGN KEY(id,revision) REFERENCES document_versions(id,revision) ON DELETE CASCADE
        );
        CREATE TABLE IF NOT EXISTS learned_types(
            name TEXT PRIMARY KEY,origin TEXT REFERENCES brain_inbox(event)
        );
        CREATE VIRTUAL TABLE IF NOT EXISTS document_search USING fts5(content);
        CREATE TABLE IF NOT EXISTS document_exact(
            id TEXT REFERENCES documents(id) ON DELETE CASCADE, value TEXT, PRIMARY KEY(id,value)
        );
        CREATE INDEX IF NOT EXISTS exact_values ON document_exact(value,id);
        CREATE TABLE IF NOT EXISTS memory_presentations(
            run TEXT REFERENCES runs(id),id TEXT,revision INTEGER,bytes INTEGER,
            PRIMARY KEY(run,id,revision),
            FOREIGN KEY(id,revision) REFERENCES document_versions(id,revision) ON DELETE CASCADE
        ) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS memory_terms(
            word TEXT,phrase TEXT,id TEXT REFERENCES documents(id) ON DELETE CASCADE,
            PRIMARY KEY(word,phrase,id)) WITHOUT ROWID;
        CREATE INDEX IF NOT EXISTS terms_by_document ON memory_terms(id);
        CREATE TABLE IF NOT EXISTS memory_challenges(
            target TEXT REFERENCES documents(id) ON DELETE CASCADE,
            source TEXT REFERENCES documents(id) ON DELETE CASCADE,
            PRIMARY KEY(target,source)) WITHOUT ROWID;
        CREATE INDEX IF NOT EXISTS challenges_by_source ON memory_challenges(source);
        CREATE TRIGGER IF NOT EXISTS invalidate_memory AFTER UPDATE OF revision ON documents
        BEGIN
            DELETE FROM memory_terms WHERE id=NEW.id;
            DELETE FROM memory_challenges WHERE source=NEW.id;
        END;
        CREATE TABLE IF NOT EXISTS document_embeddings(
            id TEXT PRIMARY KEY REFERENCES documents(id) ON DELETE CASCADE,
            revision INTEGER NOT NULL, hash TEXT NOT NULL, model TEXT NOT NULL,
            input TEXT NOT NULL, attempts INTEGER NOT NULL DEFAULT 0, vector TEXT
        );
        """);
}
