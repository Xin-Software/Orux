namespace Orux.Core.Storage;

internal abstract class SessionProvidersMap
{
    internal abstract object? ReadRecordResource(string session, string resourceId);
    internal abstract int InsertRecordResource(string session, string provider, string revision);
}
