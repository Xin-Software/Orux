namespace Orux.Persistence.Sqlite;

internal sealed class SqliteLearnedTypesMap(SqliteWriteContext db) : LearnedTypesMap
{
    internal override long? HasName(string name) =>
        db.Scalar<long?>("SELECT 1 FROM learned_types WHERE name=@name", new { name });

    internal override int InsertLearnType(string name, string origin) =>
        db.Execute(
            "INSERT INTO learned_types(name, origin) VALUES(@name,@origin)",
            new { name, origin });
}
