using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DocumentQueries
{
    internal DocumentDefinition DefineDocument(string owner, DocumentDefinition definition) =>
        writer.Document.DefineDocument(owner, definition);

    internal DocumentDefinition DocumentType(string owner, string name, long version) =>
        writer.Document.DocumentType(owner, name, version);

    internal StoredDocument SaveDocument(
        string owner,
        DocumentEdit edit,
        bool migrate,
        string? model) =>
        writer.Document.SaveDocument(owner, edit, migrate, model);

    internal bool ForgetDocument(string owner, string id, long revision) =>
        writer.Document.ForgetDocument(owner, id, revision);

    internal StoredDocument ReadDocument(string owner, string id, long? revision = null) =>
        writer.Document.ReadDocument(owner, id, revision);
}
