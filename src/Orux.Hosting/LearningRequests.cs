using Orux.Application;
using System.Text.Json;

namespace Orux.Hosting;

internal sealed partial class DocumentRequests
{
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
        return commands.Send<CommitLearningCommand, StoredDocument[]>(
            new CommitLearningCommand(
                item,
                changes,
                ReadReplacement(replacement),
                embeddings.Model,
                operation)).Require();
    }

    private static Replacement? ReadReplacement(JsonElement? replacement)
    {
        try
        {
            return replacement?.Deserialize<Replacement>(Options);
        }
        catch (JsonException)
        {
            throw new ApiError(422, "invalid_representation");
        }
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
}
