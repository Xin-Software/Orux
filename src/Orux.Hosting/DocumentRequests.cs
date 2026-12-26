using System.Text.Json;
using System.Text.Json.Serialization;
using Orux.Core;
using Orux.Persistence.Sqlite;

namespace Orux.Hosting;

internal sealed partial class DocumentRequests(
    DocumentQueries documents,
    LearningChanges learningCommands,
    PersonalLearning personal,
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
                "document/define" => documents.DefineDocument(owner, Definition(p)),
                "document/type" => Type(owner, p.Deserialize<TypeRequest>(Options)!),
                "document/save" or "document/migrate" => documents.SaveDocument(
                    owner,
                    p.Deserialize<DocumentEdit>(Options)!,
                    method == "document/migrate",
                    embeddings.Model),
                "document/read" => Read(owner, p.Deserialize<ReadRequest>(Options)!),
                "document/forget" => Forget(owner, p.Deserialize<ForgetRequest>(Options)!),
                "document/recall" => documents.RecallPersonal(
                    owner,
                    Query(p.Deserialize<RecallRequest>(Options)!.Query),
                    10),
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

    internal StoredDocument[] CommitLearning(
        BrainReceipt item,
        JsonElement learning,
        JsonElement? replacement,
        string? operation = null)
    {
        if (learning.GetRawText().Length > 16384)
            throw new ApiError(422, "invalid_learning");
        CheckContent(learning);
        Discovery[] changes;
        if (learning.ValueKind == JsonValueKind.Object && replacement == null && operation == null)
        {
            SaveRequest request = learning.Deserialize<SaveRequest>(Options)!;
            operation = "named:" + Fields.Key(request.OperationId);
            changes = request.Learning;
        }
        else
            changes = learning.Deserialize<Discovery[]>(Options)
                ?? throw new ApiError(422, "invalid_learning");
        if (changes.Any(d => d == null))
            throw new ApiError(422, "invalid_learning");
        return learningCommands.CommitLearning(
            item,
            changes,
            replacement?.Deserialize<Replacement>(Options),
            embeddings.Model,
            operation);
    }

    private static DocumentDefinition Definition(JsonElement p) =>
        p.Deserialize<DocumentDefinition>(Options)!;

    private void CheckContent(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Number:
            case JsonValueKind.Null:
            case JsonValueKind.False:
            case JsonValueKind.True:
                CheckText(value.GetRawText());
                break;
            case JsonValueKind.Undefined:
                throw new ApiError(422, "invalid_document");
            case JsonValueKind.String:
                CheckText(value.GetString()!);
                break;
            case JsonValueKind.Array:
                foreach (JsonElement item in value.EnumerateArray())
                    CheckContent(item);
                break;
            case JsonValueKind.Object:
                HashSet<string> keys = [];
                foreach (JsonProperty field in value.EnumerateObject())
                {
                    CheckText(field.Name);
                    if (!keys.Add(field.Name))
                        throw new ApiError(422, "duplicate_field");
                    CheckContent(field.Value);
                }
                break;
        }
    }

    private void CheckText(string text)
    {
        catalog.Secrets.Reject(text);
        if (text.Contains('\0'))
            throw new ApiError(422, "invalid_document");
    }

    private DocumentDefinition Type(string owner, TypeRequest request) =>
        documents.DocumentType(owner, request.Name, request.Version);

    private StoredDocument Read(string owner, ReadRequest request) =>
        documents.Records.Read(new(owner), new(request.Id, request.Revision));

    private bool Forget(string owner, ForgetRequest request) =>
        documents.ForgetDocument(owner, request.Id, request.ExpectedRevision);

    internal static string Query(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 256)
            throw new ApiError(422, "invalid_query");
        return text;
    }

    private async Task<DocumentMatches> Search(
        string owner,
        SearchRequest request,
        CancellationToken cancellation)
    {
        string query = Query(request.Query);
        float[]? vector = request.Semantic && owner == Protocol.Owner
            ? await embeddings.Embed(query, cancellation) : null;
        return documents.Records.Find(
            owner,
            new(query, request.Personal, request.Name, embeddings.Model, vector, request.Follow),
            cancellation);
    }

    internal object MemoryRequest(string method, JsonElement p, string? grant) =>
        method switch
        {
            "memory/search" => documents.FindNotes(
                grant is { } id ? new GrantCaller(id) : null,
                new(
                    Fields.Text(p, "query", 256) ?? "",
                    Fields.Text(p, "runId", 64),
                    Fields.Number(p, "offset", 0))),
            "memory/forget" => documents.ForgetMemory(
                Protocol.Owner,
                Protocol.Id(p, "runId"),
                Fields.Number(p, "expectedRevision", -1)),
            "memory/save" => documents.SaveMemory(
                Protocol.Owner,
                Protocol.Id(p, "runId"),
                Fields.Text(p, "text", 2048) ?? throw new ApiError(422, "missing_text"),
                Fields.Number(p, "expectedRevision", -1)),
            _ => throw new RpcWire.RpcError(-32601, "method_not_found"),
        };
}
