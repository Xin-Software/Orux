using Orux.Core;

namespace Orux.Application.Ledger;

internal static class DocumentEdits
{
    internal static DocumentDefinition AddType(
        this IDocumentStore store,
        string owner,
        DocumentDefinition definition)
    {
        definition.Compile();
        long next = (long)store.ReadAddType(owner, definition.Name)!;
        if (next != definition.Version)
            throw new ApiError(409, "definition_conflict");
        store.SaveDefinition(owner, definition);
        return definition;
    }

    internal static StoredDocument WriteDocument(
        this IDocumentStore store,
        IExecutionReader execution,
        string owner,
        DocumentEdit edit,
        bool migrate,
        string? model)
    {
        DocumentDefinition type = store.ReadDocumentType(owner, edit.Name, edit.Version)
            ?? throw new ApiError(404, "unknown_definition");
        type.Compile().Validate(edit.Payload);
        string id = edit.Id ?? Guid.NewGuid().ToString("N");
        DocumentLink[] links = edit.Links ?? [];
        if (!Document.ValidLinks(id, links.Select(l => (l?.Kind, l?.Id))))
            throw new ApiError(422, "invalid_links");
        foreach (DocumentLink link in links)
            _ = store.ReadDocument(owner, link.Id, null)
                ?? throw new ApiError(404, "unknown_document");
        Document? next;
        if (edit.Id == null)
        {
            next = Document.Create(
                id,
                edit.RunId,
                edit.Name,
                edit.Personal,
                edit.Version,
                edit.ExpectedRevision,
                migrate);
            if (next != null && execution.FindSourceRun(owner, edit.RunId) == null)
                throw new ApiError(404, "unknown_run");
        }
        else
        {
            Document current = store.Load(owner, id)
                ?? throw new ApiError(404, "unknown_document");
            next = current.Revise(
                edit.RunId,
                edit.Name,
                edit.Personal,
                edit.Version,
                edit.ExpectedRevision,
                migrate);
        }
        if (next == null)
            throw new ApiError(409, "document_conflict");
        store.Save(owner, next, edit.Payload, links, type.Index, model);
        return store.ReadDocument(owner, id, null)!;
    }
}
