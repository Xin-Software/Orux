namespace Orux.Application.Ports;

// A single ordinary worker still owns maintenance and foreground dispatch.
// Only the independent Discovery tree may use the additional read-only worker.
/// <summary>Defines the contract for discovery dispatch.</summary>
public interface IDiscoveryDispatch
{
    /// <summary>Waits for discovery work.</summary>
    Task WaitForDiscovery(CancellationToken token);
    /// <summary>Finds the next discovery run.</summary>
    (Run Run, string Prompt)? NextDiscoveryRun(bool discovery);
}
