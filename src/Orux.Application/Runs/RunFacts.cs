using System.Text.Json;

namespace Orux.Application.Runs;

internal static class RunFacts
{
    internal static JsonElement? ReadResult(string? result) =>
        result == null ? null : JsonSerializer.Deserialize<JsonElement>(result);

    internal static string Now() => DateTimeOffset.UtcNow.ToString("O");

    internal static void ValidateResponse(Decision interaction, string response)
    {
        if (interaction.ResponseSchema is { } schema)
        {
            try
            {
                ValueSchema.Compile(schema).Validate(
                    JsonSerializer.Deserialize<JsonElement>(response),
                        "response",
                        Capacity.Current);
            }
            catch (Exception e) when (e is InvalidDataException or JsonException)
            {
                throw new ApiError(422, "Response does not match its declared schema.");
            }
        }
        if (interaction.Options.Length != 0 && !interaction.Options.Contains(response))
            throw new ApiError(
                422,
                "invalid_choice");
    }

    internal static bool IsTerminal(string state) => Domain.Runs.Run.IsTerminal(state);
}
