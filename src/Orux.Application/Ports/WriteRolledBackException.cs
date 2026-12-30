namespace Orux.Application.Ports;

// Only the failed transaction rolled back. The dispatcher must still check other effects.
/// <summary>Identifies a write known to have rolled back before commit.</summary>
public sealed class WriteRolledBackException(Exception cause)
    : Exception("The workflow write rolled back.", cause);
