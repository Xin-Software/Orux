namespace Orux.Persistence.Sqlite;

internal sealed class CommandDigestsMap(SqliteWriteContext db)
{
    internal int InsertBeginCommand(string call, string digest) =>
        db.Execute(
            "INSERT INTO command_digests(call, digest) VALUES(@call,@digest)",
            new { call, digest });
}
