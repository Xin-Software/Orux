namespace Orux.Persistence.Sqlite;

[LedgerTable("AttentionLimits")]
internal sealed partial class SqliteConversationStore
{
    public List<LimitsForAttentionProjection> LimitsForAttention() =>
        db.Query<LimitsForAttentionProjection>(
            "SELECT contexts,bytes FROM attention_limits");

    public int UpdateLimitAttention(long contexts, long bytes) =>
        db.Execute(
            "UPDATE attention_limits SET contexts=@contexts,bytes=@bytes",
            new { contexts, bytes });
}
