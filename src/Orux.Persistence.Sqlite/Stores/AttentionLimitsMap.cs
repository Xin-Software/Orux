namespace Orux.Persistence.Sqlite;

internal sealed class AttentionLimitsMap(SqliteWriteContext db)
{
    internal sealed class LimitsForAttentionRow
    {
        internal long Contexts { get; init; }
        internal long Bytes { get; init; }
    }

    internal List<LimitsForAttentionRow> LimitsForAttention() =>
        db.Query<LimitsForAttentionRow>(
            "SELECT contexts,bytes FROM attention_limits");

    internal int UpdateLimitAttention(long contexts, long bytes) =>
        db.Execute(
            "UPDATE attention_limits SET contexts=@contexts,bytes=@bytes",
            new { contexts, bytes });
}
