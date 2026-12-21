using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private void InitializeDocuments() => writer.Exec(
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
        INSERT OR IGNORE INTO learning_receipts
            SELECT activation,batch,batch FROM learned_documents
            WHERE length(batch)=64 AND instr(batch,':')=0;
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
        """
    );

    internal DocumentDefinition DefineDocument(string owner, DocumentDefinition definition) =>
        writer.Write(() => AddType(owner, definition));

    private DocumentDefinition AddType(string owner, DocumentDefinition definition)
    {
        definition.Compile();
        long next = (long)writer.Scalar(
            """
            SELECT COALESCE(MAX(version),0)+1 FROM document_types
            WHERE owner=$0 AND name=$1
            """,
            owner,
            definition.Name
        )!;
        if (next != definition.Version)
            throw new ApiError(409, "definition_conflict");
        writer.Exec(
            "INSERT INTO document_types VALUES($0,$1,$2,$3)",
            owner,
            definition.Name,
            next,
            JsonSerializer.Serialize(definition)
        );
        return definition;
    }

    internal DocumentDefinition DocumentType(string owner, string name, long version)
    {
        lock (writer.Sync)
        {
            string body = writer.Scalar(
                """
                SELECT definition FROM document_types WHERE owner=$0 AND name=$1 AND version=$2
                """,
                owner,
                name,
                version
            ) as string ?? throw new ApiError(404, "unknown_definition");
            return JsonSerializer.Deserialize<DocumentDefinition>(body)!;
        }
    }

    internal StoredDocument SaveDocument(
        string owner,
        DocumentEdit edit,
        bool migrate,
        string? model
    ) => writer.Write(() => WriteDocument(owner, edit, migrate, model));

    private StoredDocument WriteDocument(
        string owner,
        DocumentEdit edit,
        bool migrate,
        string? model
    )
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
        writer.Exec(
            """
            INSERT INTO document_versions(id,revision,version,payload,links)
            VALUES($0,$1,$2,$3,$4)
            """,
            id,
            revision,
            edit.Version,
            payload,
            JsonSerializer.Serialize(links)
        );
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
        if (writer.Scalar(
            "SELECT 1 FROM runs WHERE owner=$0 AND id=$1",
            owner,
            edit.RunId
        ) == null)
            throw new ApiError(404, "unknown_run");
        writer.Exec(
            "INSERT INTO documents VALUES(NULL,$0,$1,$2,$3,1,$4,$5)",
            id,
            owner,
            edit.RunId,
            edit.Name,
            hash,
            edit.Personal
        );
    }

    private void ReviseDocument(string owner, DocumentEdit edit, bool migrate, string hash)
    {
        StoredDocument prior = ReadDocument(owner, edit.Id!);
        if (prior.Revision != edit.ExpectedRevision || prior.Name != edit.Name
            || prior.RunId != edit.RunId || prior.Personal != edit.Personal)
            throw new ApiError(409, "document_conflict");
        if (migrate ? prior.Version >= edit.Version : prior.Version != edit.Version)
            throw new ApiError(409, "document_conflict");
        writer.Exec(
            "UPDATE documents SET revision=revision+1, hash=$1 WHERE id=$0",
            edit.Id,
            hash
        );
        writer.Exec("DELETE FROM document_exact WHERE id=$0", edit.Id);
        writer.Exec("DELETE FROM document_embeddings WHERE id=$0", edit.Id);
    }

    private void IndexDocument(
        string id,
        DocumentIndex? index,
        JsonElement payload,
        string? model
    )
    {
        writer.Exec(
            """
            INSERT OR REPLACE INTO document_search(rowid,content)
            SELECT rowid,(SELECT group_concat(atom,' ') FROM json_tree($1) WHERE atom IS NOT NULL)
            FROM documents WHERE id=$0
            """,
            id,
            payload.GetRawText()
        );
        if (index == null)
            return;
        foreach (string field in index.Exact)
            if (payload.TryGetProperty(field, out JsonElement value)
                && value.ValueKind == JsonValueKind.String)
                writer.Exec(
                    "INSERT OR IGNORE INTO document_exact VALUES($0,$1)",
                    id,
                    value.GetString()
                );
        if (index.Semantic.Length == 0)
            return;
        string input = string.Join(
            "\n",
            index.Semantic.Where(k => payload.TryGetProperty(k, out _)).Select(
                k => payload.GetProperty(k).ToString()
            )
        );
        if (!string.IsNullOrWhiteSpace(input))
            writer.Exec(
                """
                INSERT INTO document_embeddings(id,revision,hash,model,input)
                SELECT id,revision,hash,$1,$2 FROM documents WHERE id=$0
                """,
                id,
                model ?? "",
                input
            );
    }

    internal bool ForgetDocument(string owner, string id, long revision) => writer.Write(
        () =>
        {
            if (ReadDocument(owner, id).Revision != revision)
                throw new ApiError(409, "document_conflict");
            writer.Exec(
                "DELETE FROM document_search WHERE rowid=(SELECT rowid FROM documents WHERE id=$0)",
                id
            );
            return writer.Exec("DELETE FROM documents WHERE id=$0", id) == 1;
        }
    );
}
