namespace Orux.Persistence.Sqlite;

internal sealed class SqliteAttentionLimitsMap(SqliteWriteContext db) : AttentionLimitsMap
{

    public override List<LimitsForAttentionRow> LimitsForAttention() =>
        db.Query<LimitsForAttentionRow>(
            "SELECT contexts,bytes FROM attention_limits");

    public override int UpdateLimitAttention(long contexts, long bytes) =>
        db.Execute(
            "UPDATE attention_limits SET contexts=@contexts,bytes=@bytes",
            new { contexts, bytes });
}
