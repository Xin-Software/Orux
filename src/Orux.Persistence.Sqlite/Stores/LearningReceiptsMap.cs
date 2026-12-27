namespace Orux.Persistence.Sqlite;

[LedgerTable("LearningReceipts")]
internal sealed partial class SqliteDocumentStore
{
    public string? ReadReplayLearning(string activation, string operation) =>
        db.Scalar<string>(
            """
            SELECT digest FROM learning_receipts WHERE activation=@activation AND
                operation=@operation
            """,
            new { activation, operation });

    public void RememberReplay(
        string activation,
        string operation,
        string digest) =>
        db.Execute(
            """
            INSERT INTO learning_receipts(activation, operation, digest) VALUES(@activation,
                @operation,@digest)
            """,
            new { activation, operation, digest });
}
