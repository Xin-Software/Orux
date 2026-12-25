using System.Text.Json;
using Orux.Core;

namespace Orux.AI;

internal sealed record ModelLimits(int? Context, int? Output)
{
    internal static ModelLimits Read(JsonElement model) => new(
        Positive(model, "context_length") ?? Positive(model, "context_window"),
        Positive(model, "max_output_tokens") ?? Positive(model, "max_completion_tokens")
    );

    internal static int? Positive(JsonElement item, string key)
    {
        if (item.ValueKind != JsonValueKind.Object
            || !item.TryGetProperty(key, out JsonElement property))
            return null;
        return property.ValueKind == JsonValueKind.Number
            && property.TryGetInt32(out int number) && number > 0 ? number : null;
    }
}

internal sealed class ModelCatalogue
{
    private readonly Dictionary<(string, string), ModelLimits> limits = [];

    internal ModelCatalogue(string? directory = null)
    {
        if (directory == null)
            return;
        string file = Path.Combine(directory, "models.dev.json");
        if (!File.Exists(file))
            return;
        using var document = JsonDocument.Parse(Skills.ReadFile(file, 32 * 1024 * 1024));
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            return;
        foreach (JsonProperty provider in document.RootElement.EnumerateObject())
        {
            if (provider.Value.ValueKind != JsonValueKind.Object
                || !provider.Value.TryGetProperty("models", out JsonElement models)
                || models.ValueKind != JsonValueKind.Object)
                continue;
            foreach (JsonProperty model in models.EnumerateObject())
            {
                if (model.Value.ValueKind != JsonValueKind.Object)
                    continue;
                if (model.Value.TryGetProperty("limit", out JsonElement limit))
                    limits[(provider.Name, model.Name)] = new(
                        ModelLimits.Positive(limit, "context"),
                        ModelLimits.Positive(limit, "output")
                    );
            }
        }
    }

    internal InferenceCapabilities Resolve(
        IInferenceProvider provider,
        string model,
        ModelLimits? reported = null,
        bool useCatalogue = true
    )
    {
        InferenceCapabilities known = provider.Describe(model);
        ModelLimits? cached = useCatalogue
            ? limits.GetValueOrDefault((provider.Id, model))
            : null;
        return known with
        {
            ContextTokens = known.ContextTokens ?? reported?.Context ?? cached?.Context,
            MaxOutputTokens = known.MaxOutputTokens ?? reported?.Output ?? cached?.Output,
        };
    }
}
