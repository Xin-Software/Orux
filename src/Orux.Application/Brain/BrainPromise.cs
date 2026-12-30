using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orux.Application.Brain;

/// <summary>Carries brain promise data.</summary>
public sealed record BrainPromise(
    string Objective,
    string Criteria,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? ReviewAt,
    string? EventId,
    string? RunId,
    string? Prediction,
    long? Confidence,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Kind)
{
    /// <summary>Carries action reference data.</summary>
    public sealed record ActionReference(string? CallId, string? Key, string Target);

    /// <summary>Gets the action.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ActionReference? Action { get; init; }

    /// <summary>Carries procedure reference data.</summary>
    public sealed record ProcedureReference(string Id, long Revision);

    /// <summary>Gets the procedure.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ProcedureReference? Procedure { get; init; }

    /// <summary>Gets the intention.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Intention { get; init; }

    /// <summary>Gets the desired outcome.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DesiredOutcome { get; init; }

    private static string? Desired(JsonElement data) =>
        data.TryGetProperty("desiredOutcome", out _) ? Content(data, "desiredOutcome") : null;

    private static ProcedureReference? ReadProcedure(JsonElement data)
    {
        if (!data.TryGetProperty("procedure", out JsonElement value))
            return null;
        Fields.Object(value, "id", "revision");
        long revision = Fields.Number(value, "revision", 0);
        if (revision == 0)
            throw new ApiError(422, "invalid_procedure_revision");
        return new(Fields.Key(Fields.Text(value, "id", 128)), revision);
    }

    /// <summary>Builds a forecast for the brain.</summary>
    public static BrainPromise Forecast(JsonElement data, string? call, string? key)
    {
        Fields.Object(
            data,
            "id",
            "key",
            "objective",
            "criteria",
            "prediction",
            "confidence",
            "target",
            "desiredOutcome",
            "intention",
            "intendedCommand",
            "procedure");
        string target = Fields.Text(data, "target", 16) ?? (key == null ? "shell" : "delegate");
        bool valid = target switch
        {
            "delegate" => key != null || call == null,
            "shell" or "effect" => key == null,
            _ => false,
        };
        if (!valid)
            throw new ApiError(422, "invalid_forecast_target");
        long confidence = Fields.Number(data, "confidence", 101);
        if (confidence > 100)
            throw new ApiError(422, "invalid_prediction");
        return new(
            Content(data, "objective"),
            Content(data, "criteria"),
            null,
            null,
            null,
            Content(data, "prediction"),
            confidence,
            "expectation")
        {
            Action = new(call, key, target),
            DesiredOutcome = Desired(data),
            Procedure = ReadProcedure(data),
            Intention = data.TryGetProperty("intention", out _) ? Content(data, "intention") : null,
        };
    }

    /// <summary>Reads the current state.</summary>
    public static BrainPromise Read(JsonElement data, bool identified = false)
    {
        string[] fields =
        [
            "objective",
            "criteria",
            "reviewAt",
            "eventId",
            "runId",
            "prediction",
            "confidence",
            "desiredOutcome",
            "kind",
        ];
        Fields.Object(data, identified ? [.. fields, "id"] : fields);
        (string? reviewAt, string? target, string? run) = Trigger(data);
        string? prediction = Fields.Text(data, "prediction", 512);
        long? confidence = data.TryGetProperty("confidence", out _)
            ? Fields.Number(data, "confidence", 0) : null;
        if ((prediction == null) != (confidence == null) || confidence > 100)
            throw new ApiError(422, "invalid_prediction");
        string? kind = Fields.Text(data, "kind", 16);
        if (kind == null && identified)
            throw new ApiError(422, "missing_kind");
        if (kind != null && kind != (prediction == null ? "intention" : "expectation"))
            throw new ApiError(422, "invalid_kind");
        return new(
            Content(data, "objective"),
            Content(data, "criteria"),
            reviewAt,
            target,
            run,
            prediction == null ? null : Content(data, "prediction"),
            confidence,
            kind)
        {
            DesiredOutcome = Desired(data),
        };
    }

    private static (string? Time, string? Event, string? Run) Trigger(JsonElement data)
    {
        string? target = Fields.Text(data, "eventId", 128);
        string? run = Fields.Text(data, "runId", 128);
        string? reviewAt = data.TryGetProperty("reviewAt", out JsonElement time)
            ? ReviewTime(time) : null;
        if ((target != null && run != null) || (target ?? run ?? reviewAt) == null)
            throw new ApiError(422, "invalid_promise_trigger");
        return (
            reviewAt,
            target == null ? null : Fields.Key(target),
            run == null ? null : Fields.Key(run));
    }

    private static string ReviewTime(JsonElement time)
    {
        if (time.ValueKind != JsonValueKind.String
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

/// <summary>Carries obligation data.</summary>
public sealed record Obligation(string Id, BrainPromise Proposal)
{
    /// <summary>Reads the current state.</summary>
    public static Obligation[] Read(JsonElement items)
    {
        if (items.ValueKind != JsonValueKind.Array || items.GetArrayLength() > 16)
            throw new ApiError(422, "invalid_obligations");
        return items.EnumerateArray().Select(
            item =>
            {
                BrainPromise proposal = BrainPromise.Read(item, identified: true);
                return new Obligation(Fields.Key(Fields.Text(item, "id", 128)), proposal);
            }).ToArray();
    }
}
