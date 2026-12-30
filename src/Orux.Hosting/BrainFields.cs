using Orux.Application;
using System.Text.Json;

namespace Orux.Hosting;

internal static class BrainFields
{
    internal static string Required(JsonElement data, string field, int length)
    {
        string? text = Fields.Text(data, field, length);
        if (string.IsNullOrWhiteSpace(text) || text.Contains('\0'))
            throw new ApiError(422, "invalid_" + field);
        return text;
    }
}
