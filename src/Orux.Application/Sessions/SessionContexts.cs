namespace Orux.Application.Sessions;

/// <summary>Provides ledger sessions operations.</summary>
internal sealed partial class SessionOperations
{
    /// <summary>Reconciles branch state and returns any session conflict.</summary>
    public string? SessionBoundary(string run, string block, string? winner = null) =>
        commands.Send<SessionBoundaryCommand, string?>(
            new SessionBoundaryCommand(run, block, winner)).Require();
}
