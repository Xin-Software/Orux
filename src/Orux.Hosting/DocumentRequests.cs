using Orux.Application;
using System.Text.Json;
using System.Text.Json.Serialization;
using Orux.Core;
using Orux.Persistence.Sqlite;

namespace Orux.Hosting;

internal sealed partial class DocumentRequests(
    ICommandBus commands,
    IQueryBus queries,
    DocumentLibrary documents,
    Catalog catalog,
    DocumentEmbeddings embeddings)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private sealed record SaveRequest(string OperationId, Discovery[] Learning);
    private sealed record RecallRequest(string Query);
    private sealed record TypeRequest(string Name, int Version);
    private sealed record ReadRequest(string Id, long? Revision = null);
    private sealed record ForgetRequest(string Id, long ExpectedRevision);
    private sealed record SearchRequest(
        string Query,
        bool Semantic = false,
        bool Follow = false,
        bool Personal = false,
        string? Name = null);

    internal Task<DocumentMatches> RecallPersonal(
        string query,
        CancellationToken cancellation,
        bool semantic = true,
        bool follow = true,
        string? name = null) =>
             Search(Protocol.Owner, new(query, semantic, follow, true, name), cancellation);

    internal async Task<object> Dispatch(
        string owner,
        string method,
        JsonElement p,
        CancellationToken cancellation)
    {
        if (p.ValueKind != JsonValueKind.Object || p.GetRawText().Length > 16384)
            throw new ApiError(422, "invalid_document");
        CheckContent(p);
        try
        {
            return method switch
            {
                "document/define" => commands.Send<DefineDocumentCommand, DocumentDefinition>(
                    new DefineDocumentCommand(owner, Definition(p))).Value,
                "document/type" => Type(owner, p.Deserialize<TypeRequest>(Options)!),
                "document/save" or "document/migrate" => commands.Send<
                    SaveDocumentCommand,
                    StoredDocument>(new SaveDocumentCommand(
                    owner,
                    p.Deserialize<DocumentEdit>(Options)!,
                    method == "document/migrate",
                    embeddings.Model)).Value,
                "document/read" => Read(owner, p.Deserialize<ReadRequest>(Options)!),
                "document/forget" => Forget(owner, p.Deserialize<ForgetRequest>(Options)!),
                "document/recall" => queries.Get<
                    RecallPersonalQuery,
                    IReadOnlyList<StoredDocument>>(
                        new RecallPersonalQuery(
                            owner,
                            Query(p.Deserialize<RecallRequest>(Options)!.Query),
                            10)).Value,
                "document/search" => await Search(
                    owner,
                    p.Deserialize<SearchRequest>(Options)!,
                    cancellation),
                _ => throw new ApiError(404, "method_not_found"),
            };
        }
        catch (Exception e) when (e is InvalidDataException or JsonException)
        {
            throw new ApiError(422, "invalid_document");
        }
    }
}
