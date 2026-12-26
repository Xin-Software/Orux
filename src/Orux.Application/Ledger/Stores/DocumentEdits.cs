using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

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
