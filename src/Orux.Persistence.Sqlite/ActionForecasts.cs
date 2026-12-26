using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class BrainOperations
{
    internal int BindForecast(string run, string? key, string? child, string? call = null) =>
        writer.Promise.ForecastLinks.UpdateBindForecast(run, key, child, call);

    internal object Predict(ActivityCaller caller, PredictAction command) =>
        services.Commitments.Predict(caller, command);
}
