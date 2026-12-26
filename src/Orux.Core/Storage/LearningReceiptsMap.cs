namespace Orux.Core.Storage;

internal abstract class LearningReceiptsMap
{
    internal abstract object? ReadReplayLearning(string activation, string operation);
    internal abstract int InsertReplayLearning(string activation, string operation, string digest);
}
