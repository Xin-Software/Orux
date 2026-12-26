namespace Orux.Core.Storage;

internal abstract class ForecastLinksMap
{
    internal abstract int InsertForecast(string id, string? call);
    internal abstract int UpdateBindForecast(string run, string? key, string? child, string? call);
    internal abstract int UpdateObserveEffect(string id, string call, string run, long code);
    internal abstract int UpdateSelectForecastCall(string run, string call);
}
