namespace Orux.Core.Storage;

internal abstract class OperatingAdmissionsMap
{
    internal abstract long? HasRoot(string root);
    internal abstract long? ReadAdmitted(string stimulus);
    internal abstract int InsertAdmitOperating(string root, string stimulus, long period);
    internal abstract int UpdateCheckOperatingLease(string run, int runAgeSeconds);
}
