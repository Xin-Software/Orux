namespace Orux.Core.Storage;

/// <summary>Defines storage operations for operating admissions.</summary>
public abstract class OperatingAdmissionsMap
{
    /// <summary>Checks for matching root records in operating admissions.</summary>
    public abstract long? HasRoot(string root);
    /// <summary>Reads operating admissions data for admitted.</summary>
    public abstract long? ReadAdmitted(string stimulus);
    /// <summary>Inserts operating admissions data for admit operating.</summary>
    public abstract int InsertAdmitOperating(string root, string stimulus, long period);
    /// <summary>Updates operating admissions data for check operating lease.</summary>
    public abstract int UpdateCheckOperatingLease(string run, int runAgeSeconds);
}
