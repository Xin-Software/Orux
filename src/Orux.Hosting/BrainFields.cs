using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;
using System.Text.Json.Nodes;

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

    // A space is outside Fields.Key, so external IDs cannot forge the internal namespace.
}
