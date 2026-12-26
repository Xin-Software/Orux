namespace Orux.Core.Storage;

internal abstract class DispatchingMap
{
    internal abstract int DeleteRelease(string run);
    internal abstract int InsertClaim(string run);
}
