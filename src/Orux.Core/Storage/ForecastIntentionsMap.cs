namespace Orux.Core.Storage;

/// <summary>Defines storage operations for forecast intentions.</summary>
public abstract class ForecastIntentionsMap
{
    /// <summary>Gets digest by identifier.</summary>
    public abstract object? GetDigestById(string id);
    /// <summary>Inserts forecast intentions data for record intention.</summary>
    public abstract int InsertRecordIntention(string id, string digest);
    /// <summary>Requests the update begin operation.</summary>
    public abstract int UpdateBeginCommand(string call, string digest);
}
