using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed class DocumentStore(SqliteWriteContext writer)
{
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

    internal DocumentDefinition DefineDocument(string owner, DocumentDefinition definition) =>
        writer.Write(() => AddType(owner, definition));

    internal DocumentDefinition AddType(string owner, DocumentDefinition definition)
    {
        definition.Compile();
        long next = (long)DocumentTypes.ReadAddType(owner, definition.Name)!;
        if (next != definition.Version)
            throw new ApiError(409, "definition_conflict");
        DocumentTypes.InsertAddType(
            owner,
            definition.Name,
            next,
            JsonSerializer.Serialize(definition));
        return definition;
    }

    internal DocumentDefinition DocumentType(string owner, string name, long version)
    {
        lock (writer.Sync)
        {
            string body =
                DocumentTypes.ReadDocumentType(owner, name, version) as string
                    ?? throw new ApiError(404, "unknown_definition");
            return JsonSerializer.Deserialize<DocumentDefinition>(body)!;
        }
    }

    internal StoredDocument SaveDocument(
        string owner,
        DocumentEdit edit,
        bool migrate,
        string? model) => writer.Write(() => WriteDocument(owner, edit, migrate, model));

    internal StoredDocument WriteDocument(
        string owner,
        DocumentEdit edit,
        bool migrate,
        string? model)
    {
        DocumentDefinition type = DocumentType(owner, edit.Name, edit.Version);
        type.Compile().Validate(edit.Payload);
        string id = edit.Id ?? Guid.NewGuid().ToString("N");
        DocumentLink[] links = edit.Links ?? [];
        CheckLinks(owner, id, links);
        string payload = edit.Payload.GetRawText();
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        long revision = edit.ExpectedRevision + 1;
        if (edit.Id == null)
        {
            if (migrate || edit.ExpectedRevision != 0)
                throw new ApiError(409, "document_conflict");
            AddDocument(owner, id, edit, hash);
        }
        else
            ReviseDocument(owner, edit, migrate, hash);
        DocumentVersions.InsertWriteDocument(
            id,
            revision,
            edit.Version,
            payload,
            JsonSerializer.Serialize(links));
        IndexDocument(id, type.Index, edit.Payload, model);
        return ReadDocument(owner, id);
    }

    private void CheckLinks(string owner, string id, DocumentLink[] links)
    {
        if (links.Length > 8 || links.Distinct().Count() != links.Length)
            throw new ApiError(422, "invalid_links");
        foreach (DocumentLink link in links)
        {
            if (link?.Kind is not ("supports" or "contradicts" or "supersedes") || link.Id == id)
                throw new ApiError(422, "invalid_links");
            ReadDocument(owner, link.Id);
        }
    }

    private void AddDocument(string owner, string id, DocumentEdit edit, string hash)
    {
        if (writer.Execution.Runs.FindSourceRun(owner, edit.RunId) == null)
            throw new ApiError(404, "unknown_run");
        Documents.InsertAddDocument(
            id,
            owner,
            edit.RunId,
            edit.Name,
            hash,
            edit.Personal);
    }

    private void ReviseDocument(string owner, DocumentEdit edit, bool migrate, string hash)
    {
        StoredDocument prior = ReadDocument(owner, edit.Id!);
        if (prior.Revision != edit.ExpectedRevision || prior.Name != edit.Name
            || prior.RunId != edit.RunId || prior.Personal != edit.Personal)
            throw new ApiError(409, "document_conflict");
        if (migrate ? prior.Version >= edit.Version : prior.Version != edit.Version)
            throw new ApiError(409, "document_conflict");
        Documents.UpdateReviseDocument(edit.Id, hash);
        DocumentExact.DeleteReviseDocument(edit.Id);
        DocumentEmbeddings.DeleteReviseDocument(edit.Id);
    }

    private void IndexDocument(
        string id,
        DocumentIndex? index,
        JsonElement payload,
        string? model)
    {
        DocumentSearch.InsertIndexDocument(id, payload.GetRawText());
        if (index == null)
            return;
        foreach (string field in index.Exact)
            if (payload.TryGetProperty(field, out JsonElement value)
                && value.ValueKind == JsonValueKind.String)
                DocumentExact.InsertIndexDocument(id, value.GetString());
        if (index.Semantic.Length == 0)
            return;
        string input = string.Join(
            "\n",
            index.Semantic.Where(k => payload.TryGetProperty(k, out _)).Select(
                k => payload.GetProperty(k).ToString()));
        if (!string.IsNullOrWhiteSpace(input))
            DocumentEmbeddings.InsertIndexDocument(id, model ?? "", input);
    }

    internal bool ForgetDocument(string owner, string id, long revision) => writer.Write(
        () =>
        {
            if (ReadDocument(owner, id).Revision != revision)
                throw new ApiError(409, "document_conflict");
            DocumentSearch.DeleteForgetDocument(id);
            return Documents.DeleteForgetDocument(id) == 1;
        });

    internal StoredDocument ReadDocument(string owner, string id, long? revision = null)
    {
        lock (writer.Sync)
            return Documents.ReadDocument(owner, id, revision)
                .Select(r => new StoredDocument(
                    id,
                    r.Run,
                    r.Revision,
                    r.Name,
                    r.Version,
                    JsonSerializer.Deserialize<JsonElement>(r.Payload),
                    JsonSerializer.Deserialize<DocumentLink[]>(r.Links)!,
                    r.Created,
                    r.Personal,
                    r.Evidence is null ? null : JsonSerializer.Deserialize<string[]>(r.Evidence!),
                    r.Citations is null ? null : JsonSerializer.Deserialize<SourceReference[]>(
        r.Citations!))).SingleOrDefault() ?? throw new ApiError(404, "unknown_document");
    }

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
