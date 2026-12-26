namespace Orux.Persistence.Sqlite;

internal sealed class LearningReceiptsMap(SqliteWriteContext db)
{
    internal object? ReadReplayLearning(string activation, string operation) =>
        db.Scalar(
            """
            SELECT digest FROM learning_receipts WHERE activation=@activation AND
                operation=@operation
            """,
            new { activation, operation });

    internal int InsertReplayLearning(string activation, string operation, string digest) =>
        db.Execute(
            """
            INSERT INTO learning_receipts(activation, operation, digest) VALUES(@activation,
                @operation,@digest)
            """,
            new { activation, operation, digest });
}
