namespace Orux.Core.Storage;

/// <summary>Defines storage operations for attention limits.</summary>
public abstract class AttentionLimitsMap
{
    /// <summary>Projects limits for attention data from attention limits.</summary>
    public sealed class LimitsForAttentionRow
    {
        /// <summary>Gets the contexts.</summary>
        public long Contexts { get; init; }
        /// <summary>Gets the bytes.</summary>
        public long Bytes { get; init; }
    }

    /// <summary>Returns limits for attention for attention limits.</summary>
    public abstract List<LimitsForAttentionRow> LimitsForAttention();
    /// <summary>Updates attention limits data for limit attention.</summary>
    public abstract int UpdateLimitAttention(long contexts, long bytes);
}
