namespace Orux.Application.Persistence;

/// <summary>Reads grant projections.</summary>
public interface IGrantReader
{
    /// <summary>Returns active grant for bearer grants.</summary>
    List<Grant> ActiveGrant(string id);
    /// <summary>Returns command parent for bearer grants.</summary>
    List<Grant> CommandParent(
        string version,
        string environment,
        string revision,
        long expires);
    /// <summary>Returns manage grant for bearer grants.</summary>
    List<Grant> ManageGrant(string? caller, string? target);
    /// <summary>Returns manage grant identifier for bearer grants.</summary>
    List<Grant> ManageGrantId(string? caller);
    /// <summary>Reads bearer grants data for authenticate grant.</summary>
    object? ReadAuthenticateGrant(byte[] digest, long expires);
    /// <summary>Reads bearer grants data for grant current.</summary>
    long? ReadGrantCurrent(string id, long expires);
    /// <summary>Reads grant runs data for run grant current.</summary>
    object? ReadRunGrantCurrent(string run);
}

/// <summary>Persists grant changes in the command transaction.</summary>
public interface IGrantStore : IGrantReader
{
    /// <summary>Updates bearer grants data for charge grant.</summary>
    int UpdateChargeGrant(string grantId);
    /// <summary>Updates bearer grants data for manage grant.</summary>
    int UpdateManageGrant(string? target);
    /// <summary>Inserts custom brain grants data for create grant.</summary>
    int InsertCreateGrant(string approved);
    /// <summary>Requests the insert bind operation.</summary>
    int InsertBindCommand(
        string grantId,
        string workflow,
        string environment,
        string revision);
    /// <summary>Inserts grant runs data for admit calls.</summary>
    int InsertAdmitCalls(string run, string parent);
    /// <summary>Inserts grant runs data for bind grant.</summary>
    int InsertBindGrant(string run, string grantId);
    /// <summary>Inserts grant audit data for audit.</summary>
    int InsertAudit(
        string created,
        string? caller,
        string operation,
        string? target);

    /// <summary>Persists a grant and the digest of its optional bearer token.</summary>
    void Add(Grant grant, string? token);
}
