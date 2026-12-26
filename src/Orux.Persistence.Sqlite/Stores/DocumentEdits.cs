using Orux.Application;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DocumentStore
{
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

    internal StoredDocument WriteDocument(
        string owner,
        DocumentEdit edit,
        bool migrate,
        string? model)
    {
        DocumentDefinition type = writer.Queries.Get<DocumentTypeQuery, DocumentDefinition>(
            new DocumentTypeQuery(owner, edit.Name, edit.Version)).Value;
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
        return writer.Queries.Get<ReadDocumentQuery, StoredDocument>(
            new ReadDocumentQuery(owner, id, Revision: null)).Value;
    }

    private void CheckLinks(string owner, string id, DocumentLink[] links)
    {
        if (links.Length > 8 || links.Distinct().Count() != links.Length)
            throw new ApiError(422, "invalid_links");
        foreach (DocumentLink link in links)
        {
            if (link?.Kind is not ("supports" or "contradicts" or "supersedes") || link.Id == id)
                throw new ApiError(422, "invalid_links");
            _ = writer.Queries.Get<ReadDocumentQuery, StoredDocument>(
                new ReadDocumentQuery(owner, link.Id, Revision: null)).Value;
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
        StoredDocument prior = writer.Queries.Get<ReadDocumentQuery, StoredDocument>(
            new ReadDocumentQuery(owner, edit.Id!, Revision: null)).Value;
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
}

internal sealed record DefineDocumentCommand(
    string Owner,
    DocumentDefinition Definition)
    : ICommand<DocumentDefinition>;

internal sealed class DefineDocumentHandler(DocumentStore ledger)
    : CommandHandler<DefineDocumentCommand, DocumentDefinition>
{
    /// <inheritdoc />
    protected override DocumentDefinition Execute(DefineDocumentCommand message)
    {
        return ledger.AddType(message.Owner, message.Definition);
    }
}

internal sealed record DocumentTypeQuery(
    string Owner,
    string Name,
    long Version)
    : IQuery<DocumentDefinition>;

internal sealed class DocumentTypeHandler(
    SqliteWriteContext writer,
    DocumentStore ledger)
    : QueryHandler<DocumentTypeQuery, DocumentDefinition>
{
    /// <inheritdoc />
    protected override DocumentDefinition Execute(DocumentTypeQuery message)
    {
        lock (writer.Sync)
        {
            string body =
                ledger.DocumentTypes.ReadDocumentType(
                    message.Owner,
                    message.Name,
                    message.Version) as string
                    ?? throw new ApiError(404, "unknown_definition");
            return JsonSerializer.Deserialize<DocumentDefinition>(body)!;
        }
    }
}

internal sealed record SaveDocumentCommand(
    string Owner,
    DocumentEdit Edit,
    bool Migrate,
    string? Model)
    : ICommand<StoredDocument>;

internal sealed class SaveDocumentHandler(DocumentStore ledger)
    : CommandHandler<SaveDocumentCommand, StoredDocument>
{
    /// <inheritdoc />
    protected override StoredDocument Execute(SaveDocumentCommand message)
    {
        return ledger.WriteDocument(message.Owner, message.Edit, message.Migrate, message.Model);
    }
}

internal sealed record ForgetDocumentCommand(
    string Owner,
    string Id,
    long Revision)
    : ICommand<bool>;

internal sealed class ForgetDocumentHandler(DocumentStore ledger)
    : CommandHandler<ForgetDocumentCommand, bool>
{
    /// <inheritdoc />
    protected override bool Execute(ForgetDocumentCommand message)
    {
        string id = message.Id;
        if (ledger.Queries.Get<ReadDocumentQuery, StoredDocument>(
            new ReadDocumentQuery(
                message.Owner,
                id,
                Revision: null)).Value.Revision != message.Revision)
            throw new ApiError(409, "document_conflict");
        ledger.DocumentSearch.DeleteForgetDocument(id);
        return ledger.Documents.DeleteForgetDocument(id) == 1;
    }
}

internal sealed record ReadDocumentQuery(
    string Owner,
    string Id,
    long? Revision)
    : IQuery<StoredDocument>;

internal sealed class ReadDocumentHandler(
    SqliteWriteContext writer,
    DocumentStore ledger)
    : QueryHandler<ReadDocumentQuery, StoredDocument>
{
    /// <inheritdoc />
    protected override StoredDocument Execute(ReadDocumentQuery message)
    {
        lock (writer.Sync)
            return ledger.Documents.ReadDocument(message.Owner, message.Id, message.Revision)
                .Select(r => new StoredDocument(
                    message.Id,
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
