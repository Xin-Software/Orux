namespace Orux.Core.Storage;

/// <summary>Defines storage operations for learning receipts.</summary>
public abstract class LearningReceiptsMap
{
    /// <summary>Reads learning receipts data for replay learning.</summary>
    public abstract object? ReadReplayLearning(string activation, string operation);
    /// <summary>Inserts learning receipts data for replay learning.</summary>
    public abstract int InsertReplayLearning(string activation, string operation, string digest);
}
