namespace Orux.Core.Storage;

/// <summary>Summarises persisted work without starting the scheduler.</summary>
public sealed record LedgerStatus(long Published, long Active, long Pending);

/// <summary>Inspects an existing ledger without initialising or upgrading it.</summary>
public interface IAdministrationStore
{
    /// <summary>Reports published workflows, active runs and pending questions.</summary>
    LedgerStatus Status();

    /// <summary>Checks that this is a native workflow database.</summary>
    bool HasCheckpoints();

    /// <summary>Checks file integrity and optionally schema and ownership.</summary>
    void Verify(string? owner);

    /// <summary>Checks for an outstanding workspace lease.</summary>
    bool HasCheckout();

    /// <summary>Checks for active or uncertain work.</summary>
    bool RequiresDrain();

    /// <summary>Checks whether a run pins this provider.</summary>
    bool ProtectsProvider(string name);

    /// <summary>Reads the published definitions under the provider removal lock.</summary>
    IEnumerable<string> PublishedBodies();

    /// <summary>Lists the revisions that refer to the specified global type.</summary>
    List<string> TypeConsumers(string id);
}
