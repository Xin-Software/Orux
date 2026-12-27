namespace Orux.Core.Storage;

/// <summary>Defines storage operations for forecast links.</summary>
public abstract class ForecastLinksMap
{
    /// <summary>Inserts forecast links data for forecast.</summary>
    public abstract int InsertForecast(string id, string? call);
    /// <summary>Updates forecast links data for bind forecast.</summary>
    public abstract int UpdateBindForecast(string run, string? key, string? child, string? call);
    /// <summary>Updates forecast links data for observe effect.</summary>
    public abstract int UpdateObserveEffect(string id, string call, string run, long code);
    /// <summary>Updates forecast links data for select forecast call.</summary>
    public abstract int UpdateSelectForecastCall(string run, string call);
}
