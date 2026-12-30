using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Commitments;

/// <summary>Submits forecasts and expectations from workflow activities.</summary>
public sealed class PredictionRequests(ICommandBus commands)
{
    /// <summary>Records a prediction.</summary>
    public object Predict(ActivityCaller caller, PredictAction command)
    {
        string runId = caller.Run;
        JsonElement data = command.Proposal;
        if (data.TryGetProperty("target", out _))
            return commands.Send<ForecastCommand, object>(
                new ForecastCommand(runId, null, command)).Require();
        Dictionary<string, JsonElement> proposal =
            JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(data)
            ?? throw new ApiError(422, "invalid_prediction");
        proposal["kind"] = JsonSerializer.SerializeToElement("expectation");
        return commands.Send<RecordObligationsCommand, object[]>(
            new RecordObligationsCommand(
                runId,
                JsonSerializer.SerializeToElement(new[] { proposal }))).Require()[0];
    }
}
