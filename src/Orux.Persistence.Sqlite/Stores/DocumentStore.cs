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
}
