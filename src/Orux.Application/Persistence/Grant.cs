namespace Orux.Application.Persistence;

/// <summary>Reads grant projections.</summary>
public interface IGrantReader
{
    /// <summary>Returns active grant for bearer grants.</summary>
    Grant? Load(string id);
    /// <summary>Returns command parent for bearer grants.</summary>
    Grant? CommandParent(
        string version,
        string environment,
        string revision,
        long expires);
    /// <summary>Returns manage grant for bearer grants.</summary>
    Grant? FindVisible(string? caller, string? target);
    /// <summary>Returns manage grant identifier for bearer grants.</summary>
    List<Grant> ListVisible(string? caller);
    /// <summary>Authenticate.</summary>
    string? Authenticate(byte[] digest, long expires);
    /// <summary>Is current.</summary>
    bool IsCurrent(string id, long expires);
    /// <summary>Grant for run.</summary>
    string? GrantForRun(string run);
}

/// <summary>Persists grant changes in the command transaction.</summary>
public interface IGrantStore : IGrantReader
{
    /// <summary>Updates bearer grants data for charge grant.</summary>
    bool TryChargeLineage(AccessGrant grant);
    /// <summary>Revoke tree.</summary>
    void RevokeTree(string? target);
    /// <summary>Approve custom brain.</summary>
    void ApproveCustomBrain(string approved);
    /// <summary>Bind command.</summary>
    void BindCommand(
        string grantId,
        string workflow,
        string environment,
        string revision);
    /// <summary>Inherit run grant.</summary>
    void InheritRunGrant(string run, string parent);
    /// <summary>Bind run.</summary>
    void BindRun(string run, string grantId);
    /// <summary>Audit.</summary>
    void Audit(
        string created,
        string? caller,
        string operation,
        string? target);

    /// <summary>Persists a grant and the digest of its optional bearer token.</summary>
    void Add(Grant grant, string? token);
}
