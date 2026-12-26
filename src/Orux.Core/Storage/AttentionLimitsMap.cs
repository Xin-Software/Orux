namespace Orux.Core.Storage;

internal abstract class AttentionLimitsMap
{
    internal sealed class LimitsForAttentionRow
    {
        internal long Contexts { get; init; }
        internal long Bytes { get; init; }
    }

    internal abstract List<LimitsForAttentionRow> LimitsForAttention();
    internal abstract int UpdateLimitAttention(long contexts, long bytes);
}
