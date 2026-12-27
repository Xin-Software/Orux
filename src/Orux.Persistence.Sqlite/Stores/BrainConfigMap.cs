using System.Text.Json;

namespace Orux.Persistence.Sqlite;

[LedgerTable("BrainConfig")]
internal sealed partial class SqliteBrainStore
{
    public BrainConfig? Config() =>
        db.Scalar("SELECT document FROM brain_config") is string json
            ? JsonSerializer.Deserialize<BrainConfig>(json) : null;

    public int Save(BrainConfig config) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO brain_config(id,document) VALUES(1,@document)
            """,
            new { document = JsonSerializer.Serialize(config) });
}
