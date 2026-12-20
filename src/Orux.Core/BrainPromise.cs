using System.Text.Json;

namespace Orux.Core;

internal sealed record BrainPromise(
    string Objective,
    string Criteria,
    string ReviewAt,
    string? EventId,
    string? RunId,
    string? Prediction,
    long? Confidence
)
{
    internal static BrainPromise Read(JsonElement data)
    {
        Fields.Object(
            data,
            "objective",
            "criteria",
            "reviewAt",
            "eventId",
            "runId",
            "prediction",
            "confidence"
        );
        string? target = Fields.Text(data, "eventId", 128);
        string? run = Fields.Text(data, "runId", 128);
        if (target != null && run != null)
            throw new ApiError(422, "invalid_promise_trigger");
        string? prediction = Fields.Text(data, "prediction", 512);
        long? confidence = data.TryGetProperty("confidence", out _)
            ? Fields.Number(data, "confidence", 0) : null;
        if ((prediction == null) != (confidence == null) || confidence > 100)
            throw new ApiError(422, "invalid_prediction");
        return new(
            Content(data, "objective"),
            Content(data, "criteria"),
            ReviewTime(data),
            target == null ? null : Fields.Key(target),
            run == null ? null : Fields.Key(run),
            prediction == null ? null : Content(data, "prediction"),
            confidence
        );
    }

    private static string ReviewTime(JsonElement data)
    {
        if (!data.TryGetProperty("reviewAt", out JsonElement time)
            || time.ValueKind != JsonValueKind.String
            || !time.GetString()!.EndsWith('Z')
            || !time.TryGetDateTimeOffset(out DateTimeOffset value))
            throw new ApiError(422, "invalid_review_time");
        return value.ToString("O");
    }

    private static string Content(JsonElement data, string field)
    {
        string? text = Fields.Text(data, field, 512);
        if (string.IsNullOrWhiteSpace(text) || text.Contains('\0'))
            throw new ApiError(422, "invalid_" + field);
        return text;
    }
}
