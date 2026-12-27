namespace Orux.Core.Storage;

/// <summary>Defines storage operations for local intents.</summary>
public abstract class LocalIntentsMap
{
    /// <summary>Reads local intents data for local uncertain.</summary>
    public abstract object? ReadLocalUncertain(string run);
    /// <summary>Reads local intents data for operation uncertain.</summary>
    public abstract long? ReadOperationUncertain(string run);
}
