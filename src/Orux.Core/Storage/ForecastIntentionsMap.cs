namespace Orux.Core.Storage;

internal abstract class ForecastIntentionsMap
{
    internal abstract object? GetDigestById(string id);
    internal abstract int InsertRecordIntention(string id, string digest);
    internal abstract int UpdateBeginCommand(string call, string digest);
}
