namespace Orux.Contracts;

/// <summary>Summarises persisted work without starting the scheduler.</summary>
public sealed record LedgerStatus(long Published, long Active, long Pending);
