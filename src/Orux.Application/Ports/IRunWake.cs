namespace Orux.Application.Ports;

/// <summary>Waits for a dispatch signal without holding a database transaction.</summary>
public interface IRunWake
{
    /// <summary>Waits for work or a periodic poll.</summary>
    Task WaitForWork(CancellationToken token);
}
